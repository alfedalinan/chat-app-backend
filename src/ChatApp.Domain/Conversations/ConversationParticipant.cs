using ChatApp.Domain.Users;

namespace ChatApp.Domain.Conversations;

public class ConversationParticipant
{
    public Guid ConversationId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }

    public Conversation Conversation { get; private set; } = default!;
    public User User { get; private set; } = default!;

    private ConversationParticipant() { }

    public ConversationParticipant(Guid conversationId, Guid userId)
    {
        ConversationId = conversationId;
        UserId = userId;
        JoinedAt = DateTimeOffset.UtcNow;
    }
}
