using ChatApp.Domain.Messages;

namespace ChatApp.Domain.Tests.Messages;

public class MessageTests
{
    [Fact]
    public void Constructor_ShouldRetainMessageValues()
    {
        var conversationId = Guid.NewGuid();
        var senderId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        var message = new Message(conversationId, senderId, "Hello", "request-123", messageId);

        Assert.Equal(messageId, message.Id);
        Assert.Equal(conversationId, message.ConversationId);
        Assert.Equal(senderId, message.SenderId);
        Assert.Equal("Hello", message.Content);
        Assert.Equal("request-123", message.IdempotencyKey);
    }

    [Fact]
    public void Constructor_ShouldGenerateIdWhenIdIsOmitted()
    {
        var message = new Message(Guid.NewGuid(), Guid.NewGuid(), "Hello", "request-123");

        Assert.NotEqual(Guid.Empty, message.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_ShouldRejectBlankIdempotencyKey(string? idempotencyKey)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new Message(Guid.NewGuid(), Guid.NewGuid(), "Hello", idempotencyKey!));
    }
}
