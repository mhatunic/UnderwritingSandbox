using UnderwritingSandbox.Api.Pagination;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Quotes;
using UnderwritingSandbox.Application.Submissions;
using UnderwritingSandbox.Domain.Controls;
using UnderwritingSandbox.Domain.Submissions;

namespace UnderwritingSandbox.Api.Submissions;

internal static class SubmissionEndpoints
{
    public static void MapSubmissionEndpoints(this IEndpointRouteBuilder app, string brokerCheckRegion)
    {
        app.MapGet("/submissions", (int? page, int? pageSize, ISubmissionRepository store,
            CancellationToken cancellationToken) =>
            ListPagination.GetAsync(page, pageSize,
                async () =>
                {
                    var submissions = await store.GetAllAsync(cancellationToken);
                    return submissions.Select(SubmissionResponse.From).ToArray();
                },
                request => store.GetPageAsync(request, cancellationToken)));

        app.MapGet("/submissions/{id:int}", async Task<IResult> (int id, ISubmissionRepository store) =>
        {
            var submission = await store.FindAsync(id);
            return submission is null
                ? Results.NotFound()
                : Results.Ok(SubmissionResponse.From(submission));
        });

        app.MapGet("/submissions/{id:int}/controls", async Task<IResult> (
            int id, string? stage, int? quoteId, int? quoteOptionId, ISubmissionRepository store, IQuoteRepository quotes,
            ControlsEngine engine, CancellationToken cancellationToken) =>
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

            if (quoteId is not null && (controlStage is not (ControlStage.Quote or ControlStage.Bind) || quoteId <= 0))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["quoteId"] = ["Važeći quote ID možeš navesti uz stage=Quote ili stage=Bind."]
                });

            if (quoteOptionId is not null && (quoteId is null || quoteOptionId <= 0))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["quoteOptionId"] = ["Važeći quote option ID mora biti naveden zajedno s quoteId."]
                });

            var submission = await store.FindAsync(id);
            if (submission is null)
                return Results.NotFound();

            var quote = quoteId is int selectedQuoteId
                ? await quotes.FindAsync(id, selectedQuoteId, cancellationToken)
                : null;
            if (quoteId is not null && quote is null)
                return Results.NotFound(new { message = "Quote nije pronađen za ovaj submission." });

            var options = quote?.Options;
            var option = quoteOptionId is int selectedOptionId
                ? options?.SingleOrDefault(candidate => candidate.Id == selectedOptionId)
                : options is { Count: 1 } ? options[0] : null;
            if (quoteOptionId is not null && option is null)
                return Results.NotFound(new { message = "Opcija nije pronađena za ovaj quote." });

            var report = await engine.EvaluateAsync(
                new ControlContext(submission, brokerCheckRegion, controlStage.Value, quote, option), cancellationToken);

            return Results.Ok(new
            {
                submissionId = id,
                quoteId = quote?.Id,
                quoteOptionId = option?.Id,
                stage = controlStage == ControlStage.Nbi ? "NBI" : controlStage.Value.ToString(),
                overallStatus = report.OverallStatus.ToString(),
                checks = report.Checks.Select(check => new
                {
                    code = check.Code,
                    riskLocationId = check.RiskLocationId,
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
                ValidateRiskLocation(location?.Name, location?.CountryCode, index, errors);
            }

            var parties = request.AdditionalParties ?? [];
            for (var index = 0; index < parties.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(parties[index]?.Name))
                    errors[$"additionalParties[{index}].name"] = ["Unesi naziv dodatne strane."];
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
                parties.Select(party => party!.Name!).ToArray(),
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

        app.MapPut("/submissions/{id:int}/risk-locations", async Task<IResult> (
            int id, UpdateRiskLocationsRequest request, ISubmissionRepository store,
            CancellationToken cancellationToken) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (request.Version is null or <= 0)
                errors["version"] = ["Pošalji verziju submissiona koju si učitao."];

            var locations = request.RiskLocations;
            if (locations is null)
                errors["riskLocations"] = ["Pošalji listu lokacija, čak i kada je prazna."];
            else
            {
                for (var index = 0; index < locations.Length; index++)
                    ValidateRiskLocation(locations[index]?.Name, locations[index]?.CountryCode, index, errors);
            }

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var edits = locations!.Select(location =>
                new RiskLocationEdit(location!.Id, location!.Name!, location!.CountryCode!)).ToArray();
            var result = await store.SaveRiskLocationsAsync(id, request.Version!.Value, edits, cancellationToken);

            return result switch
            {
                RiskLocationSaveResult.Saved => Results.NoContent(),
                RiskLocationSaveResult.NotFound => Results.NotFound(),
                RiskLocationSaveResult.Conflict => Results.Problem(
                    detail: "Submission je izmijenjen. Učitaj najnoviju verziju prije ponovnog snimanja.",
                    statusCode: StatusCodes.Status409Conflict),
                RiskLocationSaveResult.InvalidLocationIds => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["riskLocations"] = ["Svaka postojeća lokacija mora pripadati ovom submissionu i navesti se jednom."]
                    }),
                _ => throw new InvalidOperationException("Unknown risk location save result.")
            };
        });
    }

    private static void ValidateRiskLocation(string? name, string? countryCode, int index,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(name))
            errors[$"riskLocations[{index}].name"] = ["Unesi naziv lokacije."];
        if (!RiskLocation.HasValidCountryCode(countryCode))
            errors[$"riskLocations[{index}].countryCode"] = ["Unesi dvoslovni kod države, npr. BA."];
    }
}
