using Microsoft.EntityFrameworkCore;
using BillingService.Domain;

namespace BillingService.Data;

public static class BillingDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();

        await db.Database.MigrateAsync();

        if (await db.Bills.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        var seedBills = new List<Bill>
        {
            new() { Id = Guid.NewGuid(), OrderId = Guid.Parse("22222222-2222-2222-2222-222222222201"), InvoiceNumber = "INV-20260101-1001", CustomerName = "Elena Vance", Amount = 1899.00m, Status = "Paid", CreatedAt = now.AddDays(-5) },
            new() { Id = Guid.NewGuid(), OrderId = Guid.Parse("22222222-2222-2222-2222-222222222202"), InvoiceNumber = "INV-20260102-1002", CustomerName = "Marcus Chen", Amount = 399.98m, Status = "Paid", CreatedAt = now.AddDays(-4) },
            new() { Id = Guid.NewGuid(), OrderId = Guid.Parse("22222222-2222-2222-2222-222222222203"), InvoiceNumber = "INV-20260103-1003", CustomerName = "Sofia Rodriguez", Amount = 1948.50m, Status = "Pending", CreatedAt = now.AddDays(-3) },
            new() { Id = Guid.NewGuid(), OrderId = Guid.Parse("22222222-2222-2222-2222-222222222204"), InvoiceNumber = "INV-20260104-1004", CustomerName = "Liam O'Connor", Amount = 349.99m, Status = "Paid", CreatedAt = now.AddDays(-2) },
            new() { Id = Guid.NewGuid(), OrderId = Guid.Parse("22222222-2222-2222-2222-222222222205"), InvoiceNumber = "INV-20260105-1005", CustomerName = "Aria Patel", Amount = 798.00m, Status = "Pending", CreatedAt = now.AddDays(-1) }
        };

        await db.Bills.AddRangeAsync(seedBills);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} sample bills into billing_db.", seedBills.Count);
    }
}
