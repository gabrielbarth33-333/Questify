namespace Questify.Application.Exceptions;

public sealed class ExternalServiceUnavailableException : ApplicationExceptionBase
{
    public ExternalServiceUnavailableException()
    {
    }

    public ExternalServiceUnavailableException(string message)
        : base(message)
    {
    }

    public ExternalServiceUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ExternalServiceUnavailableException(string code, string message)
        : base(code, message)
    {
    }
}
