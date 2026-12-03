namespace ChatApp.Application.Common.Exceptions;

public class UnauthorizedException : Exception
{
    public string Code { get; }

    public UnauthorizedException(string message, string code = "UNAUTHORIZED") : base(message)
    {
        Code = code;
    }
}
