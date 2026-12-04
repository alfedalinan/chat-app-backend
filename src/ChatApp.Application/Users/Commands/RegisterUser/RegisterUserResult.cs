namespace ChatApp.Application.Users.Commands.RegisterUser;

public record RegisterUserResult(
    Guid Id,
    string Username,
    string Email,
    DateTimeOffset CreatedAt,
    string Token
);
