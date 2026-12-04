using ChatApp.Application.Common.Interfaces;
using MediatR;

namespace ChatApp.Application.Users.Queries.SearchUsers;

public class SearchUsersQueryHandler : IRequestHandler<SearchUsersQuery, List<SearchUsersResult>>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;

    public SearchUsersQueryHandler(
        IUserRepository userRepository,
        ICurrentUserService currentUserService)
    {
        _userRepository = userRepository;
        _currentUserService = currentUserService;
    }

    public async Task<List<SearchUsersResult>> Handle(SearchUsersQuery request, CancellationToken cancellationToken)
    {
        int limit = request.Limit ?? 20;
        if (limit > 50) limit = 50;
        if (limit < 1) limit = 1;

        int offset = request.Offset ?? 0;
        if (offset < 0) offset = 0;

        var currentUserId = _currentUserService.UserId;

        var users = await _userRepository.SearchAsync(request.Query, limit, offset, currentUserId, cancellationToken);

        return users.Select(u => new SearchUsersResult(
            u.Id,
            u.Username,
            u.Email,
            u.CreatedAt
        )).ToList();
    }
}
