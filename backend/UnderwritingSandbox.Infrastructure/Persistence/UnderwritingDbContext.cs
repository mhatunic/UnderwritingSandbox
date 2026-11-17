using Microsoft.EntityFrameworkCore;

namespace UnderwritingSandbox.Infrastructure.Persistence;

public sealed class UnderwritingDbContext : DbContext
{
    public UnderwritingDbContext(DbContextOptions<UnderwritingDbContext> options)
        : base(options)
    {
    }
}
