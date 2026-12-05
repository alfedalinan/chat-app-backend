using MediatR;

namespace ChatApp.Application.Users.Queries.GetUserById;

public record GetUserByIdQuery(Guid TargetUserId) : IRequest<GetUserByIdResult>;
