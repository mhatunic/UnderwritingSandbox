using UnderwritingSandbox.Application.Brokers;
using UnderwritingSandbox.Application.Controls;
using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.Api.Brokers;

internal static class BrokerEndpoints
{
    public static void MapBrokerEndpoints(this IEndpointRouteBuilder app, string brokerCheckRegion)
    {
        app.MapGet("/brokers", async (IBrokerRepository brokers) =>
            Results.Ok((await brokers.GetAllAsync()).Select(b => new { b.Id, b.Name })));

        app.MapGet("/brokers/{brokerId:int}/check", async Task<IResult> (
            int brokerId, string? stage, CheckBrokerHandler handler) =>
        {
            if (!Enum.TryParse<ControlStage>(stage ?? "Quote", ignoreCase: true, out var parsedStage)
                || parsedStage is not (ControlStage.Quote or ControlStage.Bind))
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
    }
}
