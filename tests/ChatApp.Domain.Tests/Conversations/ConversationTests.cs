using ChatApp.Domain.Conversations;

namespace ChatApp.Domain.Tests.Conversations;

public class ConversationTests
{
    [Fact]
    public void SetPrivatePairKey_ShouldProduceStableKeyRegardlessOfUserOrder()
    {
        var firstUserId = Guid.NewGuid();
        var secondUserId = Guid.NewGuid();
        var firstConversation = new Conversation(Guid.NewGuid());
        var secondConversation = new Conversation(Guid.NewGuid());

        firstConversation.SetPrivatePairKey(firstUserId, secondUserId);
        secondConversation.SetPrivatePairKey(secondUserId, firstUserId);

        Assert.NotNull(firstConversation.PrivatePairKey);
        Assert.Equal(firstConversation.PrivatePairKey, secondConversation.PrivatePairKey);
    }

    [Fact]
    public void SetPrivatePairKey_ShouldRejectGroupConversation()
    {
        var conversation = new Conversation(Guid.NewGuid(), isGroup: true);

        Assert.Throws<ArgumentException>(() =>
            conversation.SetPrivatePairKey(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void SetPrivatePairKey_ShouldRejectEmptyUserId()
    {
        var conversation = new Conversation(Guid.NewGuid());

        Assert.Throws<ArgumentException>(() =>
            conversation.SetPrivatePairKey(Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void SetPrivatePairKey_ShouldRejectIdenticalUserIds()
    {
        var conversation = new Conversation(Guid.NewGuid());
        var userId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            conversation.SetPrivatePairKey(userId, userId));
    }

    [Fact]
    public void AddParticipant_ShouldIgnoreDuplicateUserIds()
    {
        var conversation = new Conversation(Guid.NewGuid());
        var userId = Guid.NewGuid();

        conversation.AddParticipant(userId);
        conversation.AddParticipant(userId);

        var participant = Assert.Single(conversation.Participants);
        Assert.Equal(userId, participant.UserId);
    }
}
