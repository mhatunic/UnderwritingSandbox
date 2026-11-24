using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Application.Licensing;

namespace UnderwritingSandbox.Api.Licensing;

internal static class LicensingEndpoints
{
    public static void MapLicensingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/licensing/legal-entities", (IInsurerLegalEntityCatalog catalog) =>
            Results.Ok(catalog.GetAll()));

        app.MapGet("/api/licensing/check", IResult (
            string? underwriterLocation, string? legalEntity, CheckLicensingHandler handler) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (string.IsNullOrWhiteSpace(underwriterLocation))
                errors["underwriterLocation"] = ["Lokacija underwritera je obavezna."];
            if (string.IsNullOrWhiteSpace(legalEntity))
                errors["legalEntity"] = ["Legal entity je obavezna."];
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var result = handler.Handle(underwriterLocation!, legalEntity!);

            return Results.Ok(new { status = result.Status.ToString(), message = result.Message });
        });
    }
}
