using MediatR;

namespace ChatApp.Application.Users.Queries.GetCurrentUser;

public record GetCurrentUserQuery : IRequest<GetCurrentUserResult>;
