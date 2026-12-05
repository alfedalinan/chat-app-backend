namespace ChatApp.Application.Users.Queries.GetUserById;

public record GetUserByIdResult(
    Guid Id,
    string Username,
    string Email,
    DateTimeOffset CreatedAt
);
