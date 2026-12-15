using BillingService.Data;
using BillingService.Domain;
using Microsoft.EntityFrameworkCore;

namespace BillingService.Repositories;

public sealed class BillRepository(BillingDbContext db) : IBillRepository
{
    public Task<List<Bill>> GetAllAsync(CancellationToken ct = default) =>
        db.Bills
            .AsNoTracking()
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

    public Task<List<Bill>> GetByUserIdAsync(Guid userId, CancellationToken ct = default) =>
        db.Bills
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

    public Task<Bill?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Bills
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task AddAsync(Bill bill, CancellationToken ct = default)
    {
        db.Bills.Add(bill);
        await db.SaveChangesAsync(ct);
    }
}
