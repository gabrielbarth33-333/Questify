namespace Questify.Application.Exceptions;

public sealed class ConflictException : ApplicationExceptionBase
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ConflictException(string code, string message)
        : base(code, message)
    {
    }
}
