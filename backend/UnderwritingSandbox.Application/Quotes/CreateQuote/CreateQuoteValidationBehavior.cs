using UnderwritingSandbox.Application.Messaging;

namespace UnderwritingSandbox.Application.Quotes.CreateQuote;

public sealed class CreateQuoteValidationBehavior : IPipelineBehavior<CreateQuoteCommand, CreateQuoteResult>
{
    private const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    public Task<CreateQuoteResult> HandleAsync(CreateQuoteCommand request,
        RequestContinuation<CreateQuoteResult> next, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.SubmissionId <= 0)
            errors["submissionId"] = ["Odaberi važeći submission."];

        ValidateAmount(errors, "premium", "Premium", request.Premium);
        ValidateAmount(errors, "limit", "Limit", request.Limit, mustBePositive: true);
        ValidateAmount(errors, "deductible", "Deductible", request.Deductible);
        if (request.IsRenewal)
            ValidateAmount(errors, "expiringPremium", "Expiring premium", request.ExpiringPremium, mustBePositive: true);
        else if (request.ExpiringPremium is not null)
            errors["expiringPremium"] = ["Expiring premium se unosi samo za renewal."];

        return errors.Count == 0
            ? next()
            : Task.FromResult<CreateQuoteResult>(new CreateQuoteResult.Invalid(errors));
    }

    private static void ValidateAmount(Dictionary<string, string[]> errors, string field, string label,
        decimal? amount, bool mustBePositive = false)
    {
        if (amount is null)
            errors[field] = [$"{label} je obavezan."];
        else if (amount < 0m || (mustBePositive && amount == 0m))
            errors[field] = [mustBePositive ? $"{label} mora biti veći od nule." : $"{label} ne može biti negativan."];
        else if (amount > MaximumAmount || decimal.Round(amount.Value, 2) != amount.Value)
            errors[field] = [$"{label} može imati do 16 cijelih cifara i dvije decimale."];
    }
}
