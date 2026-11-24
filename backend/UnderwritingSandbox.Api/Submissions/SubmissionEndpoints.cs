using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Api.Submissions;

internal static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this IEndpointRouteBuilder app, string brokerCheckRegion)
    {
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
            int id, string? stage, ISubmissionRepository store, ControlsEngine engine,
            CancellationToken cancellationToken) =>
        {
            var controlStage = stage?.Trim().ToUpperInvariant() switch
            {
                null or "QUOTE" => ControlStage.Quote,
                "BIND" => ControlStage.Bind,
                "NBI" => ControlStage.Nbi,
                _ => (ControlStage?)null
            };

            if (controlStage is null)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["stage"] = ["Stage mora biti Quote, Bind ili NBI."]
                });

            var submission = await store.FindAsync(id);
            if (submission is null)
                return Results.NotFound();

            var report = await engine.EvaluateAsync(
                new ControlContext(submission, brokerCheckRegion, controlStage.Value), cancellationToken);

            return Results.Ok(new
            {
                submissionId = id,
                stage = controlStage == ControlStage.Nbi ? "NBI" : controlStage.Value.ToString(),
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

            var locations = request.RiskLocations ?? [];
            for (var index = 0; index < locations.Length; index++)
            {
                var location = locations[index];
                if (string.IsNullOrWhiteSpace(location?.Name))
                    errors[$"riskLocations[{index}].name"] = ["Unesi naziv lokacije."];
                if (!RiskLocation.HasValidCountryCode(location?.CountryCode))
                    errors[$"riskLocations[{index}].countryCode"] = ["Unesi dvoslovni kod države, npr. BA."];
            }

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var result = await handler.HandleAsync(
                request.InsuredName!,
                request.BrokerId!.Value,
                request.ClassOfBusiness!,
                request.Limit!.Value,
                request.InceptionDate!.Value,
                request.ProposedInsurerLegalEntityCode,
                locations.Select(location => new RiskLocationInput(location!.Name!, location!.CountryCode!)).ToArray(),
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
                CreateSubmissionResult.InvalidInsurerLegalEntity => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["proposedInsurerLegalEntityCode"] = ["Odabrani osiguravač nije u katalogu."]
                    }),
                CreateSubmissionResult.AmbiguousInsuredName => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["insuredName"] = ["Više klijenata ima ovo ime. Potreban je pregled zapisa."]
                    }, statusCode: StatusCodes.Status409Conflict),
                _ => throw new InvalidOperationException("Unknown submission creation result.")
            };
        });
    }
}
