namespace ChatApp.Domain.Users;

public class User
{
    public Guid Id { get; private set; }
    public string Username { get; private set; } = default!;
    public string Email { get; private set; } = default!;
    public string PasswordHash { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }

    private User() { }

    public User(Guid id, string username, string email, string passwordHash)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Username = username ?? throw new ArgumentNullException(nameof(username));
        Email = email ?? throw new ArgumentNullException(nameof(email));
        PasswordHash = passwordHash ?? throw new ArgumentNullException(nameof(passwordHash));
        CreatedAt = DateTimeOffset.UtcNow;
    }
}
