using UnderwritingSandbox.Domain.Quotes;

namespace UnderwritingSandbox.Domain.Controls;

public static class QuotePricingControl
{
    public static ControlResult Evaluate(Quote? quote)
    {
        if (quote is null)
            return new(ControlStatus.Failed, "Odaberi quote za Bind provjeru.");

        if (quote.TechnicalPrice is null || quote.BenchmarkPrice is null)
            return new(ControlStatus.Failed, "Quoteu nedostaje technical price ili benchmark price.");

        if (quote.IsRenewal is null)
            return new(ControlStatus.Failed, "Nije evidentirano je li quote za obnovu postojeće police.");

        if (quote.IsRenewal == true &&
            (quote.ExpiringPremium is null or <= 0m || quote.EffectiveRateChangePercent is null))
            return new(ControlStatus.Failed, "Za renewal su potrebni expiring premium i rate change.");

        return new(ControlStatus.Passed, "Quote ima sve potrebne pricing metrike za Bind.");
    }
}
