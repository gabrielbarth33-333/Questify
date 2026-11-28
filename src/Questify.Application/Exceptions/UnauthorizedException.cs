using System.Diagnostics.CodeAnalysis;

namespace Questify.Application.Exceptions;

[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Application exceptions require stable error codes and a single constructor contract.")]
public sealed class UnauthorizedException : ApplicationExceptionBase
{
    public UnauthorizedException(string code, string message)
        : base(code, message)
    {
    }
}
