using System.Xml.Linq;

namespace UnderwritingSandbox.ArchitectureTests;

public class DomainDependencyTests
{
    [Fact]
    public void DomainProject_HasNoProjectReferences()
    {
        // Arrange
        var project = LoadDomainProject();

        // Act
        var references = project.Descendants("ProjectReference");

        // Assert
        Assert.Empty(references);
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Npgsql.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    public void DomainProject_DoesNotReferenceInfrastructurePackages(string prefix)
    {
        // Arrange
        var project = LoadDomainProject();

        // Act
        var forbiddenReferences = project.Descendants("PackageReference")
            .Where(reference =>
                ((string?)reference.Attribute("Include") ?? "")
                    .StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        // Assert
        Assert.Empty(forbiddenReferences);
    }

    [Fact]
    public void DomainProject_DoesNotUseAspNetCoreFrameworkOrWebSdk()
    {
        // Arrange
        var project = LoadDomainProject();

        // Act
        var frameworks = project.Descendants("FrameworkReference")
            .Select(reference => (string?)reference.Attribute("Include"));
        var sdk = (string?)project.Root?.Attribute("Sdk");

        // Assert
        Assert.DoesNotContain("Microsoft.AspNetCore.App", frameworks);
        Assert.Equal("Microsoft.NET.Sdk", sdk);
    }

    private static XDocument LoadDomainProject()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName,
                "UnderwritingSandbox.Domain", "UnderwritingSandbox.Domain.csproj");

            if (File.Exists(path))
                return XDocument.Load(path);

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Domain project was not found above the test output directory.");
    }
}
