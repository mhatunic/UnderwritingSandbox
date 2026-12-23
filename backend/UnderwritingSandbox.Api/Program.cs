using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using MongoDB.Driver;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Quartz;
using StackExchange.Redis;
using UnderwritingSandbox.Api.Authority;
using UnderwritingSandbox.Api.Audit;
using UnderwritingSandbox.Api.Binds;
using UnderwritingSandbox.Api.Brokers;
using UnderwritingSandbox.Api.Customers;
using UnderwritingSandbox.Api.Events;
using UnderwritingSandbox.Api.Features;
using UnderwritingSandbox.Api.Health;
using UnderwritingSandbox.Api.Licensing;
using UnderwritingSandbox.Api.MaximumLineSize;
using UnderwritingSandbox.Api.Policies;
using UnderwritingSandbox.Api.Portfolio;
using UnderwritingSandbox.Api.PostBind;
using UnderwritingSandbox.Api.Quotes;
using UnderwritingSandbox.Api.Sanctions;
using UnderwritingSandbox.Api.Submissions;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Application.Audit;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Insureds;
using UnderwritingSandbox.Application.Licensing;
using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Application.PostBind;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Quotes.CreateQuote;
using UnderwritingSandbox.Application.Sanctions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Infrastructure.Audit;
using UnderwritingSandbox.Infrastructure.Binds;
using UnderwritingSandbox.Infrastructure.Brokers;
using UnderwritingSandbox.Infrastructure.Insureds;
using UnderwritingSandbox.Infrastructure.Licensing;
using UnderwritingSandbox.Infrastructure.MaximumLineSize;
using UnderwritingSandbox.Infrastructure.Messaging;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Infrastructure.Policies;
using UnderwritingSandbox.Infrastructure.Portfolio;
using UnderwritingSandbox.Infrastructure.PostBind;
using UnderwritingSandbox.Infrastructure.Quotes;
using UnderwritingSandbox.Infrastructure.RiskLocations;
using UnderwritingSandbox.Infrastructure.Sanctions;
using UnderwritingSandbox.Infrastructure.Submissions;

const string brokerCheckRegion = "EUROPE";
const string readinessTag = "ready";

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddSimpleConsole(options =>
{
    options.IncludeScopes = true;
    options.SingleLine = true;
});
builder.Logging.Configure(options =>
    options.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId);

var consoleTracingEnabled = builder.Configuration.GetValue<bool>("Observability:ConsoleTracingEnabled");

builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("UnderwritingSandbox.Api"))
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation()
            .AddSource(BindTelemetry.SourceName, UnderwritingKafkaTelemetry.SourceName);

        if (consoleTracingEnabled)
            tracing.AddConsoleExporter();
    });

builder.Services.AddOptions<FeatureOptions>().BindConfiguration(FeatureOptions.SectionName);
builder.Services.AddScoped<ISubmissionRepository, EfSubmissionRepository>();
builder.Services.AddScoped<CreateSubmissionHandler>();
builder.Services.AddScoped(typeof(Mediator<,>));
builder.Services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
builder.Services.AddScoped<IPipelineBehavior<CreateQuoteCommand, CreateQuoteResult>, CreateQuoteValidationBehavior>();
builder.Services.AddScoped<IRequestHandler<CreateQuoteCommand, CreateQuoteResult>, CreateQuoteHandler>();
builder.Services.AddScoped<IQuoteRepository, EfQuoteRepository>();
builder.Services.AddScoped<IBindRequestStore, EfBindRequestStore>();
builder.Services.AddScoped<RequestBindHandler>();
builder.Services.AddScoped<ProcessBindRequestHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOptions<BindProcessingOptions>()
    .BindConfiguration(BindProcessingOptions.SectionName)
    .Validate(options => options.TimeoutSeconds > 0, "BindProcessing:TimeoutSeconds must be positive.")
    .Validate(options => options.RationalePremiumThreshold >= 0m,
        "BindProcessing:RationalePremiumThreshold must be non-negative.")
    .ValidateOnStart();
