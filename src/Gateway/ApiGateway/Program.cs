using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using ApiGateway.Data;
using ApiGateway.Middleware;
using ApiGateway.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var gatewayDbConnection = builder.Configuration.GetConnectionString("GatewayDb")
    ?? throw new InvalidOperationException("Connection string 'GatewayDb' is not configured.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "Microservices.Auth";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "Microservices.Api";
var jwtSecret = builder.Configuration["Jwt:SecretKey"]
    ?? throw new InvalidOperationException("Jwt:SecretKey is not configured.");
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3101", "http://localhost:3200"];

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddProblemDetails();

builder.Services.AddDbContext<GatewayDbContext>(options =>
    options.UseNpgsql(gatewayDbConnection, npgsql => npgsql.EnableRetryOnFailure()));
builder.Services.AddSingleton<GatewayTelemetryService>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("authenticated", policy => policy.RequireAuthenticatedUser());
    options.AddPolicy("admin-only", policy => policy.RequireRole("Admin"));
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .WithExposedHeaders("X-Source", "X-Correlation-ID", "X-Gateway-Latency-Ms"));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var validatedKeyId = context.Items.TryGetValue("ValidatedApiKeyId", out var kId) ? kId as string : null;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var partitionKey = !string.IsNullOrWhiteSpace(validatedKeyId)
            ? $"key:{validatedKeyId}"
            : (!string.IsNullOrWhiteSpace(userId) ? $"user:{userId}" : $"ip:{context.Connection.RemoteIpAddress}");

        var limit = context.Items.TryGetValue("RateLimitPerMinute", out var customLimit) && customLimit is int l ? l : 120;
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 5
        });
    });
});

builder.Services.AddHealthChecks();

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseCors();

app.UseAuthentication();
app.UseMiddleware<ApiKeyAndUsageMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();

await GatewayDbInitializer.InitializeAsync(app.Services, app.Configuration, app.Logger);

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            service = "ApiGateway"
        });
    }
});

app.MapControllers();
app.MapReverseProxy();

app.Run();
