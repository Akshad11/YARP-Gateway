using Microsoft.EntityFrameworkCore;
using OrderService.Domain;

namespace OrderService.Data;

public static class OrderDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();

        await db.Database.MigrateAsync();

        if (await db.Orders.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        var seedOrders = new List<Order>
        {
            new() { Id = Guid.Parse("22222222-2222-2222-2222-222222222201"), UserId = Guid.Parse("11111111-1111-1111-1111-111111111101"), CustomerName = "Elena Vance", ProductName = "ThinkPad X1 Carbon Gen 12", Quantity = 1, TotalAmount = 1899.00m, Status = "Confirmed", CreatedAt = now.AddDays(-5) },
            new() { Id = Guid.Parse("22222222-2222-2222-2222-222222222202"), UserId = Guid.Parse("11111111-1111-1111-1111-111111111102"), CustomerName = "Marcus Chen", ProductName = "Keychron Q1 Pro Mechanical Keyboard", Quantity = 2, TotalAmount = 399.98m, Status = "Confirmed", CreatedAt = now.AddDays(-4) },
            new() { Id = Guid.Parse("22222222-2222-2222-2222-222222222203"), UserId = Guid.Parse("11111111-1111-1111-1111-111111111103"), CustomerName = "Sofia Rodriguez", ProductName = "LG UltraFine 32-Inch 4K Monitor", Quantity = 3, TotalAmount = 1948.50m, Status = "Confirmed", CreatedAt = now.AddDays(-3) },
            new() { Id = Guid.Parse("22222222-2222-2222-2222-222222222204"), UserId = Guid.Parse("11111111-1111-1111-1111-111111111104"), CustomerName = "Liam O'Connor", ProductName = "Sony WH-1000XM5 Headphones", Quantity = 1, TotalAmount = 349.99m, Status = "Confirmed", CreatedAt = now.AddDays(-2) },
            new() { Id = Guid.Parse("22222222-2222-2222-2222-222222222205"), UserId = Guid.Parse("11111111-1111-1111-1111-111111111105"), CustomerName = "Aria Patel", ProductName = "CalDigit TS4 Thunderbolt 4 Dock", Quantity = 2, TotalAmount = 798.00m, Status = "Confirmed", CreatedAt = now.AddDays(-1) }
        };

        await db.Orders.AddRangeAsync(seedOrders);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} sample orders into order_db.", seedOrders.Count);
    }
}
