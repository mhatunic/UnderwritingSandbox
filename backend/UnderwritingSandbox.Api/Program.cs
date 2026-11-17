using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Infrastructure.Brokers;
using UnderwritingSandbox.Domain.Brokers;
using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Infrastructure.Persistence;
using UnderwritingSandbox.Api.Submissions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Infrastructure.Submissions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddScoped<ISubmissionRepository, EfSubmissionRepository>();
builder.Services.AddScoped<CreateSubmissionHandler>();
builder.Services.AddScoped<IBrokerRepository, EfBrokerRepository>();

var connectionString = builder.Configuration.GetConnectionString("Underwriting");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:Underwriting is required.");

builder.Services.AddDbContext<UnderwritingDbContext>(options =>
    options.UseNpgsql(connectionString));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UnderwritingDbContext>();
    foreach (var name in new[] { "Adria Brokers", "Una Brokers", "Neretva Brokers" })
    {
        if (!await db.Brokers.AnyAsync(b => b.Name == name))
            db.Brokers.Add(new Broker(name));
    }
    await db.SaveChangesAsync();
}

app.MapGet("/brokers", async (IBrokerRepository brokers) =>
    Results.Ok((await brokers.GetAllAsync()).Select(b => new { b.Id, b.Name })));


app.MapGet("/", () => "Hello World!");

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "UnderwritingSandbox.Api"
}));

app.MapGet("/submissions", async (ISubmissionRepository store) =>
{
    var submissions = await store.GetAllAsync();
    return Results.Ok(submissions.Select(SubmissionResponse.From));
});

app.MapPost("/submissions", async Task<IResult> (
    CreateSubmissionRequest request,
    CreateSubmissionHandler handler) =>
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

    var submission = await handler.HandleAsync(
        request.InsuredName!,
        request.BrokerId!.Value,
        request.ClassOfBusiness!,
        request.Limit!.Value,
        request.InceptionDate!.Value
    );

    if (submission is null)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["brokerId"] = ["Odabrani broker ne postoji."]
        });

    return Results.Json(SubmissionResponse.From(submission), statusCode: StatusCodes.Status201Created);
});

app.Run();
