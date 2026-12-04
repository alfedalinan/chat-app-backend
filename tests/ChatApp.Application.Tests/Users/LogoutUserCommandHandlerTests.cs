using ChatApp.Application.Users.Commands.LogoutUser;
using FluentAssertions;
using Xunit;

namespace ChatApp.Application.Tests.Users;

public class LogoutUserCommandHandlerTests
{
    [Fact]
    public async Task Handle_ShouldReturnUnitValue_WhenCalled()
    {
        var handler = new LogoutUserCommandHandler();
        var command = new LogoutUserCommand();

        var result = await handler.Handle(command, CancellationToken.None);

        result.Should().Be(MediatR.Unit.Value);
    }
}
