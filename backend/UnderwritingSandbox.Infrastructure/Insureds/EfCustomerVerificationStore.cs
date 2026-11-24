using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Insureds;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Insureds;

public sealed class EfCustomerVerificationStore(UnderwritingDbContext context) : ICustomerVerificationStore
{
    public async Task<CustomerVerificationResult> VerifyAsync(int insuredId, CancellationToken cancellationToken)
    {
        var customer = context.Insureds.Where(insured => insured.Id == insuredId);
        var updatedRows = await customer
            .Where(insured => insured.VerificationStatus == InsuredVerificationStatus.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(
                insured => insured.VerificationStatus, InsuredVerificationStatus.Verified), cancellationToken);

        if (updatedRows > 0)
            return CustomerVerificationResult.Verified;

        var existing = await customer.Select(insured => new { insured.VerificationStatus })
            .SingleOrDefaultAsync(cancellationToken);

        return existing switch
        {
            null => CustomerVerificationResult.NotFound,
            { VerificationStatus: InsuredVerificationStatus.Verified } => CustomerVerificationResult.Verified,
            _ => CustomerVerificationResult.NotPending
        };
    }
}
