using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Users.Queries.SearchUsers;
using ChatApp.Domain.Users;
using FluentAssertions;
using Moq;
using Xunit;

namespace ChatApp.Application.Tests.Users;

public class SearchUsersQueryHandlerTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<ICurrentUserService> _currentUserServiceMock;
    private readonly SearchUsersQueryHandler _handler;

    public SearchUsersQueryHandlerTests()
    {
        _userRepositoryMock = new Mock<IUserRepository>();
        _currentUserServiceMock = new Mock<ICurrentUserService>();
        _handler = new SearchUsersQueryHandler(_userRepositoryMock.Object, _currentUserServiceMock.Object);
    }

    [Fact]
    public async Task Handle_ShouldReturnMatchingUsers_WhenQueryIsValid()
    {
        var currentUserId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var users = new List<User>
        {
            new User(Guid.NewGuid(), "alice", "alice@example.com", "hash"),
            new User(Guid.NewGuid(), "alex", "alex@example.com", "hash")
        };

        _userRepositoryMock.Setup(r => r.SearchAsync("al", 20, 0, currentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);

        var query = new SearchUsersQuery("al", null, null);
        var result = await _handler.Handle(query, CancellationToken.None);

        result.Should().NotBeNull();
        result.Count.Should().Be(2);
        result[0].Username.Should().Be("alice");
        result[1].Username.Should().Be("alex");
    }

    [Fact]
    public async Task Handle_ShouldRespectLimitAndOffset_WhenProvided()
    {
        var currentUserId = Guid.NewGuid();
        _currentUserServiceMock.Setup(s => s.UserId).Returns(currentUserId);

        var users = new List<User>
        {
            new User(Guid.NewGuid(), "alice", "alice@example.com", "hash")
        };

        _userRepositoryMock.Setup(r => r.SearchAsync("user", 5, 10, currentUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);

        var query = new SearchUsersQuery("user", 5, 10);
        var result = await _handler.Handle(query, CancellationToken.None);

        result.Should().NotBeNull();
        result.Count.Should().Be(1);
        _userRepositoryMock.Verify(r => r.SearchAsync("user", 5, 10, currentUserId, It.IsAny<CancellationToken>()), Times.Once);
    }
}
