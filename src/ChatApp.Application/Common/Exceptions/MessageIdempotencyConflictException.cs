namespace ChatApp.Application.Common.Exceptions;

public sealed class MessageIdempotencyConflictException : Exception
{
    public MessageIdempotencyConflictException(Exception innerException)
        : base("A message already exists for this sender and idempotency key.", innerException)
    {
    }
}
