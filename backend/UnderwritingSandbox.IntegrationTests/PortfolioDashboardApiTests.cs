using System.Net;
using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using StackExchange.Redis;
using UnderwritingSandbox.Application.Portfolio;
using UnderwritingSandbox.Infrastructure.Portfolio;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PortfolioDashboardApiTests(PostgreSqlFixture postgres) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task DisabledDashboardReportsTheFlagAndRejectsDirectRequestsBeforeResolvingTheReadModel()
    {
        await using var api = new PortfolioApiFactory(postgres.ConnectionString);
        using var http = api.CreateClient();

        await AssertFeatureAsync(http, expected: false);
        using var response = await http.GetAsync("/api/portfolio/limits");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("Development", null, true)]
    [InlineData("Testing", null, false)]
    [InlineData("Production", null, false)]
    [InlineData("Development", false, false)]
    [InlineData("Testing", true, true)]
    public async Task DashboardUsesEnvironmentDefaultAndHonorsAnExplicitOverride(
        string environment, bool? enabled, bool expected)
    {
        await using var api = new PortfolioApiFactory(postgres.ConnectionString,
            enabled: enabled, environment: environment);
        using var http = api.CreateClient();

        await AssertFeatureAsync(http, expected);
    }

    [Fact]
    public async Task DashboardCachesTotalsForSixtySecondsAndReadsMongoWhenRedisIsUnavailable()
    {
        const int mongoPort = 27017;
        const int redisPort = 6379;
        const string redisKey = "underwriting:portfolio:limits:v1";
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        await using var mongo = new ContainerBuilder("mongo:8.0")
            .WithPortBinding(mongoPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(mongoPort))
            .Build();
        await using var redis = new ContainerBuilder("redis:7.4-alpine")
            .WithPortBinding(redisPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("redis-cli", "ping"))
            .Build();
        await Task.WhenAll(mongo.StartAsync(token), redis.StartAsync(token));

        var mongoConnection = $"mongodb://{mongo.Hostname}:{mongo.GetMappedPublicPort(mongoPort)}";
        var redisConnection = $"{redis.Hostname}:{redis.GetMappedPublicPort(redisPort)}";
        await using var api = new PortfolioApiFactory(postgres.ConnectionString, mongoConnection, redisConnection, enabled: true);
        using var http = api.CreateClient();
        await AssertFeatureAsync(http, expected: true);
        using var redisClient = await ConnectionMultiplexer.ConnectAsync(redisConnection);
        var cache = redisClient.GetDatabase();
        var portfolio = new MongoPortfolioReadModel(api.Services.GetRequiredService<IMongoDatabase>());

        await portfolio.UpsertAsync(new BoundPolicyReadDocument(1, 11, 21, "EUROPE", "Cyber", 100_000.25m), token);
        Assert.False(await cache.KeyExistsAsync(redisKey));
        await AssertLimitAsync(100_000.25m);

        var firstTtl = await cache.KeyTimeToLiveAsync(redisKey);
        Assert.NotNull(firstTtl);
        Assert.InRange(firstTtl.Value, TimeSpan.FromSeconds(55), TimeSpan.FromSeconds(60));

        await portfolio.UpsertAsync(new BoundPolicyReadDocument(2, 12, 22, "EUROPE", "Cyber", 50_000.75m), token);

        // Speed up expiration in the test, then prove that a hit keeps the existing value and expiry.
        Assert.True(await cache.KeyExpireAsync(redisKey, TimeSpan.FromSeconds(5)));
        await AssertLimitAsync(100_000.25m);
        var hitTtl = await cache.KeyTimeToLiveAsync(redisKey);
        Assert.NotNull(hitTtl);
        Assert.InRange(hitTtl.Value, TimeSpan.Zero, TimeSpan.FromSeconds(5));

        Assert.True(await cache.KeyExpireAsync(redisKey, TimeSpan.FromMilliseconds(100)));
        while (await cache.KeyExistsAsync(redisKey))
            await Task.Delay(TimeSpan.FromMilliseconds(25), token);
        await AssertLimitAsync(150_001m);

        await redis.StopAsync(token);
        await portfolio.UpsertAsync(new BoundPolicyReadDocument(3, 13, 23, "EUROPE", "Cyber", 25_000m), token);
        await AssertLimitAsync(175_001m);

        async Task AssertLimitAsync(decimal expected)
        {
            using var response = await http.GetAsync("/api/portfolio/limits", token);
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            var totals = await response.Content.ReadFromJsonAsync<PortfolioLimitTotal[]>(token);
            Assert.NotNull(totals);
            Assert.Equal(new PortfolioLimitTotal("EUROPE", "Cyber", expected), Assert.Single(totals));
        }
    }

    private static async Task AssertFeatureAsync(HttpClient http, bool expected)
    {
        using var response = await http.GetAsync("/api/features");
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        var features = await response.Content.ReadFromJsonAsync<Dictionary<string, bool>>();
        Assert.NotNull(features);
        Assert.Equal(expected, features["portfolioDashboardEnabled"]);
    }

    private sealed class PortfolioApiFactory(string postgres, string? mongo = null, string? redis = null,
        bool? enabled = null, string environment = "Testing") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                if (mongo is null)
                {
                    services.RemoveAll<CachedPortfolioTotals>();
                    services.AddSingleton<CachedPortfolioTotals>(_ =>
                        throw new InvalidOperationException("A disabled dashboard must not resolve the read service."));
                }
            });

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var settings = new Dictionary<string, string?>
            {
                [HostDefaults.EnvironmentKey] = environment,
                ["ConnectionStrings:Underwriting"] = postgres,
                ["ConnectionStrings:Redis"] = redis ?? "127.0.0.1:1",
                ["MongoReadModel:ConnectionString"] = mongo ?? "mongodb://127.0.0.1:1"
            };
            if (enabled is bool value)
                settings["Features:PortfolioDashboardEnabled"] = value ? "true" : "false";

            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings));
            return base.CreateHost(builder);
        }
    }
}
