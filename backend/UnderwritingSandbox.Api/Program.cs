using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Api.Brokers;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Infrastructure.Brokers;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Api.Submissions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Application.Insureds;
using UnderwritingSandbox.Infrastructure.Insureds;
using UnderwritingSandbox.Infrastructure.Submissions;

const string brokerCheckRegion = "EUROPE";

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddScoped<ISubmissionRepository, EfSubmissionRepository>();
builder.Services.AddScoped<CreateSubmissionHandler>();
builder.Services.AddScoped<CheckBrokerHandler>();
builder.Services.AddScoped<ISubmissionControl, BrokerApprovalRule>();
builder.Services.AddScoped<ControlsEngine>();
builder.Services.AddScoped<IBrokerRepository, EfBrokerRepository>();
builder.Services.AddScoped<ICustomerReviewQuery, EfCustomerReviewQuery>();

var connectionString = builder.Configuration.GetConnectionString("Underwriting");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Underwriting is required.");

builder.Services.AddDbContext<UnderwritingDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UnderwritingDbContext>();
    await BrokerSeedData.SeedAsync(db);
}

app.MapGet("/brokers", async (IBrokerRepository brokers) =>
    Results.Ok((await brokers.GetAllAsync()).Select(b => new { b.Id, b.Name })));

app.MapGet("/brokers/{brokerId:int}/check", async Task<IResult> (
    int brokerId, string? stage, CheckBrokerHandler handler) =>
{
    if (!Enum.TryParse<ControlStage>(stage ?? "Quote", ignoreCase: true, out var parsedStage)
        || !Enum.IsDefined(parsedStage))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["stage"] = ["Stage mora biti Quote ili Bind."]
        });
    }

    var result = await handler.HandleAsync(brokerId, brokerCheckRegion, parsedStage);

    return Results.Ok(new BrokerCheckResponse(
        brokerId, brokerCheckRegion, parsedStage.ToString(), result.Status.ToString(), result.Message));
});


app.MapGet("/", () => "Hello World!");

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "UnderwritingSandbox.Api"
}));

app.MapGet("/api/customers/review", async (ICustomerReviewQuery query, CancellationToken cancellationToken) =>
    Results.Ok(await query.GetAsync(cancellationToken)));

app.MapGet("/submissions", async (ISubmissionRepository store) =>
{
    var submissions = await store.GetAllAsync();
    return Results.Ok(submissions.Select(SubmissionResponse.From));
});

app.MapGet("/submissions/{id:int}", async Task<IResult> (int id, ISubmissionRepository store) =>
{
    var submission = await store.FindAsync(id);
    return submission is null
        ? Results.NotFound()
        : Results.Ok(SubmissionResponse.From(submission));
});

app.MapGet("/submissions/{id:int}/controls", async Task<IResult> (
    int id, ISubmissionRepository store, ControlsEngine engine, CancellationToken cancellationToken) =>
{
    var submission = await store.FindAsync(id);
    if (submission is null)
        return Results.NotFound();

    var report = await engine.EvaluateAsync(
        new ControlContext(submission, brokerCheckRegion, ControlStage.Quote), cancellationToken);

    return Results.Ok(new
    {
        submissionId = id,
        stage = ControlStage.Quote.ToString(),
        overallStatus = report.OverallStatus.ToString(),
        checks = report.Checks.Select(check => new
        {
            code = check.Code,
            status = check.Result.Status.ToString(),
            message = check.Result.Message
        })
    });
});

app.MapPost("/submissions", async Task<IResult> (
    CreateSubmissionRequest request,
    CreateSubmissionHandler handler,
    CancellationToken cancellationToken) =>
{
    var errors = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(request.InsuredName))
        errors["insuredName"] = ["Insured name je obavezan."];

    if (request.BrokerId is null or <= 0)
        errors["brokerId"] = ["Broker je obavezan."];

    if (string.IsNullOrWhiteSpace(request.ClassOfBusiness))
        errors["classOfBusiness"] = ["Class of business je obavezan."];

    if (request.Limit is null or <= 0)
        errors["limit"] = ["Limit mora biti veci od nule."];

    if (request.InceptionDate is null)
        errors["inceptionDate"] = ["Inception date je obavezan."];

    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var result = await handler.HandleAsync(
        request.InsuredName!,
        request.BrokerId!.Value,
        request.ClassOfBusiness!,
        request.Limit!.Value,
        request.InceptionDate!.Value,
        cancellationToken
    );

    return result switch
    {
        CreateSubmissionResult.Created created => Results.Json(
            SubmissionResponse.From(created.Submission), statusCode: StatusCodes.Status201Created),
        CreateSubmissionResult.InvalidBroker => Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["brokerId"] = ["Odabrani broker ne postoji."]
        }),
        CreateSubmissionResult.AmbiguousInsuredName => Results.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["insuredName"] = ["Više klijenata ima ovo ime. Potreban je pregled zapisa."]
            }, statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException("Unknown submission creation result.")
    };
});

app.Run();
