using UnderwritingSandbox.Application.Licensing;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Application.Controls;

public sealed class LicensingRule(
    CheckLicensingHandler handler, IUnderwriterLocationProvider locations) : ISubmissionControl
{
    public string Code => "LICENSING";

    public Task<ControlResult> EvaluateAsync(ControlContext context) =>
        Task.FromResult(handler.Handle(locations.GetLocation(), context.Submission.ProposedInsurerLegalEntityCode));
}
