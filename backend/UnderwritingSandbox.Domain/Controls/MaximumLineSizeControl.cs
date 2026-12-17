namespace UnderwritingSandbox.Domain.Controls;

public static class MaximumLineSizeControl
{
    public static ControlResult Evaluate(ControlStage stage, decimal optionLimit, decimal ownSharePercent,
        decimal maximumLine)
    {
        if (stage is not (ControlStage.Quote or ControlStage.Bind))
            return new(ControlStatus.NotApplicable, "Provjera maksimalne linije primjenjuje se na Quote i Bind.");

        if (optionLimit <= 0m)
            return new(ControlStatus.Failed, "Limit quote opcije mora biti veći od nule.");

        if (ownSharePercent is <= 0m or > 100m || maximumLine <= 0m)
            return new(ControlStatus.Failed, "Udio osiguravača i maksimum moraju biti ispravno konfigurirani.");

        var ourLine = optionLimit * (ownSharePercent / 100m);
        if (ourLine <= maximumLine)
            return new(ControlStatus.Passed, "Naš udio u limitu je unutar maksimalne linije.");

        return new(ControlStatus.Failed, FormattableString.Invariant(
            $"Naš udio u limitu ({ourLine:G29}) premašuje maksimalnu liniju ({maximumLine:G29})."));
    }
}
