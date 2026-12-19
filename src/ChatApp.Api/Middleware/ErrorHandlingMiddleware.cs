using System.Net;
using System.Text.Json;
using ChatApp.Application.Common.Exceptions;
using FluentValidation;

namespace ChatApp.Api.Middleware;

public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex, _logger);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception, ILogger logger)
    {
        var statusCode = HttpStatusCode.InternalServerError;
        var errorCode = "INTERNAL_SERVER_ERROR";
        var message = "An unexpected error occurred.";
        object? details = null;

        switch (exception)
        {
            case ValidationException validationException:
                statusCode = HttpStatusCode.BadRequest;
                errorCode = "VALIDATION_ERROR";
                message = "One or more validation failures have occurred.";
                details = validationException.Errors.Select(e => new { e.PropertyName, e.ErrorMessage });
                break;

            case MessageIdempotencyConflictException:
                statusCode = HttpStatusCode.Conflict;
                errorCode = "IDEMPOTENCY_CONFLICT";
                message = "A message already exists for this sender and idempotency key.";
                break;

            case PrivateConversationPairConflictException:
                statusCode = HttpStatusCode.Conflict;
                errorCode = "PRIVATE_CONVERSATION_CONFLICT";
                message = "A private conversation already exists for this user pair.";
                break;

            case ConflictException conflictException:
                statusCode = HttpStatusCode.Conflict;
                errorCode = conflictException.Code;
                message = conflictException.Message;
                break;

            case UnauthorizedException unauthorizedException:
                statusCode = HttpStatusCode.Unauthorized;
                errorCode = unauthorizedException.Code;
                message = unauthorizedException.Message;
                break;

            case NotFoundException notFoundException:
                statusCode = HttpStatusCode.NotFound;
                errorCode = notFoundException.Code;
                message = notFoundException.Message;
                break;

            default:
                logger.LogError(
                    "Unhandled exception. TraceId={TraceId} ExceptionType={ExceptionType} StackTrace={StackTrace} Method={Method} Path={Path}",
                    context.TraceIdentifier,
                    exception.GetType().FullName ?? exception.GetType().Name,
                    exception.StackTrace ?? "< unavailable >",
                    context.Request.Method,
                    context.Request.Path);
                break;
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        var response = new
        {
            success = false,
            error = new
            {
                code = errorCode,
                message = message,
                details = details,
                traceId = context.TraceIdentifier
            }
        };

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}
