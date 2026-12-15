using System.Security.Cryptography;
using System.Text;
using ApiGateway.Data;
using ApiGateway.Domain;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.Services;

public sealed record ApiKeySummary(
    Guid Id,
    string Name,
    string KeyPrefix,
    string Role,
    string Scopes,
    string AllowedIps,
    int RateLimitPerMinute,
    int DailyQuota,
    int RequestsToday,
    DateTime? ExpiresAt,
    bool RequireHmac,
    bool IsActive,
    DateTime CreatedAt);

public sealed record CreateApiKeyRequest(
    string Name,
    string? Role,
    string? Scopes,
    string? AllowedIps,
    int? RateLimitPerMinute,
    int? DailyQuota,
    int? ExpiresInDays,
    bool RequireHmac = false);

public sealed record CreateApiKeyResponse(
    Guid Id,
    string Name,
    string SecretToken,
    string KeyPrefix,
    string Role,
    string Scopes,
    string AllowedIps,
    int RateLimitPerMinute,
    int DailyQuota,
    DateTime? ExpiresAt,
    bool RequireHmac,
    string? HmacSecret,
    DateTime CreatedAt);

public enum ApiKeyValidationStatus
{
    Valid,
    InvalidOrRevoked,
    Expired,
    IpNotAllowed,
    QuotaExceeded
}

public sealed record ApiKeyValidationResult(ApiKeyValidationStatus Status, ApiKey? Key);

public sealed class GatewayTelemetryService(IServiceScopeFactory scopeFactory)
{
    public async Task<ApiKeyValidationResult> ValidateAndConsumeQuotaAsync(string rawKey, string clientIp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawKey))
            return new(ApiKeyValidationStatus.InvalidOrRevoked, null);

        var hash = HashKey(rawKey.Trim());
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();

        var key = await db.ApiKeys.FirstOrDefaultAsync(k => k.KeyHash == hash, ct);
        if (key is null || !key.IsActive)
            return new(ApiKeyValidationStatus.InvalidOrRevoked, null);

        var now = DateTime.UtcNow;
        if (key.ExpiresAt.HasValue && key.ExpiresAt.Value <= now)
            return new(ApiKeyValidationStatus.Expired, null);

        if (!string.IsNullOrWhiteSpace(key.AllowedIps))
        {
            var allowed = key.AllowedIps.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!allowed.Any(ip => string.Equals(ip, clientIp, StringComparison.OrdinalIgnoreCase)))
                return new(ApiKeyValidationStatus.IpNotAllowed, null);
        }

        if (key.QuotaResetDate.Date < now.Date)
        {
            key.RequestsToday = 0;
            key.QuotaResetDate = now.Date;
        }

        if (key.RequestsToday >= key.DailyQuota)
            return new(ApiKeyValidationStatus.QuotaExceeded, null);

        key.RequestsToday += 1;
        await db.SaveChangesAsync(ct);
        return new(ApiKeyValidationStatus.Valid, key);
    }

    public async Task<CreateApiKeyResponse> CreateKeyAsync(CreateApiKeyRequest req, CancellationToken ct = default)
    {
        var rawSecret = $"tv_live_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
        var hmacSecret = req.RequireHmac ? Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant() : null;
        var now = DateTime.UtcNow;

        var entity = new ApiKey
        {
            Id = Guid.NewGuid(),
            Name = req.Name.Trim(),
            KeyPrefix = rawSecret[..15] + "...",
            KeyHash = HashKey(rawSecret),
            Role = string.IsNullOrWhiteSpace(req.Role) ? "Customer" : req.Role.Trim(),
            Scopes = string.IsNullOrWhiteSpace(req.Scopes) ? "products:read,orders:write,bills:read" : req.Scopes.Trim(),
            AllowedIps = req.AllowedIps?.Trim() ?? string.Empty,
            RateLimitPerMinute = req.RateLimitPerMinute is > 0 ? req.RateLimitPerMinute.Value : 60,
            DailyQuota = req.DailyQuota is > 0 ? req.DailyQuota.Value : 1000,
            RequestsToday = 0,
            QuotaResetDate = now.Date,
            ExpiresAt = req.ExpiresInDays is > 0 ? now.AddDays(req.ExpiresInDays.Value) : now.AddDays(90),
            RequireHmac = req.RequireHmac,
            HmacSecret = hmacSecret,
            IsActive = true,
            CreatedAt = now
        };

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        db.ApiKeys.Add(entity);
        await db.SaveChangesAsync(ct);

        return new CreateApiKeyResponse(
            entity.Id, entity.Name, rawSecret, entity.KeyPrefix, entity.Role,
            entity.Scopes, entity.AllowedIps, entity.RateLimitPerMinute, entity.DailyQuota,
            entity.ExpiresAt, entity.RequireHmac, hmacSecret, entity.CreatedAt);
    }

    public async Task<List<ApiKeySummary>> ListKeysAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        return await db.ApiKeys.AsNoTracking()
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new ApiKeySummary(
                k.Id, k.Name, k.KeyPrefix, k.Role, k.Scopes, k.AllowedIps,
                k.RateLimitPerMinute, k.DailyQuota, k.RequestsToday, k.ExpiresAt,
                k.RequireHmac, k.IsActive, k.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<bool> RevokeKeyAsync(Guid id, CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        var key = await db.ApiKeys.FirstOrDefaultAsync(k => k.Id == id, ct);
        if (key is null) return false;
        key.IsActive = false;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task RecordAuditLogAsync(UsageAuditLog entry)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        db.UsageAuditLogs.Add(entry);
        await db.SaveChangesAsync();
    }

    public async Task<object> GetUsageSnapshotAsync(CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();

        var total = await db.UsageAuditLogs.LongCountAsync(ct);
        var avgMs = total > 0
            ? Math.Round(await db.UsageAuditLogs.AverageAsync(l => l.DurationMs, ct), 2)
            : 0;

        var statusBreakdown = await db.UsageAuditLogs.AsNoTracking()
            .GroupBy(l => l.StatusCode)
            .Select(g => new { Status = g.Key.ToString(), Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var recent = await db.UsageAuditLogs.AsNoTracking()
            .OrderByDescending(l => l.Timestamp)
            .Take(30)
            .ToListAsync(ct);

        return new
        {
            totalRequests = total,
            avgLatencyMs = avgMs,
            statusBreakdown,
            recentRequests = recent
        };
    }

    private static string HashKey(string rawKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey))).ToLowerInvariant();
}
