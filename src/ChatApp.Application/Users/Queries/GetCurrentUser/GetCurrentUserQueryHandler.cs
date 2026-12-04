using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using MediatR;

namespace ChatApp.Application.Users.Queries.GetCurrentUser;

public class GetCurrentUserQueryHandler : IRequestHandler<GetCurrentUserQuery, GetCurrentUserResult>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetCurrentUserQueryHandler(
        IUserRepository userRepository,
        ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;
    }

    public async Task<GetCurrentUserResult> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
        {
            throw new UnauthorizedException("Unauthorized.", "UNAUTHORIZED");
        }

        var user = await _userRepository.GetByIdAsync(userId.Value, cancellationToken);
        if (user == null)
        {
            throw new UnauthorizedException("User no longer exists.", "USER_NOT_FOUND");
        }

        return new GetCurrentUserResult(
            user.Id,
            user.Username,
            user.Email,
            user.CreatedAt
        );
    }
}
