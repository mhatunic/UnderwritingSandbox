using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace UnderwritingSandbox.Infrastructure.Persistence;

public sealed class UnderwritingDbContextFactory
    : IDesignTimeDbContextFactory<UnderwritingDbContext>
{
    public UnderwritingDbContext CreateDbContext(string[] args)
    {
        // Migration generation needs a provider, but does not connect to the database.
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Underwriting")
            ?? "Host=localhost;Port=5432;Database=underwriting;Username=underwriting";

        var options = new DbContextOptionsBuilder<UnderwritingDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new UnderwritingDbContext(options);
    }
}
