using UnderwritingSandbox.Application.Messaging;

namespace UnderwritingSandbox.Application.Quotes.CreateQuote;

public sealed class CreateQuoteValidationBehavior : IPipelineBehavior<CreateQuoteCommand, CreateQuoteResult>
{
    public Task<CreateQuoteResult> HandleAsync(CreateQuoteCommand request,
        RequestContinuation<CreateQuoteResult> next, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.SubmissionId <= 0)
            errors["submissionId"] = ["Odaberi važeći submission."];

        QuoteOptionValidation.Validate(errors, request.Premium, request.Limit, request.Deductible);
        if (request.IsRenewal)
            QuoteOptionValidation.ValidateAmount(errors, "expiringPremium", "Expiring premium", request.ExpiringPremium, mustBePositive: true);
        else if (request.ExpiringPremium is not null)
            errors["expiringPremium"] = ["Expiring premium se unosi samo za renewal."];

        return errors.Count == 0
            ? next()
            : Task.FromResult<CreateQuoteResult>(new CreateQuoteResult.Invalid(errors));
    }
}
