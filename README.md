# ChatApp Backend Solution (.NET 11)

This repository contains the backend solution structure for the Chat Application built with **.NET 11**.

## Solution Structure

```
├── src/
│   ├── ChatApp.Api/             # ASP.NET Core Web API, Controllers, Hubs, Middleware
│   ├── ChatApp.Application/     # Application business logic, CQRS/handlers, DTOs, interfaces
│   ├── ChatApp.Domain/          # Domain models, entities, value objects, rules, enums
│   └── ChatApp.Infrastructure/  # Persistence, Identity, EF Core, Repositories, external services
├── tests/
│   ├── ChatApp.Domain.Tests/
│   ├── ChatApp.Application.Tests/
│   └── ChatApp.Api.IntegrationTests/
├── docker-compose.yml           # PostgreSQL & Redis services
└── README.md
```

## Getting Started

1. **Prerequisites**: [.NET 11 SDK](https://dotnet.microsoft.com/) and Docker Desktop.
2. **Run Infrastructure**:
   ```bash
   docker compose up -d
   ```
3. **Build Solution**:
   ```bash
   dotnet build ChatApp.slnx
   ```
4. **Run Tests**:
   ```bash
   dotnet test ChatApp.slnx
   ```

## Real-Time Messaging (SignalR Hub)

- `POST /hubs/chat`: Authenticated ASP.NET Core SignalR hub endpoint (requires JWT `access_token` query parameter for client connection, e.g., `/hubs/chat?access_token=<token>`).
  - **Methods**:
    - `JoinConversation(Guid conversationId)`: Verifies caller membership in the conversation and adds the connection to the conversation-scoped group (`conversation-{conversationId}`).
    - `LeaveConversation(Guid conversationId)`: Removes the connection from the conversation group.
    - `SendMessage(Guid conversationId, string content, string? idempotencyKey)`: Validates and persists the message via application handler, broadcasts `MessageReceived` with the persisted `MessageDto` to the conversation group, and returns an acknowledgement containing the saved `MessageDto`. Persistence errors abort sending, while post-persistence broadcast failures are logged separately while successfully acknowledging the saved message.
  - **Client Events**:
    - `MessageReceived`: Receives `MessageDto` when new messages are sent in joined conversation groups.

## Health Check Endpoints

- `GET /health/live`: Public liveness endpoint reporting process availability (returns HTTP 200 OK while the API process is running without checking external dependencies).
- `GET /health/ready`: Public readiness endpoint verifying database connectivity via Entity Framework Core:
  - Returns **HTTP 200 OK** (`{ "status": "Healthy" }`) when PostgreSQL is reachable.
  - Returns **HTTP 503 Service Unavailable** (`{ "status": "Unhealthy" }`) with a sanitized generic body when the database is unavailable or connection checks fail.

