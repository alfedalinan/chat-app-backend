using ChatApp.Application;
using ChatApp.Api.Configuration;
using ChatApp.Infrastructure;
using ChatApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.HttpOverrides;
using ChatApp.Api.Configuration;
using ChatApp.Api.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
const string BrowserCorsPolicy = "BrowserCors";

ProductionConfigurationValidator.Validate(builder.Configuration);
var rateLimitSettings = new RateLimitSettings();
builder.Configuration.GetSection("RateLimits").Bind(rateLimitSettings);
builder.Services.AddSingleton(rateLimitSettings);
builder.Services.AddSingleton<IRateLimitService, InMemoryRateLimitService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy, out var address)) options.KnownProxies.Add(address);
    }
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(BrowserCorsPolicy, policy =>
    {
        var allowedOrigins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .GetChildren()
            .Select(section => section.Value)
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .Cast<string>()
            .ToArray();

        policy
            .WithOrigins(allowedOrigins)
            .AllowCredentials()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddSignalR();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Configure JWT Bearer to support SignalR query string access_token
builder.Services.Configure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(
    Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme,
    options =>
    {
        options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },
            OnAuthenticationFailed = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("ChatApp.Api.Authentication");

                logger.LogWarning(
                    "JWT authentication failed. Event={Event} Path={Path} RequestId={RequestId} Outcome={Outcome}",
                    "AuthenticationFailed",
                    context.HttpContext.Request.Path,
                    context.HttpContext.TraceIdentifier,
                    "Rejected");
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("ChatApp.Api.Authentication");

                logger.LogWarning(
                    "JWT authentication challenge issued. Event={Event} Path={Path} RequestId={RequestId} Outcome={Outcome}",
                    "AuthenticationChallenge",
                    context.HttpContext.Request.Path,
                    context.HttpContext.TraceIdentifier,
                    "Rejected");

                if (!context.Response.HasStarted)
                {
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    return context.Response.WriteAsJsonAsync(new
                    {
                        success = false,
                        error = new
                        {
                            code = "UNAUTHORIZED",
                            message = "Authentication is required.",
                            details = (object?)null
                        }
                    });
                }

                return Task.CompletedTask;
            },
            OnForbidden = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("ChatApp.Api.Authentication");

                logger.LogWarning(
                    "Authorization failed. Event={Event} Path={Path} RequestId={RequestId} Outcome={Outcome}",
                    "AuthorizationFailed",
                    context.HttpContext.Request.Path,
                    context.HttpContext.TraceIdentifier,
                    "Rejected");

                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    return context.Response.WriteAsJsonAsync(new
                    {
                        success = false,
                        error = new
                        {
                            code = "FORBIDDEN",
                            message = "You are not authorized to access this resource.",
                            details = (object?)null
                        }
                    });
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddOpenApi();

var app = builder.Build();

// Apply database migrations on startup if relational
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (dbContext.Database.IsRelational())
    {
        try
        {
            dbContext.Database.Migrate();
        }
        catch
        {
            // Database might not be available at startup; readiness probes will report unhealthy.
        }
    }
}

// Configure the HTTP request pipeline.
app.UseMiddleware<ChatApp.Api.Middleware.ErrorHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();

app.UseCors(BrowserCorsPolicy);
app.UseAuthentication();
app.UseMiddleware<ChatApp.Api.Middleware.RateLimitingMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatApp.Api.Hubs.ChatHub>("/hubs/chat", options =>
{
    options.Transports = HttpTransportType.WebSockets |
                         HttpTransportType.ServerSentEvents |
                         HttpTransportType.LongPolling;
})
    .RequireCors(BrowserCorsPolicy)
    .RequireAuthorization();

app.Run();

public partial class Program { }
