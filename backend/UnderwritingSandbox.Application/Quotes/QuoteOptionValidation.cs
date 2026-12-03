namespace UnderwritingSandbox.Application.Quotes;

internal static class QuoteOptionValidation
{
    private const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    internal static void Validate(Dictionary<string, string[]> errors,
        decimal? premium, decimal? limit, decimal? deductible)
    {
        ValidateAmount(errors, "premium", "Premium", premium);
        ValidateAmount(errors, "limit", "Limit", limit, mustBePositive: true);
        ValidateAmount(errors, "deductible", "Deductible", deductible);
    }

    internal static void ValidateAmount(Dictionary<string, string[]> errors, string field, string label,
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
