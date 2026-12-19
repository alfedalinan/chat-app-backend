# ADR 0003: Rate-limit scope

## Context

The API protects selected endpoints with `RateLimitingMiddleware` and
`InMemoryRateLimitService`. The service uses fixed windows and counters stored in
process memory. The configured defaults are five login attempts per minute, three
registrations per hour, and 30 message sends per minute.

## Decision

Use the current in-memory fixed-window limiter with these keys:

- Login: `ip:{remote-ip}`
- Registration: `ip:{remote-ip}`
- Message sends: both `user:{authenticated-user-id}` and `ip:{remote-ip}`

A message send is allowed only when both its authenticated-user and IP counters
are below the configured permit limit. Counters are held only within one API
process; they are not shared across instances or replicas. Redis is not used by
the application for rate limiting.

## Consequences

The limiter is simple and requires no external dependency for a single API
process. It also means limits are per process rather than global: a client can
receive separate budgets from separate instances, and counters disappear when a
process restarts. The remote IP must be correctly resolved through the configured
forwarded-header trust boundary for IP-based limits to represent the client.

## Reconsider when

Reconsider this decision before scaling the API horizontally, when rate limits
must be consistent across replicas or restarts, or when operational requirements
call for durable/shared counters. At that point, choose and configure shared
rate-limit storage and define its failure and keying behavior explicitly.
