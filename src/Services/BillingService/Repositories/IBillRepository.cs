using BillingService.Domain;

namespace BillingService.Repositories;

public interface IBillRepository
{
    Task<List<Bill>> GetAllAsync(CancellationToken ct = default);
    Task<List<Bill>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<Bill?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Bill bill, CancellationToken ct = default);
}
