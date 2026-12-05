using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetMyConversations;

public record GetMyConversationsQuery : IRequest<List<ConversationDto>>;
