using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetConversationById;

public record GetConversationByIdQuery(Guid ConversationId) : IRequest<ConversationDto>;
