using MediatR;

namespace ChatApp.Application.Users.Commands.LoginUser;

public record LoginUserCommand(
    string UsernameOrEmail,
    string Password
) : IRequest<LoginUserResult>;
