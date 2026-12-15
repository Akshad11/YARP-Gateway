using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UserService.Domain;

namespace UserService.Data;

public static class UserDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UserDbContext>();
        var hasher = new PasswordHasher<User>();

        await db.Database.MigrateAsync();

        var existingUsers = await db.Users.ToListAsync();
        if (existingUsers.Count > 0)
        {
            var updated = false;
            foreach (var user in existingUsers.Where(u => string.IsNullOrEmpty(u.PasswordHash)))
            {
                user.PasswordHash = hasher.HashPassword(user, "Password123!");
                updated = true;
            }
            if (updated)
            {
                await db.SaveChangesAsync();
                logger.LogInformation("Backfilled PasswordHash for existing seeded users (default: Password123!).");
            }
            return;
        }

        var now = DateTime.UtcNow;
        var seedUsers = new List<User>
        {
            new() { Id = Guid.Parse("11111111-1111-1111-1111-111111111101"), FullName = "Elena Vance", Email = "elena.vance@acme.io", Role = "Customer", CreatedAt = now.AddDays(-10) },
            new() { Id = Guid.Parse("11111111-1111-1111-1111-111111111102"), FullName = "Marcus Chen", Email = "marcus.chen@acme.io", Role = "Customer", CreatedAt = now.AddDays(-8) },
            new() { Id = Guid.Parse("11111111-1111-1111-1111-111111111103"), FullName = "Sofia Rodriguez", Email = "sofia.rodriguez@acme.io", Role = "Enterprise", CreatedAt = now.AddDays(-6) },
            new() { Id = Guid.Parse("11111111-1111-1111-1111-111111111104"), FullName = "Liam O'Connor", Email = "liam.oconnor@acme.io", Role = "Customer", CreatedAt = now.AddDays(-4) },
            new() { Id = Guid.Parse("11111111-1111-1111-1111-111111111105"), FullName = "Aria Patel", Email = "aria.patel@acme.io", Role = "Admin", CreatedAt = now.AddDays(-2) }
        };

        foreach (var user in seedUsers)
        {
            user.PasswordHash = hasher.HashPassword(user, "Password123!");
        }

        await db.Users.AddRangeAsync(seedUsers);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} sample users into user_db.", seedUsers.Count);
    }
}
