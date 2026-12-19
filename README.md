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
├── Dockerfile                   # Multi-stage .NET 11 API image
├── docker-compose.yml           # API & PostgreSQL services; optional Redis
└── README.md
```

## Architecture

See [the backend architecture and message-flow diagrams](docs/architecture.md) for the implemented API, application, domain, and infrastructure responsibilities, plus planned React client work and current delivery gaps.

### Architecture decision records

- [ADR 0001: Authentication and logout](docs/decisions/0001-authentication-and-logout.md)
- [ADR 0002: Conversation participant profile visibility](docs/decisions/0002-conversation-participant-profile-visibility.md)
- [ADR 0003: Rate-limit scope](docs/decisions/0003-rate-limit-scope.md)

## Project Status

### Implemented

- ASP.NET Core HTTP API for registration, login, current-user and logout operations; user search and lookup; private conversations; message send and paged/recovery history; and liveness/readiness checks.
- Authenticated SignalR messaging at `/hubs/chat`, including conversation-scoped groups, membership checks, message persistence before broadcast, reconnect re-authentication, and connection-scoped group membership.
- JWT bearer authentication, PostgreSQL persistence through EF Core, checked-in migrations, idempotent message sends, and in-process fixed-window rate limits.
- Three backend test projects: `ChatApp.Domain.Tests`, `ChatApp.Application.Tests`, and `ChatApp.Api.IntegrationTests`. The integration project covers HTTP, health, SignalR, and configuration behavior; its focused persistence tests use a disposable PostgreSQL container.

### Planned or unverified

- No browser client is included in this repository. A React client remains planned, so the complete two-browser user experience is unverified.
- The server-side integration suite does verify concurrent SignalR connections for the same user and their connection-scoped groups. That is not an end-to-end browser test.
- Deployment configuration and deployment instructions are future work. Docker Compose documents a reproducible local API/PostgreSQL startup path only; it is not a deployed service.

## Local Developer Setup

These instructions support Windows, macOS, and Linux. The commands use the cross-platform `dotnet` CLI and Docker Compose.

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- Docker Desktop on Windows or macOS, or Docker Engine with the Compose plugin on Linux
- Git

Verify the tools before continuing:

```bash
dotnet --version
docker compose version
```

### Configuration

The Docker Compose setup reads local values from a root `.env` file. Create it
from the checked-in example before starting the stack:

```bash
cp .env.example .env
```

On PowerShell, use `Copy-Item .env.example .env`. Review the values and replace
the example `JWT_SECRET` with a local secret of at least 32 characters. The
`.env` file is ignored by Git and is passed to the API as environment
variables; database credentials and the JWT secret are not embedded in the
Docker image.

The API reads these settings:

- `ConnectionStrings:DefaultConnection` — the PostgreSQL connection string.
- `JwtSettings:Secret` — the signing secret used for access tokens.
- `JwtSettings:Issuer`, `JwtSettings:Audience`, and `JwtSettings:ExpiryMinutes` — token metadata and lifetime.
- `Cors:AllowedOrigins` — an explicit array of browser origins allowed to call the API and `/hubs/chat`. Development defaults are `http://localhost:3000` and `http://localhost:5173`; change them if a local client uses another origin. The base configuration is empty.
- `RateLimits:Login`, `RateLimits:Registration`, and `RateLimits:Messages` — fixed-window `PermitLimit` and `WindowSeconds` settings. Defaults are 5 login attempts/minute, 3 registrations/hour, and 30 message sends/minute per authenticated-user/IP key. Limits are in-process and therefore apply per API instance.
- `ForwardedHeaders:KnownProxies` — optional IP addresses of trusted reverse proxies. Forwarded client IP headers are used only when the request comes through a configured proxy; do not trust arbitrary client-supplied forwarding headers.

The checked-in values in `src/ChatApp.Api/appsettings.Development.json` are development-only placeholders that match the local PostgreSQL container. The shared `appsettings.json` intentionally contains no database credentials or JWT signing secret. Never commit real passwords, signing keys, or other secrets.

At startup, the API requires `ConnectionStrings:DefaultConnection` to be a syntactically valid PostgreSQL connection string and requires `JwtSettings:Secret` to contain at least 32 UTF-8 bytes. Validation errors identify the setting and failed requirement without echoing configured values. `JwtSettings:Issuer`, `JwtSettings:Audience`, and `JwtSettings:ExpiryMinutes` default to `ChatApp.Api`, `ChatApp.Client`, and `60` when omitted.

