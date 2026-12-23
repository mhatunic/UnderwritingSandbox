using System.Diagnostics;
using Microsoft.Extensions.Logging;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Events;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Binds;

public sealed class ProcessBindRequestHandler(IBindRequestStore requests, IQuoteRepository quotes,
    ISubmissionRepository submissions, ControlsEngine controls,
    TimeProvider timeProvider, ILogger<ProcessBindRequestHandler> logger)
{
    public async Task HandleAsync(BindRequested message, string messageId, string brokerRegion,
        CancellationToken cancellationToken)
    {
        if (await requests.HasProcessedMessageAsync(messageId, cancellationToken))
        {
            logger.LogInformation("Skipping already processed Bind message {MessageId}.", messageId);
            return;
        }

        if (await requests.TryRejectExpiredAsync(message.BindRequestId, cancellationToken))
        {
            Activity.Current?.SetTag("underwriting.bind.status", nameof(BindRequestStatus.Rejected));
            logger.LogInformation("Bind request {BindRequestId} finished with status {BindStatus} after its deadline.",
                message.BindRequestId, BindRequestStatus.Rejected);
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

        var evaluation = await EvaluateAsync(request, brokerRegion, cancellationToken);
        if (!await requests.TrySaveOutcomeAsync(request, messageId, evaluation, cancellationToken))
        {
            logger.LogInformation("Bind request {BindRequestId} was already completed during processing.", request.Id);
            return;
        }

        Activity.Current?.SetTag("underwriting.bind.status", request.Status.ToString());
        logger.LogInformation("Bind request {BindRequestId} finished with status {BindStatus}.", request.Id, request.Status);
    }

    private async Task<BindEvaluation> EvaluateAsync(BindRequest request, string brokerRegion,
        CancellationToken cancellationToken)
    {
        var optionId = request.QuoteOptionId;
        var quote = await quotes.FindByOptionAsync(optionId, cancellationToken);
        var option = quote?.Options.SingleOrDefault(candidate => candidate.Id == optionId);
        if (quote is null || option is null)
            return new BindEvaluation.Rejected(["Odabrana opcija ponude više nije dostupna."]);

        var submission = await submissions.FindAsync(quote.SubmissionId);
        if (submission is null)
            return new BindEvaluation.Rejected(["Submission za odabranu opciju više nije dostupan."]);

        var context = new ControlContext(submission, brokerRegion, ControlStage.Bind, quote, option);
        var report = await controls.EvaluateAsync(context, cancellationToken);
        var controlsEvent = ControlsEvaluatedEvent.Create(context, report, BindEvaluation.WorkerActorId,
            timeProvider.GetUtcNow(), request.Id);

        if (report.OverallStatus == ControlStatus.Passed)
            return new BindEvaluation.Approved(submission.Id, quote.Id, brokerRegion, submission.ClassOfBusiness,
                option.Limit, option.Premium)
            {
                ControlsEvent = controlsEvent
            };

        var reasons = report.Checks
            .Where(check => check.Result.Status is ControlStatus.Failed or ControlStatus.Amber)
            .Select(check => $"{check.Code}: {check.Result.Message}")
            .ToArray();
        return new BindEvaluation.Rejected(reasons.Length > 0 ? reasons : ["Bind zahtijeva ukupan rezultat kontrola Passed."])
        {
            ControlsEvent = controlsEvent
        };
    }
}
