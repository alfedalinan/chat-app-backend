using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.Commands.SendMessage;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using FluentAssertions;
using Moq;
using Xunit;

namespace ChatApp.Application.Tests.Conversations;

public class SendMessageCommandHandlerTests
{
    private readonly Mock<IConversationRepository> _conversationRepositoryMock;
    private readonly Mock<ICurrentUserService> _currentUserServiceMock;
    private readonly SendMessageCommandHandler _handler;

    public SendMessageCommandHandlerTests()
    {
        _conversationRepositoryMock = new Mock<IConversationRepository>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();

        _handler = new SendMessageCommandHandler(
            _conversationRepositoryMock.Object,
            _currentUserServiceMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldThrowUnauthorizedException_WhenUserNotAuthenticated()
    {
        _currentUserServiceMock.Setup(s => s.UserId).Returns((Guid?)null);

        var command = new SendMessageCommand(Guid.NewGuid(), "Hello", "key");
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenConversationNotFound()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Conversation?)null);

        var command = new SendMessageCommand(conversationId, "Hello", "key");
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .Where(e => e.Code == "CONVERSATION_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenUserIsNotParticipant()
    {
        var currentUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(otherUserId); // currentUserId is not participant

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        var command = new SendMessageCommand(conversationId, "Hello", "key");
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .Where(e => e.Code == "CONVERSATION_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_ShouldPersistMessageAndUpdateConversationActivity_WhenUserIsParticipant()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        var command = new SendMessageCommand(conversationId, "Hello, World!", "key");
        var result = await _handler.Handle(command, CancellationToken.None);

        result.Should().NotBeNull();
        result.Content.Should().Be("Hello, World!");
        result.SenderId.Should().Be(currentUserId);
        result.ConversationId.Should().Be(conversationId);

        _conversationRepositoryMock.Verify(r => r.AddMessageAsync(It.IsAny<Message>(), It.IsAny<CancellationToken>()), Times.Once);
        _conversationRepositoryMock.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldReturnExistingMessage_WhenIdempotencyKeyMatchesSamePayloadAndConversation()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var idempotencyKey = "key-123";

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var existingMessage = new Message(conversationId, currentUserId, "Hello", idempotencyKey);

        _conversationRepositoryMock.Setup(r => r.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId, idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingMessage);

        var command = new SendMessageCommand(conversationId, "Hello", idempotencyKey);
        var result = await _handler.Handle(command, CancellationToken.None);

        result.Should().NotBeNull();
        result.Id.Should().Be(existingMessage.Id);
        result.Content.Should().Be("Hello");

        _conversationRepositoryMock.Verify(r => r.AddMessageAsync(It.IsAny<Message>(), It.IsAny<CancellationToken>()), Times.Never);
        _conversationRepositoryMock.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldThrowConflictException_WhenIdempotencyKeyMatchesDifferentPayloadOrConversation()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var otherConversationId = Guid.NewGuid();
        var idempotencyKey = "key-123";

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var existingMessage = new Message(otherConversationId, currentUserId, "Different Content", idempotencyKey);

        _conversationRepositoryMock.Setup(r => r.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId, idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingMessage);

        var command = new SendMessageCommand(conversationId, "Hello", idempotencyKey);
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>()
            .Where(e => e.Code == "IDEMPOTENCY_CONFLICT");
    }
}
