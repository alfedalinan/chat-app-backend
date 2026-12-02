namespace ChatApp.Domain.Users;

public class UserProfile
{
    public Guid UserId { get; }
    public string? DisplayName { get; private set; }
    public string? AvatarUrl { get; private set; }

    public UserProfile(Guid userId, string? displayName = null, string? avatarUrl = null)
    {
        UserId = userId;
        DisplayName = displayName;
        AvatarUrl = avatarUrl;
    }
}
