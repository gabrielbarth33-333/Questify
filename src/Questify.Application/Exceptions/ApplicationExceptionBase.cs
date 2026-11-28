using System.Diagnostics.CodeAnalysis;

namespace Questify.Application.Exceptions;

[SuppressMessage(
    "Naming",
    "CA1710:Identifiers should have correct suffix",
    Justification = "Task brief requires the ApplicationExceptionBase name.")]
[SuppressMessage(
    "Design",
    "CA1032:Implement standard exception constructors",
    Justification = "Application exceptions in this project require explicit stable error codes.")]
public abstract class ApplicationExceptionBase : Exception
{
    protected ApplicationExceptionBase(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        Code = code;
    }

    public string Code { get; }
}
