namespace ChatApp.Api.Configuration;

public sealed class RateLimitSettings
{
    public RateLimitRule Login { get; set; } = new() { PermitLimit = 5, WindowSeconds = 60 };
    public RateLimitRule Registration { get; set; } = new() { PermitLimit = 3, WindowSeconds = 3600 };
    public RateLimitRule Messages { get; set; } = new() { PermitLimit = 30, WindowSeconds = 60 };
}

public sealed class RateLimitRule
{
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
}
