using ChatApp.Application.Conversations.Commands.CreatePrivateConversation;
using ChatApp.Application.Conversations.Commands.SendMessage;
using ChatApp.Application.Conversations.Queries.GetMyConversations;
using ChatApp.Application.Conversations.Queries.GetConversationById;
using ChatApp.Application.Conversations.Queries.GetConversationMessages;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatApp.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/conversations")]
public class ConversationsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ConversationsController(IMediator mediator)
    {
        _mediator = mediator;
    }

        [HttpGet]
        public async Task<IActionResult> GetMyConversations(CancellationToken cancellationToken)
        {
            var conversations = await _mediator.Send(new GetMyConversationsQuery(), cancellationToken);

            return Ok(new
            {
                success = true,
                data = conversations
            });
        }

    [HttpPost]
    public async Task<IActionResult> CreatePrivateConversation([FromBody] CreatePrivateConversationCommand command, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(command, cancellationToken);

        var statusCode = result.IsCreated ? StatusCodes.Status201Created : StatusCodes.Status200OK;

        return StatusCode(statusCode, new
        {
            success = true,
            data = result.Conversation
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetConversationById(Guid id, CancellationToken cancellationToken)
    {
        var conversation = await _mediator.Send(new GetConversationByIdQuery(id), cancellationToken);

        return Ok(new
        {
            success = true,
            data = conversation
        });
    }

    [HttpGet("{id:guid}/messages")]
    public async Task<IActionResult> GetConversationMessages(
        Guid id,
        [FromQuery] int? pageSize,
        [FromQuery] string? cursor,
        CancellationToken cancellationToken,
        [FromQuery] bool recovery = false)
    {
        var query = new GetConversationMessagesQuery(id, pageSize, cursor, recovery);
        var result = await _mediator.Send(query, cancellationToken);

        return Ok(new
        {
            success = true,
            data = result
        });
    }

    [HttpPost("{id:guid}/messages")]
    public async Task<IActionResult> SendMessage(
        Guid id,
        [FromBody] SendMessageRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        // Idempotency is optional at the HTTP boundary. The application command
        // requires a key, so use a unique key for requests that do not provide one.
        var command = new SendMessageCommand(id, request.Content, idempotencyKey ?? Guid.NewGuid().ToString("N"));
        var result = await _mediator.Send(command, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            success = true,
            data = result.Message
        });
    }
}

public record SendMessageRequest(string Content);
