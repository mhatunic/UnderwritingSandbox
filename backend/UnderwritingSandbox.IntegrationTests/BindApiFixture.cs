using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Confluent.Kafka;
using MongoDB.Driver;
using Npgsql;
using UnderwritingSandbox.Infrastructure.Persistence;
using Testcontainers.Kafka;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class BindApiFixture : IAsyncLifetime
{
    public const string EventsTopic = "bind-integration-events";

    private const int RabbitPort = 5672;
    private const int MongoPort = 27017;
    private const int KafkaPort = 9092;
    private const string RabbitUser = "underwriting_test";
    private const string RabbitPassword = "bind-test-local";

    private readonly PostgreSqlFixture _database = new();
    private readonly MessagingFailures _failures = new();
    private KafkaContainer? _kafka;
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
        _kafka = CreateKafka();
        await Task.WhenAll(_database.InitializeAsync(), _rabbitMq.StartAsync(), _mongo.StartAsync(), _kafka.StartAsync());
    }

    private KafkaContainer Kafka => _kafka ?? throw new InvalidOperationException("Kafka has not been initialized.");

    public string KafkaBootstrapServers => Kafka.GetBootstrapAddress();

    public Task StopKafkaAsync(CancellationToken cancellationToken) => Kafka.StopAsync(cancellationToken);

    public Task StartKafkaAsync(CancellationToken cancellationToken) => Kafka.StartAsync(cancellationToken);

    public Task<ErrorCode> WaitForKafkaPublishFailureAsync(CancellationToken cancellationToken) =>
        _failures.FirstPublishFailure.Task.WaitAsync(cancellationToken);

    public Task WaitForAuditInsertFailureAsync(CancellationToken cancellationToken) =>
        _failures.AuditInsertFailure.Task.WaitAsync(cancellationToken);

    public Task WaitForPortfolioWriteFailureAsync(CancellationToken cancellationToken) =>
        _failures.PortfolioWriteFailure.Task.WaitAsync(cancellationToken);

    public IMongoDatabase GetMongoDatabase() =>
        (_api ?? throw new InvalidOperationException("The Bind API fixture has not been initialized."))
        .Services.GetRequiredService<IMongoDatabase>();

    public HttpClient CreateClient()
    {
        _api ??= new BindApiFactory(_database.ConnectionString, _rabbitMq.Hostname,
            _rabbitMq.GetMappedPublicPort(RabbitPort),
            $"mongodb://{_mongo.Hostname}:{_mongo.GetMappedPublicPort(MongoPort)}", KafkaBootstrapServers, _failures);
        return _api.CreateClient();
    }

    public async Task StopApiAsync()
    {
        if (_api is null)
            return;

        await _api.DisposeAsync();
        _api = null;
    }

    public UnderwritingDbContext CreateContext() => _database.CreateContext();

    public async Task DisposeAsync()
    {
        try
        {
            await StopApiAsync();
        }
        finally
        {
            await Task.WhenAll(_database.DisposeAsync(), _rabbitMq.DisposeAsync().AsTask(),
                _mongo.DisposeAsync().AsTask(), _kafka?.DisposeAsync().AsTask() ?? Task.CompletedTask);
        }
    }

    private static KafkaContainer CreateKafka()
    {
        // Docker can choose a new dynamic mapping on restart. Pin the test broker to an OS-selected port.
        using var listener = TcpListener.Create(0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        return new KafkaBuilder("confluentinc/cp-kafka:7.5.12")
            .WithKRaft()
            .WithPortBinding(port, KafkaPort)
            .WithEnvironment("KAFKA_AUTO_CREATE_TOPICS_ENABLE", "false")
            .Build();
    }

    private sealed class BindApiFactory(string postgres, string rabbitHost, int rabbitPort, string mongo, string kafka,
        MessagingFailures failures)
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
            builder.ConfigureLogging(logging => logging.AddProvider(failures));
            return base.CreateHost(builder);
        }
    }

    private sealed class MessagingFailures : ILoggerProvider, ILogger
    {
        public TaskCompletionSource<ErrorCode> FirstPublishFailure { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AuditInsertFailure { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource PortfolioWriteFailure { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Dispose() { }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;

            if (exception is ProduceException<string, string> failure)
                FirstPublishFailure.TrySetResult(failure.Error.Code);
            if (exception?.InnerException is PostgresException { ConstraintName: "TestBlockAuditInsert" })
                AuditInsertFailure.TrySetResult();
            if (exception?.InnerException is MongoWriteException { WriteError.Code: 121 })
                PortfolioWriteFailure.TrySetResult();
        }
    }
}
