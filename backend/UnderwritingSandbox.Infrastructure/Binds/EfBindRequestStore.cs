using Microsoft.EntityFrameworkCore;
using UnderwritingSandbox.Application.Binds;
using UnderwritingSandbox.Domain.Binds;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.Infrastructure.Binds;

public sealed class EfBindRequestStore(UnderwritingDbContext context) : IBindRequestStore
{
    public async Task AddAsync(BindRequest request, CancellationToken cancellationToken)
    {
        context.BindRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<BindRequest?> FindAsync(int requestId, CancellationToken cancellationToken) =>
        context.BindRequests.AsNoTracking()
            .SingleOrDefaultAsync(request => request.Id == requestId, cancellationToken);
}
