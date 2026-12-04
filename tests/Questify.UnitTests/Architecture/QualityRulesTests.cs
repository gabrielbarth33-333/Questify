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
    public void ProductionScan_DiscoversCurrentProductionAssembliesAndTypes()
    {
        var assemblyNames = ProductionAssemblies()
            .Select(static assembly => assembly.GetName().Name ?? string.Empty)
            .ToArray();
        var productionTypes = ProductionTypes();

        Assert.Equal(
            ["Questify.Domain", "Questify.Application", "Questify.Infrastructure", "Questify.API"],
            assemblyNames);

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
                | BindingFlags.DeclaredOnly))
            .Where(static constructor => !constructor.DeclaringType!.IsRecord());

        Assert.NotEmpty(constructors);

        Assert.All(constructors, constructor =>
            Assert.True(
                constructor.GetParameters().Length <= 5,
                constructor.DeclaringType?.FullName));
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
                && !method.IsAbstract
                && !IsApprovedFactoryMethod(method)
                && !IsApprovedActivityRepositoryQuery(method));

        Assert.All(methods, method =>
            Assert.True(method.GetParameters().Length <= 3, $"{method.DeclaringType?.FullName}.{method.Name}"));
    }

    [Fact]
    public void TypeIsRecordHelper_DetectsRecordBoundary()
    {
        var recordInstance = new RecordFixture("value");
        var classInstance = new ClassFixture();

        Assert.True(recordInstance.GetType().IsRecord());
        Assert.False(classInstance.GetType().IsRecord());
    }

    private static IReadOnlyCollection<Type> ProductionTypes() => ProductionAssemblies()
        .Distinct()
        .SelectMany(static assembly => assembly.GetTypes())
        .Where(static type => type is { IsClass: true }
            && ((type.Namespace is not null
                && type.Namespace.StartsWith("Questify.", StringComparison.Ordinal))
                || type == typeof(Program))
            && !type.IsNestedPrivate)
        .ToArray();

    private static IReadOnlyCollection<Assembly> ProductionAssemblies() =>
        [
            typeof(DomainMarker).Assembly,
            typeof(ApplicationMarker).Assembly,
            typeof(InfrastructureMarker).Assembly,
            typeof(ApiMarker).Assembly
        ];

    private static bool IsApprovedFactoryMethod(MethodInfo method)
    {
        var expectedMethod = typeof(Questify.Domain.Entities.User).GetMethod(
            nameof(Questify.Domain.Entities.User.Create),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types:
            [
                typeof(string),
                typeof(string),
                typeof(string),
                typeof(string),
                typeof(string),
                typeof(DateTimeOffset)
            ],
            modifiers: null);
        var expectedGroupCreate = typeof(Questify.Domain.Entities.Group).GetMethod(
            nameof(Questify.Domain.Entities.Group.Create),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types:
            [
                typeof(string),
                typeof(string),
                typeof(string),
                typeof(DateTimeOffset)
            ],
            modifiers: null);
        var expectedGroupUpdate = typeof(Questify.Domain.Entities.Group).GetMethod(
            nameof(Questify.Domain.Entities.Group.Update),
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types:
            [
                typeof(string),
                typeof(string),
                typeof(string),
                typeof(DateTimeOffset)
            ],
            modifiers: null);
        var expectedInvitationCreate = typeof(Questify.Domain.Entities.GroupInvitation).GetMethod(
            nameof(Questify.Domain.Entities.GroupInvitation.Create),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types:
            [
                typeof(Guid),
                typeof(Guid),
                typeof(Guid),
                typeof(DateTimeOffset)
            ],
            modifiers: null);
        var expectedGroupActivityDraft = typeof(Questify.Domain.ValueObjects.ActivityDraft).GetMethod(
            nameof(Questify.Domain.ValueObjects.ActivityDraft.ForGroup),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types:
            [
                typeof(Guid),
                typeof(Guid),
                typeof(Questify.Domain.ValueObjects.ActivityDetails),
                typeof(Questify.Domain.ValueObjects.ActivitySchedule)
            ],
            modifiers: null);

        return (expectedMethod is not null
            && method == expectedMethod
            && method.ReturnType == typeof(Questify.Domain.Entities.User))
            || method.DeclaringType == typeof(Questify.Domain.Entities.ActivityCompletion)
                && method.Name == nameof(Questify.Domain.Entities.ActivityCompletion.Create)
            || method.DeclaringType == typeof(Questify.Domain.Entities.XpTransaction)
                && method.Name == nameof(Questify.Domain.Entities.XpTransaction.CreateActivityCompletion)
            || method == expectedGroupCreate
            || method == expectedGroupUpdate
            || method == expectedInvitationCreate
            || method == expectedGroupActivityDraft;
    }

    private static bool IsApprovedActivityRepositoryQuery(MethodInfo method) =>
        method.DeclaringType == typeof(Questify.Infrastructure.Repositories.ActivityRepository)
        && method.Name == nameof(Questify.Application.Abstractions.IActivityRepository.ListOwnedAsync);

    private sealed record RecordFixture(string Value);

    private sealed class ClassFixture;
}

internal static class TypeExtensions
{
    public static bool IsRecord(this Type type)
    {
        return type.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.NonPublic) is not null
            || type.GetProperty("EqualityContract", BindingFlags.Instance | BindingFlags.NonPublic) is not null;
    }
}
