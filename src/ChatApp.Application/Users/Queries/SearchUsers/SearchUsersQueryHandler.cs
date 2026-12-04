using ChatApp.Application.Common.Interfaces;
using MediatR;

namespace ChatApp.Application.Users.Queries.SearchUsers;

public class SearchUsersQueryHandler : IRequestHandler<SearchUsersQuery, List<SearchUsersResult>>
{
    private readonly IUserRepository _userRepository;

    public SearchUsersQueryHandler(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<List<SearchUsersResult>> Handle(SearchUsersQuery request, CancellationToken cancellationToken)
    {
        int limit = request.Limit ?? 20;
        if (limit > 50) limit = 50;
        if (limit < 1) limit = 1;

        int offset = request.Offset ?? 0;
        if (offset < 0) offset = 0;

        var users = await _userRepository.SearchAsync(request.Query, limit, offset, cancellationToken);

        return users.Select(u => new SearchUsersResult(
            u.Id,
            u.Username,
            u.Email,
            u.CreatedAt
        )).ToList();
    }
}
