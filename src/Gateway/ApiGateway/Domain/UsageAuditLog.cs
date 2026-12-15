namespace ApiGateway.Domain;

public sealed class UsageAuditLog
{
    public Guid Id { get; set; }
    public DateTime Timestamp { get; set; }
    public string CorrelationId { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public double DurationMs { get; set; }
    public string ClientIp { get; set; } = string.Empty;
    public string Caller { get; set; } = string.Empty;
    public string? ApiKeyName { get; set; }
}
