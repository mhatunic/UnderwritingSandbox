namespace UnderwritingSandbox.Application.Controls;

public sealed record MaximumLineSizeLimits(decimal OwnSharePercent, decimal MaximumLine);

public interface IMaximumLineSizeLookup
{
    MaximumLineSizeLimits? Find(string? legalEntity, string? classOfBusiness);
}
