namespace ChatApp.Application.Users.Queries.SearchUsers;

public record SearchUsersResult(
    Guid Id,
    string Username,
    string Email,
    DateTimeOffset CreatedAt
);
