namespace ChatApp.Application.Users.Queries.GetCurrentUser;

public record GetCurrentUserResult(
    Guid Id,
    string Username,
    string Email,
    DateTimeOffset CreatedAt
);
