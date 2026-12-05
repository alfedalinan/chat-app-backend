using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Application.Conversations.Queries.GetConversationById;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Users;
using FluentAssertions;
using Moq;
using Xunit;

namespace ChatApp.Application.Tests.Conversations;

public class GetConversationByIdQueryHandlerTests
{
    private readonly Mock<IConversationRepository> _repository = new();
    private readonly Mock<ICurrentUserService> _currentUser = new();

    [Fact]
    public async Task Handle_ReturnsConversationForParticipant()
    {
        var userId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var conversation = new Conversation(Guid.NewGuid());
        conversation.AddParticipant(userId);
        conversation.AddParticipant(otherId);
        var users = new[] { new User(userId, "one", "one@example.com", "hash"), new User(otherId, "two", "two@example.com", "hash") };
        foreach (var participant in conversation.Participants)
            typeof(ConversationParticipant).GetProperty(nameof(ConversationParticipant.User))!.SetValue(participant, users.Single(u => u.Id == participant.UserId));
        _currentUser.Setup(x => x.UserId).Returns(userId);
        _repository.Setup(x => x.GetByIdAsync(conversation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(conversation);

        var result = await new GetConversationByIdQueryHandler(_repository.Object, _currentUser.Object)
            .Handle(new GetConversationByIdQuery(conversation.Id), CancellationToken.None);

        result.Id.Should().Be(conversation.Id);
        result.Participants.Should().ContainSingle(x => x.Email == "one@example.com");
        result.LatestMessage.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReturnsNotFoundForMissingOrInaccessibleConversation()
    {
        var userId = Guid.NewGuid();
        _currentUser.Setup(x => x.UserId).Returns(userId);
        _repository.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Conversation?)null);
        var handler = new GetConversationByIdQueryHandler(_repository.Object, _currentUser.Object);

        await handler.Invoking(x => x.Handle(new GetConversationByIdQuery(Guid.NewGuid()), CancellationToken.None))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Handle_ReturnsUnauthorizedWhenUnauthenticated()
    {
        _currentUser.Setup(x => x.UserId).Returns((Guid?)null);
        var handler = new GetConversationByIdQueryHandler(_repository.Object, _currentUser.Object);

        await handler.Invoking(x => x.Handle(new GetConversationByIdQuery(Guid.NewGuid()), CancellationToken.None))
            .Should().ThrowAsync<UnauthorizedException>();
    }
}
