using MediatR;

namespace ChatApp.Application.Users.Commands.LogoutUser;

public class LogoutUserCommandHandler : IRequestHandler<LogoutUserCommand, Unit>
{
    public LogoutUserCommandHandler()
    {
    }

    public Task<Unit> Handle(LogoutUserCommand request, CancellationToken cancellationToken)
    {
        return Task.FromResult(Unit.Value);
    }
}
