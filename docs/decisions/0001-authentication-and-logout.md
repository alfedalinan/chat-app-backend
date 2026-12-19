# ADR 0001: Authentication and logout

## Context

The API and SignalR hub need an authenticated identity for protected requests. The
current implementation creates signed JWT bearer tokens and validates them without
maintaining server-side session state. `JwtSettings:Issuer` and
`JwtSettings:Audience` configure the token metadata, while `JwtSettings:ExpiryMinutes`
configures the lifetime (60 minutes by default). Tokens contain the user's `sub`,
name identifier, username, and email claims.

`POST /api/auth/logout` requires authentication, but the logout command has no
server-side state to update.

## Decision

Use signed JWT bearer authentication. Validate the issuer, audience, signature, and
lifetime with zero clock skew; use the configured symmetric signing secret and
expiry. The same bearer token can authenticate HTTP requests and SignalR chat
connections (the hub also accepts it through its `access_token` query parameter).

Logout is stateless and client-side: the client should discard its token when it
logs out. The endpoint does not revoke or record tokens. A copied token remains
usable for authenticated requests until its configured expiry.

## Consequences

Clients do not need a server session or logout round trip to clear local
credentials, and the API remains horizontally simple from an authentication-state
perspective. However, logout cannot invalidate a token that was copied or stolen;
there is no server-side token revocation or blacklist in the current
implementation.

## Reconsider when

Reconsider this decision if the product requires immediate invalidation after
logout, account-wide session management, forced logout, or faster response to a
compromised token. A revocation mechanism and its shared storage/availability
requirements would then need to be designed explicitly.
