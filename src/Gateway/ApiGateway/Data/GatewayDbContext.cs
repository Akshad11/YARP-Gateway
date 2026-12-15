using ApiGateway.Domain;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.Data;

public sealed class GatewayDbContext(DbContextOptions<GatewayDbContext> options) : DbContext(options)
{
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<UsageAuditLog> UsageAuditLogs => Set<UsageAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("api_keys");
            entity.HasKey(k => k.Id);
            entity.Property(k => k.Name).HasMaxLength(150).IsRequired();
            entity.Property(k => k.KeyPrefix).HasMaxLength(32).IsRequired();
            entity.Property(k => k.KeyHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(k => k.KeyHash).IsUnique();
            entity.Property(k => k.Role).HasMaxLength(50).IsRequired();
            entity.Property(k => k.Scopes).HasMaxLength(500).IsRequired();
            entity.Property(k => k.AllowedIps).HasMaxLength(500).IsRequired();
            entity.Property(k => k.HmacSecret).HasMaxLength(128);
        });

        modelBuilder.Entity<UsageAuditLog>(entity =>
        {
            entity.ToTable("usage_audit_logs");
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.Timestamp);
            entity.Property(l => l.CorrelationId).HasMaxLength(100);
            entity.Property(l => l.Method).HasMaxLength(16).IsRequired();
            entity.Property(l => l.Path).HasMaxLength(300).IsRequired();
            entity.Property(l => l.ClientIp).HasMaxLength(64);
            entity.Property(l => l.Caller).HasMaxLength(200).IsRequired();
            entity.Property(l => l.ApiKeyName).HasMaxLength(150);
        });
    }
}
