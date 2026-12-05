using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using MediatR;

namespace ChatApp.Application.Users.Queries.GetUserById;

public class GetUserByIdQueryHandler : IRequestHandler<GetUserByIdQuery, GetUserByIdResult>
{
    private readonly IUserRepository _userRepository;

    public GetUserByIdQueryHandler(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<GetUserByIdResult> Handle(GetUserByIdQuery request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.TargetUserId, cancellationToken);

        if (user == null)
        {
            throw new NotFoundException($"User with ID '{request.TargetUserId}' was not found.", "USER_NOT_FOUND");
        }

        return new GetUserByIdResult(
            user.Id,
            user.Username,
            user.Email,
            user.CreatedAt
        );
    }
}
