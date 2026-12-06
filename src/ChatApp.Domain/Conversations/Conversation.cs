using ChatApp.Domain.Messages;

namespace ChatApp.Domain.Conversations;

public class Conversation
{
    private readonly List<ConversationParticipant> _participants = new();
    private readonly List<Message> _messages = new();

    public Guid Id { get; private set; }
    public bool IsGroup { get; private set; }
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
