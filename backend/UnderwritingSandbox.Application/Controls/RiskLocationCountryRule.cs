using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public interface IRiskLocationCountryLookup
{
    ControlStatus? FindStatus(string countryCode);
}

public sealed class RiskLocationCountryRule(IRiskLocationCountryLookup countries) : ISubmissionControl
{
    public string Code => "RISK_LOCATION_COUNTRY";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context)
    {
        var locations = context.Submission.RiskLocations;
        if (locations.Count == 0)
            return Task.FromResult<IReadOnlyList<ControlCheckResult>>([
                new(new ControlResult(ControlStatus.Failed, "Submission nema sačuvanih lokacija rizika."))]);

        return Task.FromResult<IReadOnlyList<ControlCheckResult>>(locations.Select(location =>
            new ControlCheckResult(RiskLocationCountryControl.Evaluate(
                location.CountryCode, countries.FindStatus(location.CountryCode)), location.Id)).ToArray());
    }
}
