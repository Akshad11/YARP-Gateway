using Microsoft.EntityFrameworkCore;
using ProductService.Domain;

namespace ProductService.Data;

public static class ProductDbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();

        await db.Database.MigrateAsync();

        if (await db.Products.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        var seedProducts = new List<Product>
        {
            new() { Id = Guid.NewGuid(), Name = "ThinkPad X1 Carbon Gen 12", Category = "Laptops", Price = 1899.00m, StockQuantity = 24, CreatedAt = now.AddDays(-5) },
            new() { Id = Guid.NewGuid(), Name = "Keychron Q1 Pro Mechanical Keyboard", Category = "Peripherals", Price = 199.99m, StockQuantity = 58, CreatedAt = now.AddDays(-4) },
            new() { Id = Guid.NewGuid(), Name = "LG UltraFine 32-Inch 4K Monitor", Category = "Monitors", Price = 649.50m, StockQuantity = 15, CreatedAt = now.AddDays(-3) },
            new() { Id = Guid.NewGuid(), Name = "Sony WH-1000XM5 Headphones", Category = "Audio", Price = 349.99m, StockQuantity = 40, CreatedAt = now.AddDays(-2) },
            new() { Id = Guid.NewGuid(), Name = "CalDigit TS4 Thunderbolt 4 Dock", Category = "Accessories", Price = 399.00m, StockQuantity = 31, CreatedAt = now.AddDays(-1) }
        };

        await db.Products.AddRangeAsync(seedProducts);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} sample products into product_db.", seedProducts.Count);
    }
}
