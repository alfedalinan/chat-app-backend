# Backend Architecture

This document describes the implemented backend and the intended browser-client boundary. The diagrams are Mermaid source kept in the repository so they can be reviewed and edited with the code.

## System context and components

```mermaid
flowchart LR
    React[React browser client\nPLANNED — not implemented]:::planned

    subgraph API[ASP.NET Core API — implemented]
        HTTP[HTTP entry point\nControllers]
        HUB[SignalR entry point\nChatHub]
        MW[Middleware\nJWT/auth pipeline, errors, rate limiting]
    end

    subgraph APP[Application layer — implemented]
        HANDLERS[MediatR handlers]
        VALIDATION[Validation]
        INTERFACES[Repository and identity interfaces]
    end

    subgraph DOMAIN[Domain layer — implemented]
        ENTITIES[Conversation, participant, message, user entities]
        RULES[Domain rules and invariants]
    end

    subgraph INFRA[Infrastructure — implemented]
        EF[EF Core AppDbContext]
        REPOS[Repositories]
        JWT[JWT token and current-user services]
    end

    DB[(PostgreSQL)]

    React -.->|planned HTTP and SignalR client| HTTP
    React -.->|planned browser connection| HUB
    HTTP --> MW
    HUB --> MW
    MW --> HANDLERS
    MW --> JWT
    HANDLERS --> VALIDATION
    HANDLERS --> INTERFACES
    HANDLERS --> ENTITIES
    ENTITIES --> RULES
    INTERFACES -. implemented by .-> REPOS
    INTERFACES -. implemented by .-> JWT
    REPOS --> EF
    EF -->|Npgsql connection| DB

    classDef planned fill:#fff3cd,stroke:#b58105,stroke-dasharray: 5 5,color:#5f4600;
```

The API exposes authenticated controllers for HTTP requests and `ChatHub` at `/hubs/chat` for SignalR connections. Middleware handles the request pipeline, including JWT authentication/authorization, error handling, and the in-process rate limiter. Application handlers coordinate validation and use abstractions; domain entities enforce domain behavior; infrastructure supplies EF Core persistence, repositories, and JWT/current-user services. PostgreSQL is the configured relational store. Redis is present only as an optional Compose service and is not currently used by the application.

Authentication, participant profile visibility, and rate-limit boundaries are recorded in the [architecture decision records](decisions/). In particular, logout is stateless and does not revoke tokens, and rate-limit counters are local to each API process.

## Message flow and recovery

```mermaid
sequenceDiagram
    autonumber
    participant C as Authenticated client
    participant HTTP as HTTP endpoint
    participant HUB as SignalR ChatHub
    participant A as SendMessage handler
    participant R as Conversation repository
    participant DB as PostgreSQL
    participant G as Joined conversation group

    C->>HTTP: POST /api/conversations/{id}/messages
    C->>HUB: SendMessage(conversationId, content, idempotencyKey)
    Note over HTTP,HUB: Both entry points require JWT authentication

    alt HTTP send
        HTTP->>A: MediatR SendMessageCommand
    else SignalR send
        HUB->>A: MediatR SendMessageCommand
    end

    A->>R: Load conversation and participants
    R->>DB: Read conversation membership
    DB-->>R: Conversation
    R-->>A: Membership result
    A->>A: Validate sender membership and command
    A->>R: Add message
    R->>DB: Persist message and conversation update
    DB-->>R: Saved message
    R-->>A: Persisted MessageDto

    alt New SignalR message
        A-->>HUB: Saved message
        HUB->>G: MessageReceived(saved message)
        G-->>C: Broadcast to joined connections
    else HTTP message or idempotent retry
        A-->>HTTP: Saved message
        HTTP-->>C: 201 response / existing saved message
    end

    Note over C,G: Reconnect requires a new JWT-authenticated connection and JoinConversation
    C->>HTTP: GET /api/conversations/{id}/messages?recovery=true&cursor=...
    HTTP->>A: GetConversationMessagesQuery
    A->>A: Authenticate and check conversation membership
    A->>R: Read messages after cursor
    R->>DB: Query ordered by (CreatedAt, Id) ascending
    DB-->>R: Paged persisted history and nextCursor
    R-->>A: History page
    A-->>C: Authenticated recovery response
```

The HTTP send endpoint and SignalR `SendMessage` method share the application send handler. That handler independently authenticates the current user, checks conversation membership, validates the command, and persists through `IConversationRepository`. The hub broadcasts only after a newly created message has been saved. Recovery is an authenticated, membership-checked paged history request; its recovery cursor advances strictly after the `(CreatedAt, Id)` keyset boundary.

## Current gaps and operational notes

- The React browser client is planned and intentionally not represented as implemented. No browser client is included in this repository.
- SignalR group membership is connection-scoped. A reconnecting client must re-authenticate, rejoin its conversation groups, and request authenticated history recovery to catch up.
- Broadcast happens after persistence, but there is no durable delivery or replay mechanism for SignalR delivery failures. Recovery from PostgreSQL is the catch-up path.
- Rate limits are held in process, so limits are local to an API instance and are not shared across replicas.
- Redis is configured as an optional Docker Compose service, but the application does not currently use it for rate limiting, messaging, or any other runtime behavior.
- `POST /api/auth/logout` does not revoke a JWT; clients discard their token and a copied token remains usable until expiry.
