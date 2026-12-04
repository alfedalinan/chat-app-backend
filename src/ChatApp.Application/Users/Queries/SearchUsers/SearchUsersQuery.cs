using MediatR;

namespace ChatApp.Application.Users.Queries.SearchUsers;

public record SearchUsersQuery(string Query, int? Limit, int? Offset) : IRequest<List<SearchUsersResult>>;
