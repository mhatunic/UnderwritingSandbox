using UnderwritingSandbox.Application.Licensing;

namespace UnderwritingSandbox.Infrastructure.Licensing;

public sealed class ConfiguredUnderwriterLocationProvider(LicensingOptions options) : IUnderwriterLocationProvider
{
    private readonly string? _location = options.DemoUnderwriterLocation?.Trim();

    public string? GetLocation() => _location;
}
