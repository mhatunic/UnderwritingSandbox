namespace UnderwritingSandbox.Application.Insureds;

public enum CustomerVerificationResult
{
    Verified,
    NotFound,
    NotPending
}

public interface ICustomerVerificationStore
{
    Task<CustomerVerificationResult> VerifyAsync(int insuredId, CancellationToken cancellationToken);
}
