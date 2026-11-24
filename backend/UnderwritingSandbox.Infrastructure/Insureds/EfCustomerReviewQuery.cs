using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Insureds;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Insureds;

public sealed class EfCustomerReviewQuery(UnderwritingDbContext context) : ICustomerReviewQuery
{
    public async Task<CustomerReviewQueue> GetAsync(CancellationToken cancellationToken)
    {
        var pendingStatus = InsuredVerificationStatus.Pending.ToString();
        var rows = await context.Database.SqlQuery<CustomerReviewRow>($"""
            WITH normalized AS (
                SELECT "Id", "Name", "VerificationStatus",
                    lower(btrim(regexp_replace("Name", '[[:space:]]+', ' ', 'g'))) AS "NormalizedName"
                FROM "Insureds"
            ), flagged AS (
                SELECT *, count(*) OVER (PARTITION BY "NormalizedName") > 1 AS "HasNameConflict"
                FROM normalized
            )
            SELECT "Id", "Name", "VerificationStatus", "NormalizedName", "HasNameConflict"
            FROM flagged
            WHERE "VerificationStatus" = {pendingStatus} OR "HasNameConflict"
            ORDER BY "NormalizedName", "Id"
            """).ToListAsync(cancellationToken);

        var pending = rows.Where(row => row.VerificationStatus == pendingStatus)
            .Select(ToEntry).ToArray();
        var conflicts = rows.Where(row => row.HasNameConflict)
            .GroupBy(row => row.NormalizedName)
            .Select(group => new CustomerNameConflict(group.Key, group.Select(ToEntry).ToArray()))
            .ToArray();

        return new CustomerReviewQueue(pending, conflicts);
    }

    private static CustomerReviewEntry ToEntry(CustomerReviewRow row) =>
        new(row.Id, row.Name, row.VerificationStatus);

    private sealed record CustomerReviewRow(
        int Id, string Name, string? VerificationStatus, string NormalizedName, bool HasNameConflict);
}
