using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Infrastructure.Persistence;
namespace UnderwritingSandbox.Infrastructure.Brokers;
public sealed class EfBrokerRepository(UnderwritingDbContext context) : IBrokerRepository
{
    public async Task<Broker?> FindAsync(int id) => await context.Brokers.FindAsync(id);
    public async Task<IReadOnlyList<Broker>> GetAllAsync() =>
        await context.Brokers.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
}
