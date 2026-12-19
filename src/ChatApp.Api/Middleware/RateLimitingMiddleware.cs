using System.Text.Json;
using ChatApp.Api.Configuration;
using ChatApp.Api.RateLimiting;

namespace ChatApp.Api.Middleware;

public sealed class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IRateLimitService _rateLimits;
    private readonly RateLimitSettings _settings;

    public RateLimitingMiddleware(RequestDelegate next, IRateLimitService rateLimits, RateLimitSettings settings)
    {
        _next = next;
        _rateLimits = rateLimits;
        _settings = settings;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var (policy, rule, keys) = GetLimit(context);
        if (policy is null || rule is null || keys is null)
        {
            await _next(context);
            return;
        }

        var decision = _rateLimits.TryAcquire(policy, rule, keys);
        if (decision.Allowed)
        {
            await _next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "application/json";
        context.Response.Headers.RetryAfter = decision.RetryAfterSeconds.ToString();
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            success = false,
            error = new
            {
                code = "RATE_LIMITED",
                message = "Too many requests. Please try again later.",
                details = (object?)null,
                traceId = context.TraceIdentifier
            }
        }));
    }

    private (string? Policy, RateLimitRule? Rule, IReadOnlyCollection<string>? Keys) GetLimit(HttpContext context)
    {
        var path = context.Request.Path;
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (HttpMethods.IsPost(context.Request.Method) && string.Equals(path.Value, "/api/auth/login", StringComparison.OrdinalIgnoreCase))
            return ("login", _settings.Login, ["ip:" + ip]);

        if (HttpMethods.IsPost(context.Request.Method) && string.Equals(path.Value, "/api/auth/register", StringComparison.OrdinalIgnoreCase))
            return ("registration", _settings.Registration, ["ip:" + ip]);

        if (HttpMethods.IsPost(context.Request.Method) && path.StartsWithSegments("/api/conversations") && path.Value?.EndsWith("/messages", StringComparison.OrdinalIgnoreCase) == true)
        {
            var user = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? context.User.FindFirst("sub")?.Value
                ?? "anonymous";
            return ("messages", _settings.Messages, ["user:" + user, "ip:" + ip]);
        }

        return (null, null, null);
    }
}
