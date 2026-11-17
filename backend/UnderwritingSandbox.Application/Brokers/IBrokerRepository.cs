using UnderwritingSandbox.Domain.Brokers;
namespace UnderwritingSandbox.Application.Brokers;
public interface IBrokerRepository
{
    Task<bool?> GetApprovalAsync(int brokerId, string region);
    Task<Broker?> FindAsync(int id);
    Task<IReadOnlyList<Broker>> GetAllAsync();
}
