using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Domain;

namespace OrderService.Repositories;

public sealed class OrderRepository(OrderDbContext db) : IOrderRepository
{
    public Task<List<Order>> GetAllAsync(CancellationToken ct = default) =>
        db.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);

    public Task<List<Order>> GetByUserIdAsync(Guid userId, CancellationToken ct = default) =>
        db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task AddAsync(Order order, CancellationToken ct = default)
    {
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
    }
}
