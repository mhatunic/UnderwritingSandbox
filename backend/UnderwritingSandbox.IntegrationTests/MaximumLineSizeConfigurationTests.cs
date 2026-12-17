using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Application.Controls;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class MaximumLineSizeConfigurationTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task LookupUsesBothNormalizedIdentifiersAndReturnsNullForMissingConfigurations()
    {
        await using var api = new ConfigurationApiFactory(database.ConnectionString, new Dictionary<string, string?>());
        using var client = api.CreateClient();
        var lookup = api.Services.GetRequiredService<IMaximumLineSizeLookup>();

        Assert.Equal(new MaximumLineSizeLimits(60m, 5_000_000m), lookup.Find(" demo_adria_europe ", " CYBER "));
        Assert.Equal(new MaximumLineSizeLimits(50m, 4_000_000m), lookup.Find("DEMO_ADRIA_EUROPE", "Property"));
        Assert.Equal(new MaximumLineSizeLimits(70m, 6_000_000m), lookup.Find("DEMO_ADRIA_NORTH", "Cyber"));
        Assert.Null(lookup.Find("DEMO_ADRIA_NORTH", "Property"));
        Assert.Null(lookup.Find(null, "Cyber"));
    }

    [Fact]
    public async Task ApiStartupRejectsDuplicateUnknownAndInvalidRules()
    {
        await using var api = new ConfigurationApiFactory(database.ConnectionString, new Dictionary<string, string?>
        {
            ["MaximumLineSize:Rules:1:LegalEntity"] = " demo_adria_europe ",
            ["MaximumLineSize:Rules:1:ClassOfBusiness"] = " cYbEr ",
            ["MaximumLineSize:Rules:2:LegalEntity"] = "DEMO_UNKNOWN",
            ["MaximumLineSize:Rules:2:ClassOfBusiness"] = " ",
            ["MaximumLineSize:Rules:2:OwnSharePercent"] = "101",
            ["MaximumLineSize:Rules:2:MaximumLine"] = "0"
        });

        var error = Assert.Throws<OptionsValidationException>(() => api.CreateClient());

        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:1 duplicates"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:LegalEntity"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:ClassOfBusiness"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:OwnSharePercent"));
        Assert.Contains(error.Failures, message => message.StartsWith("MaximumLineSize:Rules:2:MaximumLine"));
    }

    private sealed class ConfigurationApiFactory(string connectionString, Dictionary<string, string?> overrides)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [HostDefaults.EnvironmentKey] = "Testing",
                ["ConnectionStrings:Underwriting"] = connectionString
            }).AddInMemoryCollection(overrides));
            return base.CreateHost(builder);
        }
    }
}
