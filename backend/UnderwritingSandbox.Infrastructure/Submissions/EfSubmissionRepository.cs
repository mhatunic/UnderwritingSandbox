using System.Data;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Pagination;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Brokers;
using UnderwritingSandbox.Domain.Insureds;
using UnderwritingSandbox.Domain.Submissions;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Pagination;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Submissions;

public sealed class EfSubmissionRepository : ISubmissionRepository
{
    private readonly UnderwritingDbContext _context;
    private readonly TimeProvider _timeProvider;

    public EfSubmissionRepository(UnderwritingDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<Submission?> AddWithInsuredMatchAsync(
        Broker broker,
        string insuredName,
        string classOfBusiness,
        decimal limit,
        DateOnly inceptionDate,
        string? proposedInsurerLegalEntityCode,
        IReadOnlyList<RiskLocationInput> riskLocations,
        IReadOnlyList<string> additionalPartyNames,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        var normalizedName = await _context.Database.SqlQuery<string>($"""
            SELECT lower(btrim(regexp_replace({insuredName}, '[[:space:]]+', ' ', 'g'))) AS "Value"
            """)
            .SingleAsync(cancellationToken);

        // Serialize lookup and creation for requests that use the same normalized name.
        await _context.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended('insured-name:' || {normalizedName}, 0))
            """, cancellationToken);

        var matches = await _context.Insureds.FromSql($"""
            SELECT * FROM "Insureds"
            WHERE lower(btrim(regexp_replace("Name", '[[:space:]]+', ' ', 'g'))) = {normalizedName}
            """)
            .AsTracking()
            .OrderBy(insured => insured.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

        if (matches.Count > 1)
            return null;

        var insured = matches.Count == 1 ? matches[0] : new Insured(insuredName);
        var submission = new Submission(
            broker, insured, classOfBusiness, limit, inceptionDate, proposedInsurerLegalEntityCode);
        foreach (var location in riskLocations)
            submission.AddRiskLocation(location.Name, location.CountryCode);
        foreach (var name in additionalPartyNames)
            submission.AddAdditionalParty(name);

        _context.Submissions.Add(submission);
        await _context.SaveChangesAsync(cancellationToken);

        var created = new UnderwritingEvent<SubmissionCreatedV1>(Guid.NewGuid(), UnderwritingEventTypes.SubmissionCreated,
            submission.Id, _timeProvider.GetUtcNow(), "system:submission-api",
            new SubmissionCreatedV1(submission.BrokerId, submission.ClassOfBusiness));
        _context.UnderwritingOutboxMessages.Add(UnderwritingOutboxMessage.FromEvent(created));
        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return submission;
    }

    public async Task<IReadOnlyList<Submission>> GetAllAsync(CancellationToken cancellationToken) =>
        await ReadSubmissions().OrderBy(s => s.Id).ToListAsync(cancellationToken);

    public Task<PageResult<SubmissionListItem>> GetPageAsync(PageRequest page, CancellationToken cancellationToken) =>
        _context.Submissions.AsNoTracking()
            .OrderBy(submission => submission.Id)
            .Select(submission => new SubmissionListItem(submission.Id, submission.Insured.Name,
                submission.Broker.Name, submission.ClassOfBusiness, submission.Status, submission.InceptionDate))
            .ReadPageAsync(page, cancellationToken);

    public Task<Submission?> FindAsync(int id) =>
        ReadSubmissions().SingleOrDefaultAsync(s => s.Id == id);

    public async Task<RiskLocationSaveResult> SaveRiskLocationsAsync(
        int id, int expectedVersion, IReadOnlyList<RiskLocationEdit> edits, CancellationToken cancellationToken)
    {
        var submission = await _context.Submissions
            .AsTracking()
            .Include(s => s.RiskLocations)
            .SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (submission is null)
            return RiskLocationSaveResult.NotFound;
        if (submission.Version != expectedVersion)
            return RiskLocationSaveResult.Conflict;
        if (!submission.TryReplaceRiskLocations(edits))
            return RiskLocationSaveResult.InvalidLocationIds;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return RiskLocationSaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return RiskLocationSaveResult.Conflict;
        }
    }

    private IQueryable<Submission> ReadSubmissions() => _context.Submissions
        .AsNoTracking()
        .Include(s => s.Broker)
        .Include(s => s.Insured)
        .Include(s => s.RiskLocations)
        .Include(s => s.AdditionalParties)
        .AsSingleQuery();
}
