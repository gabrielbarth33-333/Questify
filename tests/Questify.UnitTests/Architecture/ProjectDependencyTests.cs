using Questify.API;
using Questify.Application;
using Questify.Domain;
using Questify.Infrastructure;
using Questify.IntegrationTests;
using Xunit;

namespace Questify.UnitTests.Architecture;

public sealed class ProjectDependencyTests
{
    [Fact]
    public void AllProjectMarkerAssemblies_AreLoadable()
    {
        var assemblies = new[]
        {
            typeof(DomainMarker).Assembly,
            typeof(ApplicationMarker).Assembly,
            typeof(InfrastructureMarker).Assembly,
            typeof(ApiMarker).Assembly,
            typeof(IntegrationTestsMarker).Assembly,
            typeof(ProjectDependencyTests).Assembly
        };

        Assert.Equal(6, assemblies.Length);
    }

    [Fact]
    public void Domain_DoesNotReferenceForbiddenAssemblies()
    {
        var names = typeof(DomainMarker).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToArray();

        Assert.DoesNotContain(names, name => name is "Microsoft.EntityFrameworkCore"
            or "Microsoft.AspNetCore"
            or "FluentValidation");
    }

    [Fact]
    public void Application_ReferencesDomainOnly()
    {
        var names = typeof(ApplicationMarker).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToArray();

        Assert.Contains("Questify.Domain", names);
        Assert.DoesNotContain("Questify.Infrastructure", names);
        Assert.DoesNotContain("Questify.API", names);
    }

    [Fact]
    public void Infrastructure_ReferencesApplicationAndDomainOnly()
    {
        var names = typeof(InfrastructureMarker).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToArray();

        Assert.Contains("Questify.Application", names);
        Assert.Contains("Questify.Domain", names);
        Assert.DoesNotContain("Questify.API", names);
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
}
