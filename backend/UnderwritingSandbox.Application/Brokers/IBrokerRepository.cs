using UnderwritingSandbox.Domain.Brokers;
namespace UnderwritingSandbox.Application.Brokers;
public interface IBrokerRepository
{
    Task<Broker?> FindAsync(int id);
    Task<IReadOnlyList<Broker>> GetAllAsync();
}
