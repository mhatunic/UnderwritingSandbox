using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace UnderwritingSandbox.Infrastructure.Persistence;

public sealed class UnderwritingDbContextFactory
    : IDesignTimeDbContextFactory<UnderwritingDbContext>
{
    public UnderwritingDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Underwriting")
            ?? CreateLocalConnectionString();

        var options = new DbContextOptionsBuilder<UnderwritingDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new UnderwritingDbContext(options);
    }

    private static string CreateLocalConnectionString()
    {
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 5432,
            Database = "underwriting",
            Username = "underwriting"
        };

        var projectDirectory = FindProjectDirectory(Directory.GetCurrentDirectory())
            ?? FindProjectDirectory(AppContext.BaseDirectory);
        if (projectDirectory is not null && File.Exists(Path.Combine(projectDirectory, ".env")))
            connection.Password = ReadComposePassword(projectDirectory);

        return connection.ConnectionString;
    }

    private static string? FindProjectDirectory(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "compose.yaml")))
                return directory.FullName;
        }

        return null;
    }

    private static string ReadComposePassword(string projectDirectory)
    {
        var startInfo = new ProcessStartInfo("docker")
        {
            WorkingDirectory = projectDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList = { "compose", "--env-file", ".env", "config", "--format", "json", "postgres" }
        };

        try
        {
            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start Docker Compose to read the local database configuration.");

            // The resolved configuration contains credentials. Keep both streams out of tool output.
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            _ = errors.GetAwaiter().GetResult();

            if (process.ExitCode != 0)
                throw new InvalidOperationException("Docker Compose could not load the local database configuration. Check POSTGRES_PASSWORD in .env.");

            using var config = JsonDocument.Parse(output.GetAwaiter().GetResult());
            var password = config.RootElement.GetProperty("services").GetProperty("postgres")
                .GetProperty("environment").GetProperty("POSTGRES_PASSWORD").GetString();

            return !string.IsNullOrEmpty(password) ? password
                : throw new InvalidOperationException("POSTGRES_PASSWORD is missing from the local database configuration.");
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException("Docker Compose is required to read .env. Install it or set ConnectionStrings__Underwriting explicitly.");
        }
    }
}
