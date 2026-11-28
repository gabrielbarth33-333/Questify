using Questify.API;
using Questify.Application;
using Questify.Domain;
using Questify.Infrastructure;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;
using Xunit.Sdk;

namespace Questify.UnitTests.Architecture;

public sealed class ProjectDependencyTests
{
    [Fact]
    public void AllProjectMarkerAssemblies_AreLoadable()
    {
        var integrationTestsAssembly = LoadIntegrationTestsAssembly();
        var assemblies = new[]
        {
            typeof(DomainMarker).Assembly,
            typeof(ApplicationMarker).Assembly,
            typeof(InfrastructureMarker).Assembly,
            typeof(ApiMarker).Assembly,
            integrationTestsAssembly,
            typeof(ProjectDependencyTests).Assembly
        };

        Assert.Equal(6, assemblies
            .Select(static assembly => assembly.GetName().Name)
            .Distinct(StringComparer.Ordinal)
            .Count());
    }

    [Fact]
    public void Domain_DoesNotReferenceForbiddenAssemblies()
    {
        var names = ReferencedAssemblyNames(typeof(DomainMarker).Assembly);

        Assert.DoesNotContain("Questify.Application", names);
        Assert.DoesNotContain("Questify.Infrastructure", names);
        Assert.DoesNotContain("Questify.API", names);

        Assert.DoesNotContain(names, name => name is "Microsoft.EntityFrameworkCore"
            or "Microsoft.AspNetCore"
            or "FluentValidation");
    }

    [Fact]
    public void Application_ReferencesDomainOnly()
    {
        var names = ReferencedAssemblyNames(typeof(ApplicationMarker).Assembly);

        Assert.Contains("Questify.Domain", names);
        Assert.DoesNotContain("Questify.Infrastructure", names);
        Assert.DoesNotContain("Questify.API", names);
    }

    [Fact]
    public void Infrastructure_ReferencesApplicationAndDomainOnly()
    {
        var names = ReferencedAssemblyNames(typeof(InfrastructureMarker).Assembly);

        Assert.Contains("Questify.Application", names);
        Assert.Contains("Questify.Domain", names);
        Assert.DoesNotContain("Questify.API", names);
    }

    [Fact]
    public void ProductionAssemblies_DoNotReferenceTestAssemblies()
    {
        var productionAssemblies = new[]
        {
            typeof(DomainMarker).Assembly,
            typeof(ApplicationMarker).Assembly,
            typeof(InfrastructureMarker).Assembly,
            typeof(ApiMarker).Assembly
        };

        Assert.All(productionAssemblies, assembly =>
        {
            var names = ReferencedAssemblyNames(assembly);

            Assert.DoesNotContain(names, name => name is "Questify.UnitTests" or "Questify.IntegrationTests");
        });
    }

    [Fact]
    public void Api_ReferencesApplicationAndInfrastructure()
    {
        var names = typeof(ApiMarker).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToArray();

        Assert.Contains("Questify.Application", names);
        Assert.Contains("Questify.Infrastructure", names);
    }

    private static Assembly LoadIntegrationTestsAssembly()
    {
        const string assemblyName = "Questify.IntegrationTests";

        var loadedAssembly = AppDomain.CurrentDomain
            .GetAssemblies()
            .FirstOrDefault(assembly => string.Equals(
                assembly.GetName().Name,
                assemblyName,
                StringComparison.Ordinal));

        if (loadedAssembly is not null)
        {
            return loadedAssembly;
        }

        var candidatePaths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, $"{assemblyName}.dll"),
            Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..",
                "Questify.IntegrationTests", "bin", "Debug", "net8.0",
                $"{assemblyName}.dll")),
            Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..",
                "Questify.IntegrationTests", "bin", "Release", "net8.0",
                $"{assemblyName}.dll"))
        };

        var assemblyPath = candidatePaths.FirstOrDefault(File.Exists);
        if (assemblyPath is null)
        {
            throw new XunitException(
                "Questify.IntegrationTests.dll was not found. " +
                "Run a full solution build/test first (for example: " +
                "'dotnet test 26E4_3.slnx -p:RestoreIgnoreFailedSources=true').");
        }

        return AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
    }

    private static IReadOnlyCollection<string?> ReferencedAssemblyNames(Assembly assembly)
    {
        return assembly
            .GetReferencedAssemblies()
            .Select(static name => name.Name)
            .ToArray();
    }
}
