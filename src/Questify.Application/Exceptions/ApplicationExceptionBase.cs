using System.Diagnostics.CodeAnalysis;

namespace Questify.Application.Exceptions;

[SuppressMessage(
    "Naming",
    "CA1710:Identifiers should have correct suffix",
    Justification = "Task brief requires the ApplicationExceptionBase name.")]
public abstract class ApplicationExceptionBase : Exception
{
    protected ApplicationExceptionBase()
        : this(string.Empty, string.Empty)
    {
    }

    protected ApplicationExceptionBase(string message)
        : this(string.Empty, message)
    {
    }

    protected ApplicationExceptionBase(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = string.Empty;
    }

    protected ApplicationExceptionBase(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
