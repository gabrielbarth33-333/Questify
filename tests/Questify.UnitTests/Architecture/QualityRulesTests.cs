using Questify.API;
using Questify.Application;
using Questify.Domain;
using Questify.Infrastructure;
using System.Reflection;
using Xunit;

namespace Questify.UnitTests.Architecture;

public sealed class QualityRulesTests
{
    [Fact]
    public void ProductionTypes_IncludeMarkersAndProgram()
    {
        var productionTypes = ProductionTypes();

        Assert.Contains(typeof(DomainMarker), productionTypes);
        Assert.Contains(typeof(ApplicationMarker), productionTypes);
        Assert.Contains(typeof(InfrastructureMarker), productionTypes);
        Assert.Contains(typeof(ApiMarker), productionTypes);
        Assert.Contains(typeof(Program), productionTypes);
    }

    [Fact]
    public void ProductionConstructors_HaveAtMostFiveDependencies()
    {
        var constructors = ProductionTypes()
            .SelectMany(static type => type.GetConstructors(BindingFlags.Instance
                | BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.DeclaredOnly));

        Assert.NotEmpty(constructors);

        Assert.All(constructors, constructor =>
            Assert.True(constructor.GetParameters().Length <= 5, constructor.DeclaringType?.FullName));
    }

    [Fact]
    public void ProductionPublicNonRecordMethods_HaveAtMostThreeParameters()
    {
        var methods = ProductionTypes()
            .Where(static type => !type.IsRecord())
            .SelectMany(static type => type.GetMethods(BindingFlags.Instance
                | BindingFlags.Static
                | BindingFlags.Public
                | BindingFlags.DeclaredOnly))
            .Where(static method => method.IsPublic
                && !method.IsSpecialName
                && !method.IsConstructor
                && !method.IsAbstract);

        Assert.NotEmpty(methods);

        Assert.All(methods, method =>
            Assert.True(method.GetParameters().Length <= 3, $"{method.DeclaringType?.FullName}.{method.Name}"));
    }

    private static IReadOnlyCollection<Type> ProductionTypes() =>
        new[]
        {
            typeof(DomainMarker).Assembly,
            typeof(ApplicationMarker).Assembly,
            typeof(InfrastructureMarker).Assembly,
            typeof(ApiMarker).Assembly
        }
        .Distinct()
        .SelectMany(static assembly => assembly.GetTypes())
        .Where(static type => type is { IsClass: true }
            && ((type.Namespace is not null
                && type.Namespace.StartsWith("Questify.", StringComparison.Ordinal))
                || type == typeof(Program))
            && !type.IsNestedPrivate)
        .ToArray();
}

internal static class TypeExtensions
{
    public static bool IsRecord(this Type type)
    {
        return type.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            || type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null;
    }
}
