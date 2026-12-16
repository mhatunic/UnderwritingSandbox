using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using UnderwritingSandbox.Infrastructure.Persistence;
using Testcontainers.Kafka;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindApiFixture : IAsyncLifetime
{
    public const string EventsTopic = "bind-integration-events";

    private const int RabbitPort = 5672;
    private const int MongoPort = 27017;
    private const string RabbitUser = "underwriting_test";
    private const string RabbitPassword = "bind-test-local";

    private readonly PostgreSqlFixture _database = new();
    private readonly KafkaContainer _kafka = new KafkaBuilder("confluentinc/cp-kafka:7.5.12")
        .WithKRaft()
        .WithEnvironment("KAFKA_AUTO_CREATE_TOPICS_ENABLE", "false")
        .Build();
    private readonly IContainer _rabbitMq = new ContainerBuilder("rabbitmq:4.2-management")
        .WithEnvironment("RABBITMQ_DEFAULT_USER", RabbitUser)
        .WithEnvironment("RABBITMQ_DEFAULT_PASS", RabbitPassword)
        .WithPortBinding(RabbitPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(RabbitPort))
        .Build();
    private readonly IContainer _mongo = new ContainerBuilder("mongo:8.0")
        .WithPortBinding(MongoPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(MongoPort))
        .Build();

    private WebApplicationFactory<Program>? _api;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_database.InitializeAsync(), _rabbitMq.StartAsync(), _mongo.StartAsync(), _kafka.StartAsync());

        _api = new BindApiFactory(_database.ConnectionString, _rabbitMq.Hostname,
            _rabbitMq.GetMappedPublicPort(RabbitPort),
            $"mongodb://{_mongo.Hostname}:{_mongo.GetMappedPublicPort(MongoPort)}", KafkaBootstrapServers);
    }

    public string KafkaBootstrapServers => _kafka.GetBootstrapAddress();

    public HttpClient CreateClient() =>
        (_api ?? throw new InvalidOperationException("The Bind API fixture has not been initialized.")).CreateClient();

    public UnderwritingDbContext CreateContext() => _database.CreateContext();

    public async Task DisposeAsync()
    {
        try
        {
            if (_api is not null)
                await _api.DisposeAsync();
        }
        finally
        {
            await Task.WhenAll(_database.DisposeAsync(), _rabbitMq.DisposeAsync().AsTask(),
                _mongo.DisposeAsync().AsTask(), _kafka.DisposeAsync().AsTask());
        }
    }

    private sealed class BindApiFactory(string postgres, string rabbitHost, int rabbitPort, string mongo, string kafka)
        : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [HostDefaults.EnvironmentKey] = "Testing",
                ["ConnectionStrings:Underwriting"] = postgres,
                ["RabbitMq:HostName"] = rabbitHost,
                ["RabbitMq:Port"] = rabbitPort.ToString(CultureInfo.InvariantCulture),
                ["RabbitMq:UserName"] = RabbitUser,
                ["RabbitMq:Password"] = RabbitPassword,
                ["MongoReadModel:ConnectionString"] = mongo,
                ["Kafka:BootstrapServers"] = kafka,
                ["Kafka:Topic"] = EventsTopic
            }));
            return base.CreateHost(builder);
        }
    }
}
