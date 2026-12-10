namespace UnderwritingSandbox.Application.Binds;

public sealed class BindProcessingOptions
{
    public const string SectionName = "BindProcessing";

    public int TimeoutSeconds { get; init; } = 60;
    public TimeSpan Timeout => TimeSpan.FromSeconds(TimeoutSeconds);
}
