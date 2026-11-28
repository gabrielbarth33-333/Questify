using System.Diagnostics.CodeAnalysis;

namespace Questify.Domain.Exceptions;

[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Domain exceptions in this project require explicit stable error codes.")]
public sealed class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        Code = code;
    }

    public string Code { get; }
}