builder.Services.AddHostedService<BindTimeoutWorker>();
builder.Services.AddScoped<IPostBindReminderStore, EfPostBindReminderStore>();
builder.Services.AddQuartz(quartz =>
{
    quartz.AddJob<PostBindReminderJob>(job => job.WithIdentity(PostBindReminderJob.Key));
    quartz.AddTrigger(trigger => trigger
        .WithIdentity("daily-post-bind-reminders")
        .ForJob(PostBindReminderJob.Key)
        .WithCronSchedule("0 0 8 * * ?", schedule => schedule
            .InTimeZone(TimeZoneInfo.Utc)
            .WithMisfireInstruction(CronTriggerMisfireInstruction.FireAndProceed)));
});
builder.Services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
builder.Services.AddOptions<BindRabbitMqOptions>().BindConfiguration(BindRabbitMqOptions.SectionName);
builder.Services.AddSingleton<BindRabbitMqConnection>();
builder.Services.AddSingleton<BindDeadLetterReplay>();
builder.Services.AddSingleton<RabbitMqBindRequestedPublisher>();
builder.Services.AddScoped<BindOutboxDispatch>();
builder.Services.AddHostedService<BindOutboxDispatcher>();
builder.Services.AddOptions<UnderwritingKafkaOptions>()
    .BindConfiguration(UnderwritingKafkaOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .Validate(options => !string.IsNullOrWhiteSpace(options.BootstrapServers) && !string.IsNullOrWhiteSpace(options.Topic)
        && !string.IsNullOrWhiteSpace(options.AuditGroupId) && !string.IsNullOrWhiteSpace(options.PortfolioGroupId)
        && options.AuditGroupId != options.PortfolioGroupId,
        "Kafka requires bootstrap servers, a topic and distinct audit and portfolio consumer group IDs.")
    .ValidateOnStart();
builder.Services.AddSingleton<UnderwritingKafkaPublisher>();
builder.Services.AddScoped<UnderwritingOutboxDispatch>();
builder.Services.AddHostedService<UnderwritingOutboxDispatcher>();
builder.Services.AddScoped<IAuditEntryStore, EfAuditEntryStore>();
builder.Services.AddHostedService<UnderwritingAuditConsumer>();
builder.Services.AddHostedService(services => new BindRequestWorker(
    services.GetRequiredService<BindRabbitMqConnection>(), services.GetRequiredService<IServiceScopeFactory>(),
    services.GetRequiredService<ILogger<BindRequestWorker>>(), brokerCheckRegion));
builder.Services.AddOptions<MongoQuoteReadModelOptions>()
    .BindConfiguration(MongoQuoteReadModelOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString) && !string.IsNullOrWhiteSpace(options.DatabaseName),
        "MongoReadModel requires a connection string and database name.")
    .ValidateOnStart();
builder.Services.AddSingleton<IMongoClient>(services =>
{
    var options = services.GetRequiredService<IOptions<MongoQuoteReadModelOptions>>().Value;
    var settings = MongoClientSettings.FromConnectionString(options.ConnectionString);
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(3);
    return new MongoClient(settings);
});
builder.Services.AddSingleton<IMongoDatabase>(services =>
{
    var options = services.GetRequiredService<IOptions<MongoQuoteReadModelOptions>>().Value;
    return services.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName);
});
builder.Services.AddSingleton<MongoQuoteReadModel>();
builder.Services.AddSingleton<MongoPortfolioReadModel>();
builder.Services.AddStackExchangeRedisCache(options =>
{
    var configuration = ConfigurationOptions.Parse(builder.Configuration.GetConnectionString("Redis")
        ?? throw new InvalidOperationException("ConnectionStrings:Redis is required."));
    configuration.AbortOnConnectFail = false;
    configuration.ConnectRetry = 0;
    configuration.ConnectTimeout = 1_000;
    configuration.AsyncTimeout = 1_000;
    configuration.BacklogPolicy = BacklogPolicy.FailFast;
    options.ConfigurationOptions = configuration;
    options.InstanceName = "underwriting:";
});
builder.Services.AddSingleton<CachedPortfolioTotals>();
builder.Services.AddHostedService<PortfolioPolicyBoundConsumer>();
var readinessTimeout = TimeSpan.FromSeconds(5);
builder.Services.AddHealthChecks()
    .AddCheck<PostgreSqlHealthCheck>("postgresql", tags: [readinessTag], timeout: readinessTimeout)
    .AddCheck<MongoQuoteReadModelHealthCheck>("mongodb", tags: [readinessTag], timeout: readinessTimeout)
    .AddCheck<RabbitMqHealthCheck>("rabbitmq", tags: [readinessTag], timeout: readinessTimeout)
    .AddCheck<KafkaHealthCheck>("kafka", tags: [readinessTag], timeout: readinessTimeout);
