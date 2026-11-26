namespace UnderwritingSandbox.Domain.Controls;

public static class RiskLocationCountryControl
{
    public static ControlResult Evaluate(string countryCode, ControlStatus? configuredStatus) => configuredStatus switch
    {
        ControlStatus.Passed => new(ControlStatus.Passed, $"Lokacija u {countryCode} prolazi sandbox provjeru."),
        ControlStatus.Amber => new(ControlStatus.Amber, $"Lokacija u {countryCode} traži dodatni pregled."),
        ControlStatus.Failed => new(ControlStatus.Failed, $"Lokacija u {countryCode} je blokirana sandbox pravilom."),
        _ => new(ControlStatus.Failed, $"Sandbox pravilo za državu {countryCode} nije evidentirano.")
    };
}
