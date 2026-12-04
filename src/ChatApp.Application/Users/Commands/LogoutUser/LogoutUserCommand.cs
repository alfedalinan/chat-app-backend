using MediatR;

namespace ChatApp.Application.Users.Commands.LogoutUser;

public record LogoutUserCommand() : IRequest<Unit>;
