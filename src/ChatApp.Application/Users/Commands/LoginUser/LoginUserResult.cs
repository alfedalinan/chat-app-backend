namespace ChatApp.Application.Users.Commands.LoginUser;

public record LoginUserResult(
    Guid Id,
    string Username,
    string Email,
    DateTimeOffset CreatedAt,
    string Token
);
