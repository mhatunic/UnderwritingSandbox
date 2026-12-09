using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using UnderwritingSandbox.Infrastructure.Persistence;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public UnderwritingDbContext CreateContext() => new(
        new DbContextOptionsBuilder<UnderwritingDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();
}
