using Microsoft.EntityFrameworkCore;
using BillingService.Domain;

namespace BillingService.Data;

public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public DbSet<Bill> Bills => Set<Bill>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Bill>(entity =>
        {
            entity.ToTable("bills");
            entity.HasKey(b => b.Id);
            entity.Property(b => b.OrderId).IsRequired();
            entity.Property(b => b.InvoiceNumber).HasMaxLength(50).IsRequired();
            entity.HasIndex(b => b.InvoiceNumber).IsUnique();
            entity.Property(b => b.CustomerName).HasMaxLength(150).IsRequired();
            entity.Property(b => b.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(b => b.Status).HasMaxLength(50).IsRequired();
            entity.Property(b => b.CreatedAt).IsRequired();
        });
    }
}
