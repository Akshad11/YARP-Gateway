namespace ApiGateway.Domain;

public sealed class ApiKey
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Customer";
    public string Scopes { get; set; } = "*";
    public string AllowedIps { get; set; } = string.Empty;
    public int RateLimitPerMinute { get; set; } = 60;
    public int DailyQuota { get; set; } = 1000;
    public int RequestsToday { get; set; }
    public DateTime QuotaResetDate { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool RequireHmac { get; set; }
    public string? HmacSecret { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}
