namespace Questify.Application.Exceptions;

public sealed class UnauthorizedException : ApplicationExceptionBase
{
    public UnauthorizedException()
    {
    }

    public UnauthorizedException(string message)
        : base(message)
    {
    }

    public UnauthorizedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public UnauthorizedException(string code, string message)
        : base(code, message)
    {
    }
}
