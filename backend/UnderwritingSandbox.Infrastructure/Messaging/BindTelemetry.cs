using System.Diagnostics;

namespace UnderwritingSandbox.Infrastructure.Messaging;

public static class BindTelemetry
{
    public const string SourceName = "UnderwritingSandbox.Bind";

    public static readonly ActivitySource Source = new(SourceName);
}
