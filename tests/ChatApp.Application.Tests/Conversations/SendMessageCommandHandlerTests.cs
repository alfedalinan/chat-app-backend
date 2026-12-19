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
        result.Message.Content.Should().Be("Hello, World!");
        result.Message.SenderId.Should().Be(currentUserId);
        result.Message.ConversationId.Should().Be(conversationId);
        result.WasCreated.Should().BeTrue();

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

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        _conversationRepositoryMock.Setup(r => r.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId, idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingMessage);

        var command = new SendMessageCommand(conversationId, "Hello", idempotencyKey);
        var result = await _handler.Handle(command, CancellationToken.None);

        result.Should().NotBeNull();
        result.Message.Id.Should().Be(existingMessage.Id);
        result.Message.Content.Should().Be("Hello");
        result.WasCreated.Should().BeFalse();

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

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        _conversationRepositoryMock.Setup(r => r.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId, idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingMessage);

        var command = new SendMessageCommand(conversationId, "Hello", idempotencyKey);
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<ConflictException>()
            .Where(e => e.Code == "IDEMPOTENCY_CONFLICT");
    }

    [Fact]
    public async Task Handle_ShouldCheckMembershipBeforeReturningAnExistingMessage()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var idempotencyKey = "key-123";

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(Guid.NewGuid());
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        _conversationRepositoryMock.Setup(r => r.GetMessageBySenderAndIdempotencyKeyAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Message(conversationId, currentUserId, "Hello", idempotencyKey));

        var command = new SendMessageCommand(conversationId, "Hello", idempotencyKey);
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>();
        _conversationRepositoryMock.Verify(r => r.GetMessageBySenderAndIdempotencyKeyAsync(
            It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldResolveMatchingPersistenceRaceAsExistingMessage()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var idempotencyKey = "key-race";
        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);
        var winningMessage = new Message(conversationId, currentUserId, "Hello", idempotencyKey);

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        _conversationRepositoryMock.SetupSequence(r => r.GetMessageBySenderAndIdempotencyKeyAsync(
                currentUserId, idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Message?)null)
            .ReturnsAsync(winningMessage);
        _conversationRepositoryMock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new MessageIdempotencyConflictException(new InvalidOperationException("unique violation")));

        var result = await _handler.Handle(
            new SendMessageCommand(conversationId, "Hello", idempotencyKey), CancellationToken.None);

        result.Message.Id.Should().Be(winningMessage.Id);
        result.WasCreated.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldPropagateUnrelatedPersistenceFailures()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        _conversationRepositoryMock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));

        Func<Task> act = async () => await _handler.Handle(
            new SendMessageCommand(conversationId, "Hello", "key-error"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("database unavailable");
    }
}
