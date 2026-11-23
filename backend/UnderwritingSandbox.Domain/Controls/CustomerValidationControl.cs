using UnderwritingSandbox.Domain.Insureds;

namespace UnderwritingSandbox.Domain.Controls;

public static class CustomerValidationControl
{
    public static ControlResult Evaluate(
        InsuredVerificationStatus? verificationStatus, ControlStage stage)
    {
        if (stage is not (ControlStage.Quote or ControlStage.Bind or ControlStage.Nbi))
            return new(ControlStatus.Failed, "Nepoznata faza provjere klijenta.");

        return verificationStatus switch
        {
            InsuredVerificationStatus.Verified =>
                new(ControlStatus.Passed, "Klijent je provjeren."),
            InsuredVerificationStatus.Pending when stage == ControlStage.Nbi =>
                new(ControlStatus.Amber, "NBI je dozvoljen. Klijent mora biti provjeren prije obavezujućeg Quotea ili Binda."),
            InsuredVerificationStatus.Pending =>
                new(ControlStatus.Failed, "Klijent čeka provjeru. Quote ili Bind ne može nastaviti."),
            _ => new(ControlStatus.Failed, "Status provjere klijenta nije evidentiran.")
        };
    }
}
