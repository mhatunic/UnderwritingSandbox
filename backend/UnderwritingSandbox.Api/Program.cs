using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UnderwritingSandbox.Api.Brokers;
using UnderwritingSandbox.Api.Customers;
using UnderwritingSandbox.Api.Licensing;
using UnderwritingSandbox.Api.Submissions;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Insureds;
using UnderwritingSandbox.Application.Licensing;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Infrastructure.Brokers;
using UnderwritingSandbox.Infrastructure.Insureds;
using UnderwritingSandbox.Infrastructure.Licensing;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Infrastructure.Submissions;

const string brokerCheckRegion = "EUROPE";

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddScoped<ISubmissionRepository, EfSubmissionRepository>();
builder.Services.AddScoped<CreateSubmissionHandler>();
builder.Services.AddScoped<CheckBrokerHandler>();
builder.Services.AddScoped<ISubmissionControl, BrokerApprovalRule>();
builder.Services.AddScoped<ISubmissionControl, CustomerValidationRule>();
builder.Services.AddScoped<ISubmissionControl, LicensingRule>();
builder.Services.AddScoped<ControlsEngine>();
builder.Services.AddScoped<IBrokerRepository, EfBrokerRepository>();
builder.Services.AddScoped<ICustomerReviewQuery, EfCustomerReviewQuery>();
builder.Services.AddScoped<ICustomerVerificationStore, EfCustomerVerificationStore>();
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

var connectionString = builder.Configuration.GetConnectionString("Underwriting");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Underwriting is required.");

builder.Services.AddDbContext<UnderwritingDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

// Initialize the rule matrix at startup so it changes only when the API restarts.
app.Services.GetRequiredService<ILicensingRuleLookup>();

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

app.MapBrokerEndpoints(brokerCheckRegion);
app.MapCustomerReviewEndpoints();
app.MapLicensingEndpoints();
app.MapSubmissionEndpoints(brokerCheckRegion);

app.Run();