builder.Services.AddScoped<AddQuoteOptionHandler>();
builder.Services.AddScoped<OverrideQuoteRateChangeHandler>();
builder.Services.AddScoped<QuoteEventPublisher>();
builder.Services.AddScoped<EfQuoteProjectionSource>();
builder.Services.AddSingleton<QuoteProjectionQueue>();
builder.Services.AddSingleton<IQuoteCreatedHandler>(services => services.GetRequiredService<QuoteProjectionQueue>());
builder.Services.AddSingleton<IQuoteUpdatedHandler>(services => services.GetRequiredService<QuoteProjectionQueue>());
builder.Services.AddHostedService<QuoteProjectionWorker>();
builder.Services.AddScoped<CheckBrokerHandler>();
builder.Services.AddScoped<ISubmissionControl, BrokerApprovalRule>();
builder.Services.AddScoped<ISubmissionControl, CustomerValidationRule>();
builder.Services.AddScoped<ISubmissionControl, LicensingRule>();
builder.Services.AddScoped<ISubmissionControl, RiskLocationCountryRule>();
builder.Services.AddScoped<ISubmissionControl, SanctionsScreeningRule>();
builder.Services.AddScoped<ISubmissionControl, QuotePricingRule>();
builder.Services.AddScoped<ISubmissionControl, UnderwritingAuthorityRule>();
builder.Services.AddScoped<ISubmissionControl, MaximumLineSizeRule>();
builder.Services.AddScoped<ControlsEngine>();
builder.Services.AddScoped<IBrokerRepository, EfBrokerRepository>();
builder.Services.AddScoped<ICustomerReviewQuery, EfCustomerReviewQuery>();
builder.Services.AddScoped<IAuditTrailQuery, EfAuditTrailQuery>();
builder.Services.AddScoped<IIssuedPolicyQuery, EfIssuedPolicyQuery>();
builder.Services.AddScoped<IPolicyFileStore, EfPolicyFileStore>();
builder.Services.AddScoped<ICustomerVerificationStore, EfCustomerVerificationStore>();
builder.Services.AddSingleton<IValidateOptions<UnderwritingAuthorityOptions>, UnderwritingAuthorityOptionsValidator>();
builder.Services.AddOptions<UnderwritingAuthorityOptions>()
    .BindConfiguration(UnderwritingAuthorityOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .ValidateOnStart();
builder.Services.AddSingleton<IUnderwriterAuthorityProvider, ConfiguredUnderwriterAuthorityProvider>();
builder.Services.AddScoped<IAuthorityReferralStore, EfAuthorityReferralStore>();
builder.Services.AddScoped<AuthorityReferralHandler>();
builder.Services.AddSingleton<IValidateOptions<LicensingOptions>, LicensingOptionsValidator>();
builder.Services.AddOptions<LicensingOptions>()
    .BindConfiguration(LicensingOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .ValidateOnStart();
builder.Services.AddSingleton<ILicensingRuleLookup>(services =>
    new ConfiguredLicensingRuleLookup(services.GetRequiredService<IOptions<LicensingOptions>>().Value));
builder.Services.AddSingleton<IInsurerLegalEntityCatalog>(services =>
    new ConfiguredInsurerLegalEntityCatalog(services.GetRequiredService<IOptions<LicensingOptions>>().Value));
builder.Services.AddSingleton<IUnderwriterLocationProvider>(services =>
    new ConfiguredUnderwriterLocationProvider(services.GetRequiredService<IOptions<LicensingOptions>>().Value));
builder.Services.AddScoped<CheckLicensingHandler>();
builder.Services.AddSingleton<IValidateOptions<MaximumLineSizeOptions>, MaximumLineSizeOptionsValidator>();
builder.Services.AddOptions<MaximumLineSizeOptions>()
    .BindConfiguration(MaximumLineSizeOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .ValidateOnStart();
builder.Services.AddSingleton<IMaximumLineSizeLookup>(services =>
    new ConfiguredMaximumLineSizeLookup(services.GetRequiredService<IOptions<MaximumLineSizeOptions>>().Value));
builder.Services.AddOptions<RiskLocationCountryOptions>()
    .BindConfiguration(RiskLocationCountryOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .Validate(options => options.Countries is { Count: > 0 } && options.Countries.All(rule =>
        rule.Key.Length == 2 && rule.Key.All(letter => letter is >= 'A' and <= 'Z') &&
        rule.Value is ControlStatus.Passed or ControlStatus.Amber or ControlStatus.Failed),
        "RiskLocationControls:Countries must contain two-letter country codes and Passed, Amber or Failed statuses.")
    .ValidateOnStart();
builder.Services.AddSingleton<IRiskLocationCountryLookup>(services =>
    new ConfiguredRiskLocationCountryLookup(services.GetRequiredService<IOptions<RiskLocationCountryOptions>>().Value));
builder.Services.AddSingleton<IValidateOptions<SanctionsOptions>, SanctionsOptionsValidator>();
builder.Services.AddOptions<SanctionsOptions>()
    .BindConfiguration(SanctionsOptions.SectionName, binder => binder.ErrorOnUnknownConfiguration = true)
    .ValidateOnStart();
builder.Services.AddSingleton<ISanctionsList>(services =>
    new ConfiguredSanctionsList(services.GetRequiredService<IOptions<SanctionsOptions>>().Value));
builder.Services.AddScoped<ISanctionsFalsePositiveStore, EfSanctionsFalsePositiveStore>();
builder.Services.AddScoped<ISanctionsAttestationStore, EfSanctionsAttestationStore>();
builder.Services.AddScoped<SanctionsScreening>();

var connectionString = builder.Configuration.GetConnectionString("Underwriting");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Underwriting is required.");

builder.Services.AddDbContext<UnderwritingDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

// Initialize the rule matrix at startup so it changes only when the API restarts.
app.Services.GetRequiredService<ILicensingRuleLookup>();
app.Services.GetRequiredService<IRiskLocationCountryLookup>();

// Validate the sanctions list before startup work touches the database.
app.Services.GetRequiredService<ISanctionsList>();

// The seed below runs before the host starts, so validate authority options before accessing the database.
_ = app.Services.GetRequiredService<IOptions<UnderwritingAuthorityOptions>>().Value;

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UnderwritingDbContext>();
    await BrokerSeedData.SeedAsync(db);
}

app.MapGet("/", () => "Hello World!");

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "UnderwritingSandbox.Api"
}));
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(readinessTag),
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString())
    }, context.RequestAborted)
});
app.MapHealthChecks("/health/mongodb",
    new HealthCheckOptions { Predicate = check => check.Name == "mongodb" });

app.MapBrokerEndpoints(brokerCheckRegion);
app.MapCustomerReviewEndpoints();
app.MapLicensingEndpoints();
app.MapSanctionsEndpoints();
app.MapSubmissionEndpoints(brokerCheckRegion);
app.MapAuditEndpoints();
app.MapFeatureEndpoints();
app.MapPortfolioEndpoints();
app.MapQuoteEndpoints(brokerCheckRegion);
app.MapAuthorityReferralEndpoints();
app.MapBindEndpoints();
app.MapPolicyEndpoints();
app.MapPolicyFileEndpoints();
if (app.Services.GetRequiredService<IOptions<BindRabbitMqOptions>>().Value.EnableDeadLetterReplay)
    app.MapBindDeadLetterEndpoints();

app.Run();

public partial class Program { }
