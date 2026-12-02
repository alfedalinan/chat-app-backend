using MediatR;

namespace ChatApp.Application.Users.Commands.RegisterUser;

public record RegisterUserCommand(
    string Username,
    string Email,
    string Password,
    string? DisplayName = null
) : IRequest<RegisterUserResult>;
