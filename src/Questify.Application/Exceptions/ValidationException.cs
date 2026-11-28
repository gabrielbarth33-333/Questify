namespace Questify.Application.Exceptions;

public sealed class ValidationException : ApplicationExceptionBase
{
    public ValidationException()
    {
    }

    public ValidationException(string message)
        : base(message)
    {
    }

    public ValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ValidationException(string code, string message)
        : base(code, message)
    {
    }
}
