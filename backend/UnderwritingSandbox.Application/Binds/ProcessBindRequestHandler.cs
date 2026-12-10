using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Binds;

public sealed class ProcessBindRequestHandler(IBindRequestStore requests, IQuoteRepository quotes,
    ISubmissionRepository submissions, ControlsEngine controls, TimeProvider timeProvider,
    ILogger<ProcessBindRequestHandler> logger)
{
    public async Task HandleAsync(BindRequested message, string messageId, string brokerRegion,
        CancellationToken cancellationToken)
    {
        if (await requests.HasProcessedMessageAsync(messageId, cancellationToken))
        {
            logger.LogInformation("Skipping already processed Bind message {MessageId}.", messageId);
            return;
        }

        var request = await requests.FindForUpdateAsync(message.BindRequestId, cancellationToken);
        if (request is null)
        {
            logger.LogWarning("Bind request {BindRequestId} no longer exists.", message.BindRequestId);
            return;
        }

        if (request.Status == BindRequestStatus.Requested)
        {
            request.StartChecking();
            if (!await requests.TrySaveCheckingAsync(request, cancellationToken))
                return;
        }

        if (request.Status != BindRequestStatus.Checking)
            return;

        var reasons = await EvaluateAsync(request.QuoteOptionId, brokerRegion, cancellationToken);
        var completedAt = timeProvider.GetUtcNow();
        request.Complete(completedAt, reasons);
        var policy = request.Status == BindRequestStatus.Bound ? new Policy(request.Id, completedAt) : null;
        if (!await requests.TrySaveOutcomeAsync(request, messageId, policy, cancellationToken))
            logger.LogInformation("Bind request {BindRequestId} was already completed during processing.", request.Id);
    }

    private async Task<IReadOnlyList<string>> EvaluateAsync(int optionId, string brokerRegion,
        CancellationToken cancellationToken)
    {
        var quote = await quotes.FindByOptionAsync(optionId, cancellationToken);
        var option = quote?.Options.SingleOrDefault(candidate => candidate.Id == optionId);
        if (quote is null || option is null)
            return ["Odabrana opcija ponude više nije dostupna."];

        var submission = await submissions.FindAsync(quote.SubmissionId);
        if (submission is null)
            return ["Submission za odabranu opciju više nije dostupan."];

        var report = await controls.EvaluateAsync(
            new ControlContext(submission, brokerRegion, ControlStage.Bind, quote, option), cancellationToken);

        if (report.OverallStatus == ControlStatus.Passed)
            return [];

        var reasons = report.Checks
            .Where(check => check.Result.Status is ControlStatus.Failed or ControlStatus.Amber)
            .Select(check => $"{check.Code}: {check.Result.Message}")
            .ToArray();
        return reasons.Length > 0 ? reasons : ["Bind zahtijeva ukupan rezultat kontrola Passed."];
    }
}
