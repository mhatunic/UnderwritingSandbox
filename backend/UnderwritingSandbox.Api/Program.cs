using UnderwritingSandbox.Api.Submissions;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Infrastructure.Submissions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<ISubmissionRepository, InMemorySubmissionStore>();
builder.Services.AddScoped<CreateSubmissionHandler>();

var app = builder.Build();

app.MapGet("/", () => "Hello World!");

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "UnderwritingSandbox.Api"
}));

app.MapGet("/submissions", (ISubmissionRepository store) =>
    Results.Ok(store.GetAll()));

app.MapPost("/submissions", IResult (
    CreateSubmissionRequest request,
    CreateSubmissionHandler handler) =>
{
    var errors = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(request.InsuredName))
        errors["insuredName"] = ["Insured name je obavezan."];

    if (string.IsNullOrWhiteSpace(request.Broker))
        errors["broker"] = ["Broker je obavezan."];

    if (string.IsNullOrWhiteSpace(request.ClassOfBusiness))
        errors["classOfBusiness"] = ["Class of business je obavezan."];

    if (request.Limit is null or <= 0)
        errors["limit"] = ["Limit mora biti veci od nule."];

    if (request.InceptionDate is null)
        errors["inceptionDate"] = ["Inception date je obavezan."];

    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var submission = handler.Handle(
        request.InsuredName!,
        request.Broker!,
        request.ClassOfBusiness!,
        request.Limit!.Value,
        request.InceptionDate!.Value
    );

    return Results.Json(submission, statusCode: StatusCodes.Status201Created);
});

app.Run();
