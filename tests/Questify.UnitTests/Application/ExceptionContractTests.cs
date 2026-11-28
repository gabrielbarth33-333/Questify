using Questify.Application.Exceptions;
using Questify.Domain.Exceptions;
using System.Reflection;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class ExceptionContractTests
{
    public static TheoryData<Type> ExceptionTypesRequiringCode => new()
    {
        typeof(DomainException),
        typeof(ValidationException),
        typeof(UnauthorizedException),
        typeof(ForbiddenException),
        typeof(NotFoundException),
        typeof(ConflictException),
        typeof(ExternalServiceUnavailableException),
    };

    [Fact]
    public void DomainException_PreservesStableCode()
    {
        var exception = new DomainException("invalid_recurrence", "Regra inválida.");

        Assert.Equal("invalid_recurrence", exception.Code);
        Assert.Equal("Regra inválida.", exception.Message);
    }

    [Fact]
    public void ConflictException_PreservesStableCode()
    {
        var exception = new ConflictException("quest_conflict", "Questão já existe.");

        Assert.Equal("quest_conflict", exception.Code);
        Assert.Equal("Questão já existe.", exception.Message);
    }

    [Fact]
    public void ExternalServiceUnavailableException_PreservesStableCode()
    {
        var exception = new ExternalServiceUnavailableException("gateway_down", "Serviço externo indisponível.");

        Assert.Equal("gateway_down", exception.Code);
        Assert.Equal("Serviço externo indisponível.", exception.Message);
    }

    [Theory]
    [MemberData(nameof(ExceptionTypesRequiringCode))]
    public void ExceptionType_ExposesOnlyCodeAndMessageConstructor(Type exceptionType)
    {
        ArgumentNullException.ThrowIfNull(exceptionType);

        var constructors = exceptionType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

        var constructor = Assert.Single(constructors);
        var parameters = constructor.GetParameters();

        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(string), parameters[0].ParameterType);
        Assert.Equal("code", parameters[0].Name);
        Assert.Equal(typeof(string), parameters[1].ParameterType);
        Assert.Equal("message", parameters[1].Name);
    }

    [Theory]
    [MemberData(nameof(ExceptionTypesRequiringCode))]
    public void ExceptionType_RejectsMissingOrEmptyCode(Type exceptionType)
    {
        ArgumentNullException.ThrowIfNull(exceptionType);

        AssertCodeValidation(exceptionType, null!);
        AssertCodeValidation(exceptionType, string.Empty);
    }

    private static void AssertCodeValidation(Type exceptionType, string code)
    {
        ArgumentNullException.ThrowIfNull(exceptionType);

        var constructor = exceptionType.GetConstructor(new[] { typeof(string), typeof(string) })!;

        var invocationException = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(new object?[] { code, "message" }));
        var argumentException = Assert.IsAssignableFrom<ArgumentException>(invocationException.InnerException);

        Assert.Equal("code", argumentException.ParamName);
    }
}
