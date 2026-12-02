namespace ChatApp.Domain.Users;

public class UserCredentials
{
    public string Username { get; }
    public string Email { get; }
    public string PasswordHash { get; }

    public UserCredentials(string username, string email, string passwordHash)
    {
        Username = username;
        Email = email;
        PasswordHash = passwordHash;
    }
}
