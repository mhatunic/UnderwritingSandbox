using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using UnderwritingSandbox.Api.Pagination;
using UnderwritingSandbox.Application.Policies;
using UnderwritingSandbox.Domain.Binds;

namespace UnderwritingSandbox.Api.Policies;

internal static class PolicyFileEndpoints
{
    private const int MaxDocumentBytes = 5 * 1024 * 1024;
    private const int MaxRequestBytes = MaxDocumentBytes + 64 * 1024;
    private const int MaxRationaleLength = 4_000;

    public static void MapPolicyFileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/policies/post-bind-tasks/overdue", (int? page, int? pageSize, IPolicyFileStore store,
            CancellationToken cancellationToken) =>
            ListPagination.GetAsync(page, pageSize,
                () => store.GetOverdueTasksAsync(cancellationToken),
                request => store.GetOverdueTasksPageAsync(request, cancellationToken)));

        var policies = app.MapGroup("/api/policies/{policyId:int:min(1)}");
        policies.MapGet("/file", GetFileAsync);
        policies.MapPut("/post-bind-tasks/{taskId:int:min(1)}/rationale", CompleteRationaleAsync);
        policies.MapPut("/post-bind-tasks/{taskId:int:min(1)}/document", CompleteDocumentationAsync);
        policies.MapPost("/file/close", CloseFileAsync);
    }

    private static async Task<IResult> GetFileAsync(int policyId, IPolicyFileStore store,
        CancellationToken cancellationToken) =>
        await store.GetAsync(policyId, cancellationToken) is { } file ? Results.Ok(file) : Results.NotFound();

    private static async Task<IResult> CompleteRationaleAsync(int policyId, int taskId, RationaleInput input,
        IPolicyFileStore store, CancellationToken cancellationToken)
    {
        var rationale = input.Rationale?.Trim();
        if (string.IsNullOrEmpty(rationale) || rationale.Length > MaxRationaleLength)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["rationale"] = [$"Unesi obrazloženje od 1 do {MaxRationaleLength} znakova."]
            });

        return CompletionResponse(await store.CompleteRationaleAsync(policyId, taskId, rationale, cancellationToken));
    }

    private static async Task<IResult> CompleteDocumentationAsync(int policyId, int taskId, HttpRequest request,
        IPolicyFileStore store, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || !string.Equals(contentType.MediaType.Value, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
            return Results.Problem("Pošalji PDF kao multipart/form-data.",
                statusCode: StatusCodes.Status415UnsupportedMediaType);

        if (request.ContentLength > MaxRequestBytes)
            return DocumentTooLarge();
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = MaxRequestBytes;

        request.HttpContext.Features.Set<IFormFeature>(new FormFeature(request,
            new FormOptions { MultipartBodyLengthLimit = MaxRequestBytes, ValueCountLimit = 1 }));

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return DocumentTooLarge();
        }
        catch (InvalidDataException)
        {
            return InvalidDocument("Upload zahtjev nije ispravan.");
        }

        var file = form.Files.GetFile("file");
        if (form.Files.Count != 1 || file is null || file.Length == 0)
            return InvalidDocument("Odaberi jedan PDF dokument.");
        if (file.Length > MaxDocumentBytes)
            return DocumentTooLarge();

        var fileName = Path.GetFileName(file.FileName.Replace('\\', '/')).Trim();
        if (fileName.Length is 0 or > 255 || fileName.Any(char.IsControl)
            || !string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            return InvalidDocument("Dokument mora imati ispravan naziv i nastavak .pdf.");

        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, cancellationToken);
        if (!content.GetBuffer().AsSpan(0, (int)content.Length).StartsWith("%PDF-"u8))
            return InvalidDocument("Dokument nema PDF zaglavlje.");

        var outcome = await store.CompleteDocumentationAsync(policyId, taskId, fileName, content.ToArray(),
            cancellationToken);
        return CompletionResponse(outcome);
    }

    private static async Task<IResult> CloseFileAsync(int policyId, IPolicyFileStore store,
        CancellationToken cancellationToken) =>
        await store.CloseAsync(policyId, cancellationToken) switch
        {
            null => Results.NotFound(),
            PolicyFileClosureResult.Closed closed => Results.Ok(new { fileClosedAt = closed.ClosedAt }),
            PolicyFileClosureResult.Blocked blocked => Results.Conflict(new
            {
                message = "Završi otvorene post-bind zadatke prije zatvaranja dosjea.",
                openTasks = blocked.OpenTasks.Select(task => new { task.Id, type = task.Type.ToString(), task.DueAt })
            }),
            PolicyFileClosureResult.NoRecordedTasks => Results.Conflict(new
            {
                message = "Dosje nema evidentiranih post-bind zadataka.",
                openTasks = Array.Empty<object>()
            }),
            _ => throw new InvalidOperationException("Unknown file closure result.")
        };

    private static IResult CompletionResponse(TaskCompletionOutcome result) => result switch
    {
        TaskCompletionOutcome.Completed => Results.NoContent(),
        TaskCompletionOutcome.NotFound => Results.NotFound(),
        TaskCompletionOutcome.WrongTaskType => Results.Conflict(new { message = "Akcija ne odgovara tipu zadatka." }),
        _ => throw new InvalidOperationException("Unknown task completion outcome.")
    };

    private static IResult InvalidDocument(string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["file"] = [message] });

    private static IResult DocumentTooLarge() =>
        Results.Problem("PDF dokument može imati najviše 5 MiB.", statusCode: StatusCodes.Status413PayloadTooLarge);

    private sealed record RationaleInput(string? Rationale);
}
