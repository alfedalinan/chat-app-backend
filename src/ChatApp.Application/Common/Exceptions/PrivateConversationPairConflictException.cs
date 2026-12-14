namespace ChatApp.Application.Common.Exceptions;

public sealed class PrivateConversationPairConflictException : Exception
{
    public PrivateConversationPairConflictException(Exception innerException)
        : base("A private conversation already exists for this user pair.", innerException)
    {
    }
}
