using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ApiGateway.Domain;
using ApiGateway.Services;
using Microsoft.IdentityModel.Tokens;

namespace ApiGateway.Middleware;

public sealed class ApiKeyAndUsageMiddleware(
    RequestDelegate next,
    GatewayTelemetryService telemetry,
    IConfiguration configuration,
    ILogger<ApiKeyAndUsageMiddleware> logger)
{
    public const string ApiKeyHeader = "X-Api-Key";
    public const string InternalSecretHeader = "X-Internal-Gateway-Secret";

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        var clientIp = NormalizeIp(context.Connection.RemoteIpAddress?.ToString());
        string? apiKeyName = null;

        // Always stamp internal gateway secret for downstream verification
        var internalSecret = configuration["Gateway:InternalSecret"] ?? string.Empty;
        if (!string.IsNullOrEmpty(internalSecret))
        {
            context.Request.Headers[InternalSecretHeader] = internalSecret;
        }

        if (context.Request.Headers.TryGetValue(ApiKeyHeader, out var rawKeyValues))
        {
            var rawKey = rawKeyValues.FirstOrDefault() ?? string.Empty;
            var validation = await telemetry.ValidateAndConsumeQuotaAsync(rawKey, clientIp, context.RequestAborted);

            if (validation.Status != ApiKeyValidationStatus.Valid || validation.Key is null)
            {
                sw.Stop();
                var (code, title, detail) = validation.Status switch
                {
                    ApiKeyValidationStatus.Expired => (StatusCodes.Status401Unauthorized, "API Key Expired", "The provided X-Api-Key has expired."),
                    ApiKeyValidationStatus.IpNotAllowed => (StatusCodes.Status403Forbidden, "IP Not Allowed", $"Client IP {clientIp} is not in the key's allowlist."),
                    ApiKeyValidationStatus.QuotaExceeded => (StatusCodes.Status429TooManyRequests, "Daily Quota Exceeded", "The daily request quota for this API key has been exceeded."),
                    _ => (StatusCodes.Status401Unauthorized, "Invalid API Key", "The provided X-Api-Key is invalid or revoked.")
                };
                await RecordSafely(context, code, sw.Elapsed.TotalMilliseconds, "RejectedApiKey", null, clientIp);
                context.Response.StatusCode = code;
                await context.Response.WriteAsJsonAsync(new { title, status = code, detail });
                return;
            }

            var key = validation.Key;
            apiKeyName = key.Name;
            context.Items["ValidatedApiKeyId"] = key.Id.ToString();
            context.Items["RateLimitPerMinute"] = key.RateLimitPerMinute;

            // Scope check
            var requiredScope = ResolveRequiredScope(context.Request.Method, context.Request.Path.Value ?? "/");
            if (requiredScope is not null && !HasScope(key.Scopes, requiredScope))
            {
                sw.Stop();
                await RecordSafely(context, StatusCodes.Status403Forbidden, sw.Elapsed.TotalMilliseconds, $"ApiKey:{key.Name}", key.Name, clientIp);
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Insufficient Scope",
                    status = 403,
                    detail = $"API key lacks required scope '{requiredScope}'."
                });
                return;
            }

            // HMAC Signature & Replay Protection
            if (key.RequireHmac || context.Request.Headers.ContainsKey("X-Signature"))
            {
                var hmacValid = await VerifyHmacAsync(context, key.HmacSecret);
                if (!hmacValid)
                {
                    sw.Stop();
                    await RecordSafely(context, StatusCodes.Status401Unauthorized, sw.Elapsed.TotalMilliseconds, $"ApiKey:{key.Name}", key.Name, clientIp);
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        title = "Invalid HMAC Signature",
                        status = 401,
                        detail = "Missing or invalid X-Signature / X-Timestamp headers."
                    });
                    return;
                }
            }

            if (context.User.Identity?.IsAuthenticated != true)
            {
                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, key.Id.ToString()),
                    new Claim(ClaimTypes.Name, key.Name),
                    new Claim(ClaimTypes.Role, key.Role),
                    new Claim("auth_type", "api_key")
                };
                context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "ApiKey"));

                if (!context.Request.Headers.ContainsKey("Authorization"))
                {
                    context.Request.Headers["Authorization"] = $"Bearer {MintInternalToken(claims)}";
                }
            }
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Gateway-Latency-Ms"] = Math.Round(sw.Elapsed.TotalMilliseconds, 2).ToString();
            return Task.CompletedTask;
        });

        await next(context);
        sw.Stop();

        var caller = apiKeyName is not null
            ? $"ApiKey:{apiKeyName}"
            : (context.User.FindFirstValue(ClaimTypes.Email)
               ?? context.User.FindFirstValue(ClaimTypes.Name)
               ?? "Anonymous");

        await RecordSafely(context, context.Response.StatusCode, sw.Elapsed.TotalMilliseconds, caller, apiKeyName, clientIp);

        logger.LogInformation(
            "Gateway {Method} {Path} -> {StatusCode} in {DurationMs}ms (Caller: {Caller})",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            caller);
    }

    private static async Task<bool> VerifyHmacAsync(HttpContext context, string? hmacSecret)
    {
        if (string.IsNullOrEmpty(hmacSecret)) return false;
        var sig = context.Request.Headers["X-Signature"].FirstOrDefault();
        var tsStr = context.Request.Headers["X-Timestamp"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(sig) || !long.TryParse(tsStr, out var ts)) return false;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (Math.Abs(now - ts) > 300) return false;

        context.Request.EnableBuffering();
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        context.Request.Body.Position = 0;

        var payload = $"{context.Request.Method.ToUpperInvariant()}\n{context.Request.Path.Value}\n{ts}\n{body}";
        var expected = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(hmacSecret), Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(sig.Trim().ToLowerInvariant()));
    }

    private static string? ResolveRequiredScope(string method, string path)
    {
        var isRead = HttpMethods.IsGet(method) || HttpMethods.IsHead(method);
        if (path.StartsWith("/api/products", StringComparison.OrdinalIgnoreCase)) return isRead ? "products:read" : "products:write";
        if (path.StartsWith("/api/users", StringComparison.OrdinalIgnoreCase)) return isRead ? "users:read" : "users:write";
        if (path.StartsWith("/api/orders", StringComparison.OrdinalIgnoreCase)) return isRead ? "orders:read" : "orders:write";
        if (path.StartsWith("/api/bills", StringComparison.OrdinalIgnoreCase)) return isRead ? "bills:read" : "bills:write";
        if (path.StartsWith("/api/gateway", StringComparison.OrdinalIgnoreCase) && !path.EndsWith("/health-summary", StringComparison.OrdinalIgnoreCase))
            return "gateway:admin";
        return null;
    }

    private static bool HasScope(string scopesCsv, string requiredScope)
    {
        var scopes = scopesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return scopes.Contains("*") || scopes.Contains(requiredScope, StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip)) return "unknown";
        return ip.StartsWith("::ffff:", StringComparison.OrdinalIgnoreCase) ? ip[7..] : ip;
    }

    private string MintInternalToken(IEnumerable<Claim> claims)
    {
        var issuer = configuration["Jwt:Issuer"] ?? "Microservices.Auth";
        var audience = configuration["Jwt:Audience"] ?? "Microservices.Api";
        var secret = configuration["Jwt:SecretKey"] ?? throw new InvalidOperationException("Jwt:SecretKey missing.");
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(issuer, audience, claims, expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private async Task RecordSafely(HttpContext context, int statusCode, double durationMs, string caller, string? apiKeyName, string clientIp)
    {
        try
        {
            var corrId = context.Request.Headers[CorrelationIdMiddleware.HeaderName].FirstOrDefault() ?? string.Empty;
            await telemetry.RecordAuditLogAsync(new UsageAuditLog
            {
                Id = Guid.NewGuid(),
                Timestamp = DateTime.UtcNow,
                CorrelationId = corrId,
                Method = context.Request.Method,
                Path = context.Request.Path.Value ?? "/",
                StatusCode = statusCode,
                DurationMs = Math.Round(durationMs, 2),
                ClientIp = clientIp,
                Caller = caller,
                ApiKeyName = apiKeyName
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to persist gateway audit log.");
        }
    }
}
