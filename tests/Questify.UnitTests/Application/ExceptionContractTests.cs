using Questify.Application.Exceptions;
using Questify.Domain.Exceptions;
using Xunit;

namespace Questify.UnitTests.Application;

public sealed class ExceptionContractTests
{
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
}
