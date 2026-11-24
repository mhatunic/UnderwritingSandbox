using UnderwritingSandbox.Application.Licensing;

namespace UnderwritingSandbox.Application.Controls;

public sealed class LicensingRule(
    CheckLicensingHandler handler, IUnderwriterLocationProvider locations) : ISubmissionControl
{
    public string Code => "LICENSING";

    public Task<IReadOnlyList<ControlCheckResult>> EvaluateAsync(ControlContext context) =>
        Task.FromResult<IReadOnlyList<ControlCheckResult>>([
            new(handler.Handle(locations.GetLocation(), context.Submission.ProposedInsurerLegalEntityCode))]);
}
