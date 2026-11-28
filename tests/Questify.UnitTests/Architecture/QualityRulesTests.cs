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
    public void ProductionConstructors_HaveAtMostFiveDependencies()
    {
        var constructors = ProductionTypes()
            .SelectMany(static type => type.GetConstructors());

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
                && !method.IsConstructor);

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
        .SelectMany(static assembly => assembly.GetTypes())
        .Where(static type => type is { IsClass: true, IsAbstract: false }
            && type.IsPublic)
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
