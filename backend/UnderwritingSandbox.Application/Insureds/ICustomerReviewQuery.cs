namespace UnderwritingSandbox.Application.Insureds;

public sealed record CustomerReviewEntry(int Id, string Name, string? VerificationStatus);

public sealed record CustomerNameConflict(string NormalizedName, IReadOnlyList<CustomerReviewEntry> Customers);

public sealed record CustomerReviewQueue(
    IReadOnlyList<CustomerReviewEntry> Pending,
    IReadOnlyList<CustomerNameConflict> NameConflicts);

public interface ICustomerReviewQuery
{
    Task<CustomerReviewQueue> GetAsync(CancellationToken cancellationToken);
}
