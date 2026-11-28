namespace Questify.Domain.Exceptions;

public sealed class DomainException : Exception
{
    public DomainException()
        : this(string.Empty, string.Empty)
    {
    }

    public DomainException(string message)
        : this(string.Empty, message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = string.Empty;
    }

    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