For a temporary local override, set .NET configuration environment variables before starting the API. On PowerShell:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=chatapp;Username=postgres;Password=password123"
$env:JwtSettings__Secret = "replace-with-a-local-secret-at-least-32-characters"
$env:Cors__AllowedOrigins__0 = "https://app.example.com"
```

On macOS/Linux (Bash or a compatible shell):

```bash
export ConnectionStrings__DefaultConnection='Host=localhost;Port=5432;Database=chatapp;Username=postgres;Password=password123'
export JwtSettings__Secret='replace-with-a-local-secret-at-least-32-characters'
export Cors__AllowedOrigins__0='https://app.example.com'
export RateLimits__Login__PermitLimit=5
export RateLimits__Login__WindowSeconds=60
```

The double underscore (`__`) maps to the `:` hierarchy used by .NET configuration. Use a local user-secrets store instead of environment variables if preferred; do not add secret values to tracked `appsettings` files. Missing or invalid required settings fail API startup; this is separate from database availability. If PostgreSQL is configured correctly but unavailable, startup continues and `/health/ready` remains unhealthy until the database is reachable.

For multiple deployment origins, provide indexed variables such as `Cors__AllowedOrigins__0` and `Cors__AllowedOrigins__1`. Origins must include the scheme and port when applicable (for example, `https://app.example.com`); do not use `*`, especially because credentialed browser connections are enabled.

### Start the local Compose stack

From the repository root, build the API image and start PostgreSQL and the API:

```bash
docker compose up --build
```

Compose waits for PostgreSQL's `pg_isready` health check before starting the
API. PostgreSQL is published on `localhost:5432`; the API is published on
`localhost:8080`.

Redis is optional for the current MVP: it is defined in a non-default Compose
profile because the application does not currently reference it. Start it
explicitly when working on a feature that needs it:

```bash
docker compose --profile redis up --build
```

### Run the API without Docker

To run only the API from the host, first start PostgreSQL and then restore,
build, and start the API with:

```bash
docker compose up -d postgres
dotnet build ChatApp.slnx
dotnet run --project src/ChatApp.Api
```

Use the URL printed by `dotnet run`. With the checked-in launch settings, the HTTP URL is normally `http://localhost:5143`; the HTTPS profile may also expose `https://localhost:7026`. If using the local development HTTPS certificate, a command-line client may need its certificate verification disabled (for example, `curl -k`).

### Database migrations

On startup, the API attempts to apply all pending Entity Framework Core migrations automatically. If PostgreSQL is unavailable at startup, the API can still start, but `/health/ready` remains unhealthy until the database is reachable.

Developers who want to apply migrations explicitly can run:

```bash
dotnet ef database update \
  --project src/ChatApp.Infrastructure \
  --startup-project src/ChatApp.Api
```

Run this from the repository root. The infrastructure project contains the `AppDbContext` and migrations; the API is the startup project that supplies configuration and dependency registration. If `dotnet ef` is not installed, install the tool once with `dotnet tool install --global dotnet-ef`.

### Verify the API

Confirm process availability and database readiness using the public health endpoints. For the Compose stack, use:

```bash
curl http://localhost:8080/health/live
curl http://localhost:8080/health/ready
```

Both should return HTTP 200 when the API is running and PostgreSQL is reachable. `/health/live` checks only the process; `/health/ready` also checks the database.

If the API is running with `dotnet run`, use its host port instead (normally
`http://localhost:5143`).

To verify an authenticated request, register a development user and copy the token from `data.token` in the response:

```bash
curl -X POST http://localhost:5143/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"localuser","email":"localuser@example.com","password":"LocalPassword123!","displayName":"Local User"}'
```

Then call the current-user endpoint with that bearer token:

```bash
curl http://localhost:5143/api/auth/me \
  -H "Authorization: Bearer <access-token>"
```

Access tokens returned by login are JWT bearer tokens signed with `JwtSettings:Secret`,
validated against the configured issuer and audience, and valid for
`JwtSettings:ExpiryMinutes` (60 minutes by default). Send the token in the
`Authorization: Bearer <access-token>` header for protected API requests. The
chat hub accepts the same token through its `access_token` query parameter.

`POST /api/auth/logout` is authenticated and returns success without server-side
token revocation. Logout is stateless: the client must discard its token, which
otherwise remains valid until its configured expiry.

To send a message, call `POST /api/conversations/{conversationId}/messages` with
an authenticated request, an `Idempotency-Key` header (1–100 non-whitespace
characters), and a JSON body such as `{"content":"Hello"}`. The response is
`201 Created` and returns the persisted message, including its `data.id`. The
key is retained for the message lifetime and is scoped to the authenticated
sender. Retrying the same sender, key, conversation, and content returns the
original message; reusing a key with a different payload returns `409 Conflict`.
Different senders may use the same key.

Rate-limited HTTP requests return `429 Too Many Requests`, a `Retry-After`
header, and a generic error body. SignalR `SendMessage` invocations return a
generic hub error containing the retry delay. Rejected sends are neither saved
nor broadcast. Because the counters are in memory, a future multi-instance
deployment would need a shared limiter (such as Redis) before scaling
horizontally.

