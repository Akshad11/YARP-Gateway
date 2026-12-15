using System.Security.Cryptography;
using System.Text;
using ApiGateway.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ApiGateway.Data;

public static class GatewayDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var connStr = configuration.GetConnectionString("GatewayDb")
            ?? throw new InvalidOperationException("Connection string 'GatewayDb' is not configured.");

        await EnsureDatabaseExistsAsync(connStr, logger);

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        await db.Database.EnsureCreatedAsync();

        if (!await db.ApiKeys.AnyAsync())
        {
            var defaultSecret = configuration["Gateway:DefaultApiKey"] ?? "tv_live_demo_secret_token_2026";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(defaultSecret))).ToLowerInvariant();
            var now = DateTime.UtcNow;

            db.ApiKeys.Add(new ApiKey
            {
                Id = Guid.Parse("99999999-9999-9999-9999-999999999901"),
                Name = "Default Production Integration",
                KeyPrefix = defaultSecret[..Math.Min(12, defaultSecret.Length)] + "...",
                KeyHash = hash,
                Role = "Admin",
                Scopes = "*",
                AllowedIps = string.Empty,
                RateLimitPerMinute = 120,
                DailyQuota = 10000,
                RequestsToday = 0,
                QuotaResetDate = now.Date,
                ExpiresAt = now.AddYears(1),
                RequireHmac = false,
                IsActive = true,
                CreatedAt = now
            });
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded default Admin API key into gateway_db.");
        }
    }

    private static async Task EnsureDatabaseExistsAsync(string connStr, ILogger logger)
    {
        var builder = new NpgsqlConnectionStringBuilder(connStr);
        var targetDb = builder.Database;
        builder.Database = "postgres";

        await using var conn = new NpgsqlConnection(builder.ConnectionString);
        await conn.OpenAsync();
        await using var checkCmd = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", conn);
        checkCmd.Parameters.AddWithValue("name", targetDb!);
        var exists = await checkCmd.ExecuteScalarAsync();
        if (exists is null)
        {
            await using var createCmd = new NpgsqlCommand($"CREATE DATABASE \"{targetDb}\"", conn);
            await createCmd.ExecuteNonQueryAsync();
            logger.LogInformation("Created database {Database}.", targetDb);
        }
    }
}
