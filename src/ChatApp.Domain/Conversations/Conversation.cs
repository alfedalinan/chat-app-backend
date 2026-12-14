using ChatApp.Domain.Messages;

namespace ChatApp.Domain.Conversations;

public class Conversation
{
    private readonly List<ConversationParticipant> _participants = new();
    private readonly List<Message> _messages = new();

    public Guid Id { get; private set; }
    public bool IsGroup { get; private set; }
    public string? PrivatePairKey { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<ConversationParticipant> Participants => _participants.AsReadOnly();
    public IReadOnlyCollection<Message> Messages => _messages.AsReadOnly();

    private Conversation() { }

    public Conversation(Guid id, bool isGroup = false)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        IsGroup = isGroup;
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void SetPrivatePairKey(Guid userId1, Guid userId2)
    {
        if (IsGroup || userId1 == Guid.Empty || userId2 == Guid.Empty || userId1 == userId2)
        {
            throw new ArgumentException("A private conversation requires two distinct users.");
        }

        PrivatePairKey = string.CompareOrdinal(userId1.ToString("N"), userId2.ToString("N")) < 0
            ? $"{userId1:N}:{userId2:N}"
            : $"{userId2:N}:{userId1:N}";
    }

    public void AddParticipant(Guid userId)
    {
        if (_participants.Any(p => p.UserId == userId))
        {
            return;
        }

        _participants.Add(new ConversationParticipant(Id, userId));
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Touch()
    {
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
