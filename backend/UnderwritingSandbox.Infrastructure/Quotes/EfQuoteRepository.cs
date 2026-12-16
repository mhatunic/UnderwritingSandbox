using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Domain.Quotes;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Quotes;

public sealed class EfQuoteRepository(UnderwritingDbContext context, TimeProvider timeProvider) : IQuoteRepository
{
    public async Task AddWithControlsAsync(Quote quote, UnderwritingEvent<ControlsEvaluatedV1> evaluation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Quotes.Add(quote);
        await context.SaveChangesAsync(cancellationToken);

        var optionId = quote.Options[0].Id;
        var linkedEvaluation = evaluation with
        {
            Payload = evaluation.Payload with { QuoteId = quote.Id, QuoteOptionId = optionId }
        };
        var quoteIssued = new UnderwritingEvent<QuoteIssuedV1>(Guid.NewGuid(), UnderwritingEventTypes.QuoteIssued,
            quote.SubmissionId, timeProvider.GetUtcNow(), evaluation.ActorId, new QuoteIssuedV1(quote.Id, optionId));

        context.UnderwritingOutboxMessages.AddRange(UnderwritingOutboxMessage.FromEvent(linkedEvaluation),
            UnderwritingOutboxMessage.FromEvent(quoteIssued));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<Quote?> FindForUpdateAsync(int submissionId, int quoteId, CancellationToken cancellationToken) =>
        context.Quotes.AsTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Id == quoteId && quote.SubmissionId == submissionId, cancellationToken);

    public Task<Quote?> FindAsync(int submissionId, int quoteId, CancellationToken cancellationToken) =>
        context.Quotes.AsNoTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Id == quoteId && quote.SubmissionId == submissionId, cancellationToken);

    public Task<Quote?> FindByOptionAsync(int optionId, CancellationToken cancellationToken) =>
        context.Quotes.AsNoTracking()
            .Include(quote => quote.Options)
            .SingleOrDefaultAsync(quote => quote.Options.Any(option => option.Id == optionId), cancellationToken);

    public async Task SaveAddedOptionAsync(QuoteOption option, UnderwritingEvent<ControlsEvaluatedV1> evaluation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        var linkedEvaluation = evaluation with { Payload = evaluation.Payload with { QuoteOptionId = option.Id } };
        await SaveControlsEvaluationAsync(linkedEvaluation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveControlsEvaluationAsync(UnderwritingEvent<ControlsEvaluatedV1> evaluation,
        CancellationToken cancellationToken)
    {
        context.UnderwritingOutboxMessages.Add(UnderwritingOutboxMessage.FromEvent(evaluation));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TrySaveRateChangeOverrideAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
