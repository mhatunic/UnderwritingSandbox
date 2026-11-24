namespace UnderwritingSandbox.Domain.Controls;

public static class LicensingControl
{
    public static ControlResult Evaluate(LicensingDecision? decision) => decision switch
    {
        LicensingDecision.Allowed =>
            new(ControlStatus.Passed, "Underwriter može ugovarati osiguranje na odabranoj legal entity."),
        LicensingDecision.NotAllowed =>
            new(ControlStatus.Failed, "Lokacija underwritera nije odobrena za odabranu legal entity."),
        LicensingDecision.NotApplicable =>
            new(ControlStatus.NotApplicable, "Licensing provjera se ne primjenjuje na ovu kombinaciju."),
        _ => new(ControlStatus.Failed, "Licensing pravilo za ovu kombinaciju nije evidentirano.")
    };
}