To catch up on messages after a disconnected period, call
`GET /api/conversations/{conversationId}/messages?recovery=true` as an
authenticated conversation participant. Recovery returns persisted messages in
ascending `(CreatedAt, Id)` order. Pass the opaque `data.nextCursor` value as
`cursor` on the next request to receive only messages strictly after that
position. An empty recovery page preserves a supplied cursor, or points at the
latest persisted message when no cursor was supplied. Each message includes its
stable `data.id`, which can be used to deduplicate SignalR and recovery data.

The same endpoint defaults to a page size of 50 when `pageSize` is omitted;
supplied values must be between 1 and 100. Without `recovery=true`, the first
page contains the newest messages but returns them chronologically, and
`nextCursor` continues toward older messages. Cursors encode the UTC
`(CreatedAt, Id)` keyset boundary and remain valid even if the referenced
message is later deleted. Responses use `{ "success": true, "data": {
"messages": [...], "nextCursor": "..." } }`.

If the username or email already exists, use the login endpoint instead and copy its `data.token`:

```bash
curl -X POST http://localhost:5143/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"usernameOrEmail":"localuser","password":"LocalPassword123!"}'
```

### Stop services and clean up

Stop the Compose containers without removing database data:

```bash
docker compose stop
```

To stop and remove the containers and network while keeping the PostgreSQL volume, use:

```bash
docker compose down
```

To reset the local database and delete all data stored in the Compose volume, use the following only when that data is disposable:

```bash
docker compose down -v
```

### Build and test

```bash
dotnet build ChatApp.slnx
dotnet test ChatApp.slnx
```

The solution contains three backend test projects:

- `tests/ChatApp.Domain.Tests` — domain rules and entity behavior.
- `tests/ChatApp.Application.Tests` — application handlers, validation, and identity behavior.
- `tests/ChatApp.Api.IntegrationTests` — HTTP controllers, health checks, SignalR connections, configuration, and persistence integration.

### PostgreSQL persistence tests

The API integration tests continue to use EF Core InMemory. The focused persistence suite uses Testcontainers to start a disposable PostgreSQL 16 container, creates a random test-only database, and applies the checked-in migrations before testing repositories and database constraints. It never uses the API or developer connection string.

Run it locally, or invoke the same command from CI:

```bash
dotnet test tests/ChatApp.Api.IntegrationTests/ChatApp.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Persistence"
```

Docker Desktop (Windows/macOS) or Docker Engine (Linux) must be installed, running, and accessible to the test process. A CI runner invoking this command needs a working Docker daemon with permission to start containers. The fixture disposes its PostgreSQL container after the test collection completes.

## Real-Time Messaging (SignalR Hub)

The chat hub is available at `/hubs/chat` for an authenticated client. No browser
client is included in this repository; the server-side SignalR client tests are
the reproducible evaluation path. Allowed origins are controlled by
`Cors:AllowedOrigins`, and the same policy covers negotiate requests and browser
preflight requests. The server supports WebSockets, Server-Sent Events (SSE),
and Long Polling.

- `/hubs/chat`: Authenticated ASP.NET Core SignalR hub endpoint (requires a valid JWT `access_token` query parameter for every new connection, including reconnects, e.g., `/hubs/chat?access_token=<token>`). Each connection is independent, so concurrent sessions for the same user are supported.
  - **Methods**:
    - `JoinConversation(Guid conversationId)`: Verifies caller membership in the conversation and adds the connection to the conversation-scoped group (`conversation-{conversationId}`). Each connection may join up to 20 distinct conversations; repeated joins are idempotent.
    - `LeaveConversation(Guid conversationId)`: Removes the connection from the conversation group.
    - `SendMessage(Guid conversationId, string content, string? idempotencyKey)`: Validates and persists the message via application handler, sends `MessageReceived` with the persisted `MessageDto` to connections that joined the conversation group, and returns an acknowledgement containing the saved `MessageDto`. Persistence errors abort sending, while post-persistence delivery failures are logged separately while successfully acknowledging the saved message.
  - **Client Events**:
    - `MessageReceived`: Receives `MessageDto` when new messages are sent in joined conversation groups. Reconnecting creates a new connection, so clients must call `JoinConversation` again. SignalR removes group membership when a connection disconnects; no application-level subscription timeout or active-conversation preference is persisted.

## Health Check Endpoints

- `GET /health/live`: Public liveness endpoint reporting process availability (returns HTTP 200 OK while the API process is running without checking external dependencies).
- `GET /health/ready`: Public readiness endpoint verifying database connectivity via Entity Framework Core:
  - Returns **HTTP 200 OK** (`{ "status": "Healthy" }`) when PostgreSQL is reachable.
  - Returns **HTTP 503 Service Unavailable** (`{ "status": "Unhealthy" }`) with a sanitized generic body when the database is unavailable or connection checks fail.

