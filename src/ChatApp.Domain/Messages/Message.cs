using ChatApp.Domain.Conversations;
using ChatApp.Domain.Users;

namespace ChatApp.Domain.Messages;

public class Message
{
    public Guid Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid SenderId { get; private set; }
    public string Content { get; private set; } = default!;
    public string IdempotencyKey { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }

    public Conversation Conversation { get; private set; } = default!;
    public User Sender { get; private set; } = default!;

    private Message() { }

    public Message(Guid conversationId, Guid senderId, string content, string idempotencyKey, Guid id = default)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        ConversationId = conversationId;
        SenderId = senderId;
        Content = content;
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        IdempotencyKey = idempotencyKey;
        CreatedAt = DateTimeOffset.UtcNow;
    }
}
