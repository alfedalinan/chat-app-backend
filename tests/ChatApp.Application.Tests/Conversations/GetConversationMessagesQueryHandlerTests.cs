using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Application.Conversations.Queries.GetConversationMessages;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using FluentAssertions;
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
}
