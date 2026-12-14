using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Application.Conversations.Queries.GetConversationMessages;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using FluentAssertions;
using FluentValidation;
using Moq;
using Xunit;

namespace ChatApp.Application.Tests.Conversations;

public class GetConversationMessagesQueryHandlerTests
{
    private readonly Mock<IConversationRepository> _conversationRepositoryMock;
    private readonly Mock<ICurrentUserService> _currentUserServiceMock;
    private readonly GetConversationMessagesQueryHandler _handler;

    public GetConversationMessagesQueryHandlerTests()
    {
        _conversationRepositoryMock = new Mock<IConversationRepository>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();

        _handler = new GetConversationMessagesQueryHandler(
            _conversationRepositoryMock.Object,
            _currentUserServiceMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldThrowUnauthorizedException_WhenUserNotAuthenticated()
    {
        _currentUserServiceMock.Setup(s => s.UserId).Returns((Guid?)null);

        var query = new GetConversationMessagesQuery(Guid.NewGuid(), 50, null);
        Func<Task> act = async () => await _handler.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Handle_ShouldRejectPageSizeOutsideSupportedBounds(int pageSize)
    {
        _currentUserServiceMock.Setup(s => s.UserId).Returns(Guid.NewGuid());

        var query = new GetConversationMessagesQuery(Guid.NewGuid(), pageSize, null);
        Func<Task> act = async () => await _handler.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("Page size must be between 1 and 100.");
        _conversationRepositoryMock.Verify(
            r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenConversationNotFound()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Conversation?)null);

        var query = new GetConversationMessagesQuery(conversationId, 50, null);
        Func<Task> act = async () => await _handler.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .Where(e => e.Code == "CONVERSATION_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenUserNotParticipant()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(Guid.NewGuid()); // Different user

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        var query = new GetConversationMessagesQuery(conversationId, 50, null);
        Func<Task> act = async () => await _handler.Handle(query, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .Where(e => e.Code == "CONVERSATION_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_ShouldReturnPagedMessages_WhenUserIsParticipant()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);

        var message = new Message(conversationId, currentUserId, "Hello", "test-key");
        _conversationRepositoryMock.Setup(r => r.GetConversationMessagesAsync(
            conversationId, 50, null, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Message> { message }, false));

        var query = new GetConversationMessagesQuery(conversationId, 50, null);
        var result = await _handler.Handle(query, CancellationToken.None);

        result.Should().NotBeNull();
        result.Messages.Should().HaveCount(1);
        result.Messages[0].Content.Should().Be("Hello");
        result.NextCursor.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldReturnRecoveryMessagesWithCursorAtLastMessage()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var cursorId = Guid.NewGuid();
        var cursor = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            $"{DateTimeOffset.UtcNow.AddMinutes(-1).UtcTicks}|{cursorId}"));
        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        var first = new Message(conversationId, currentUserId, "First", "first");
        var second = new Message(conversationId, currentUserId, "Second", "second");
        _conversationRepositoryMock.Setup(r => r.GetConversationMessagesAsync(
                conversationId, 50, It.IsAny<DateTimeOffset?>(), cursorId, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Message> { first, second }, false));

        var result = await _handler.Handle(
            new GetConversationMessagesQuery(conversationId, 50, cursor, true), CancellationToken.None);

        result.Messages.Select(message => message.Id).Should().ContainInOrder(first.Id, second.Id);
        result.Messages.Select(message => message.Id).Should().OnlyHaveUniqueItems();
        var decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(result.NextCursor!));
        decoded.Should().Be($"{second.CreatedAt.UtcTicks}|{second.Id}");
    }

    [Fact]
    public async Task Handle_ShouldPreserveCursorForEmptyRecoveryResult()
    {
        var currentUserId = Guid.NewGuid();
        var conversationId = Guid.NewGuid();
        var cursor = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(
            $"{DateTimeOffset.UtcNow.UtcTicks}|{Guid.NewGuid()}"));
        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        var conversation = new Conversation(conversationId);
        conversation.AddParticipant(currentUserId);
        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(conversationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(conversation);
        _conversationRepositoryMock.Setup(r => r.GetConversationMessagesAsync(
                conversationId, 50, It.IsAny<DateTimeOffset?>(), It.IsAny<Guid?>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Message>(), false));

        var result = await _handler.Handle(
            new GetConversationMessagesQuery(conversationId, 50, cursor, true), CancellationToken.None);

        result.Messages.Should().BeEmpty();
        result.NextCursor.Should().Be(cursor);
        _conversationRepositoryMock.Verify(
            r => r.GetLatestConversationMessageAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
