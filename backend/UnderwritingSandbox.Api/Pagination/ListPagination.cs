using UnderwritingSandbox.Application.Pagination;

namespace UnderwritingSandbox.Api.Pagination;

internal static class ListPagination
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    public static async Task<IResult> GetAsync<TLegacy, TItem>(int? page, int? pageSize,
        Func<Task<TLegacy>> readAll, Func<PageRequest, Task<PageResult<TItem>>> readPage)
    {
        // Preserve the array response for clients that have not switched to pagination.
        if (page is null && pageSize is null)
            return Results.Ok(await readAll());

        var request = new PageRequest(page ?? 1, pageSize ?? DefaultPageSize);
        var errors = new Dictionary<string, string[]>();
        if (request.Page < 1)
            errors["page"] = ["Stranica mora biti najmanje 1."];
        if (request.PageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"Veličina stranice mora biti između 1 i {MaxPageSize}."];

        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        return Results.Ok(await readPage(request));
    }
}
