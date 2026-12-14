using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.Commands.CreatePrivateConversation;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Users;
using FluentAssertions;
using Moq;
using Xunit;

namespace ChatApp.Application.Tests.Conversations;

public class CreatePrivateConversationCommandHandlerTests
{
    private readonly Mock<IConversationRepository> _conversationRepositoryMock;
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<ICurrentUserService> _currentUserServiceMock;
    private readonly CreatePrivateConversationCommandHandler _handler;

    public CreatePrivateConversationCommandHandlerTests()
    {
        _conversationRepositoryMock = new Mock<IConversationRepository>();
        _userRepositoryMock = new Mock<IUserRepository>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();

        _handler = new CreatePrivateConversationCommandHandler(
            _conversationRepositoryMock.Object,
            _userRepositoryMock.Object,
            _currentUserServiceMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldThrowUnauthorizedException_WhenUserNotAuthenticated()
    {
        _currentUserServiceMock.Setup(s => s.UserId).Returns((Guid?)null);

        var command = new CreatePrivateConversationCommand(Guid.NewGuid());
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenTargetUserNotFound()
    {
        var currentUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _userRepositoryMock.Setup(r => r.GetByIdAsync(targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var command = new CreatePrivateConversationCommand(targetUserId);
        Func<Task> act = async () => await _handler.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .Where(e => e.Code == "USER_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_ShouldReturnExistingConversation_WhenConversationAlreadyExists()
    {
        var currentUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var targetUser = new User(targetUserId, "target", "target@example.com", "hash");
        _userRepositoryMock.Setup(r => r.GetByIdAsync(targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(targetUser);

        var existingConv = new Conversation(Guid.NewGuid(), isGroup: false);
        existingConv.AddParticipant(currentUserId);
        existingConv.AddParticipant(targetUserId);

        _conversationRepositoryMock.Setup(r => r.GetPrivateConversationBetweenUsersAsync(currentUserId, targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingConv);

        var command = new CreatePrivateConversationCommand(targetUserId);
        var result = await _handler.Handle(command, CancellationToken.None);

        result.Should().NotBeNull();
        result.IsCreated.Should().BeFalse();
        result.Conversation.Id.Should().Be(existingConv.Id);
        result.Conversation.Participants.Should().HaveCount(2);
    }

    [Fact]
    public async Task Handle_ShouldCreateAndReturnNewConversation_WhenConversationDoesNotExist()
    {
        var currentUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var currentUser = new User(currentUserId, "current", "current@example.com", "hash");
        var targetUser = new User(targetUserId, "target", "target@example.com", "hash");

        _userRepositoryMock.Setup(r => r.GetByIdAsync(targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(targetUser);
        _userRepositoryMock.Setup(r => r.GetByIdAsync(currentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(currentUser);

        _conversationRepositoryMock.Setup(r => r.GetPrivateConversationBetweenUsersAsync(currentUserId, targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Conversation?)null);

        _conversationRepositoryMock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken ct) =>
            {
                var conv = new Conversation(id, isGroup: false);
                conv.AddParticipant(currentUserId);
                conv.AddParticipant(targetUserId);
                return conv;
            });

        var command = new CreatePrivateConversationCommand(targetUserId);
        var result = await _handler.Handle(command, CancellationToken.None);

        result.Should().NotBeNull();
        result.IsCreated.Should().BeTrue();
        result.Conversation.Participants.Should().HaveCount(2);

        _conversationRepositoryMock.Verify(r => r.AddAsync(It.IsAny<Conversation>(), It.IsAny<CancellationToken>()), Times.Once);
        _conversationRepositoryMock.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldReturnWinningConversation_WhenPrivatePairInsertConflicts()
    {
        var currentUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();
        var winningConversation = new Conversation(Guid.NewGuid(), isGroup: false);
        winningConversation.AddParticipant(currentUserId);
        winningConversation.AddParticipant(targetUserId);

        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);
        _userRepositoryMock.Setup(r => r.GetByIdAsync(targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User(targetUserId, "target", "target@example.com", "hash"));
        _conversationRepositoryMock.SetupSequence(r => r.GetPrivateConversationBetweenUsersAsync(
                currentUserId, targetUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Conversation?)null)
            .ReturnsAsync(winningConversation);
        _conversationRepositoryMock.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PrivateConversationPairConflictException(new InvalidOperationException()));

        var result = await _handler.Handle(new CreatePrivateConversationCommand(targetUserId), CancellationToken.None);

        result.IsCreated.Should().BeFalse();
        result.Conversation.Id.Should().Be(winningConversation.Id);
    }
}
