# ADR 0002: Conversation participant profile visibility

## Context

Conversation responses are built from `ConversationParticipantDto` and are
returned to authenticated members of the conversation. The current DTO exposes
profile and membership information for each participant.

## Decision

Keep participant email visible to conversation participants as the MVP policy.
The current participant response includes exactly these fields:

- `UserId`
- `Username`
- `Email`
- `JoinedAt`

This records the current API contract and does not change the DTO or filter email
from conversation participant responses.

## Consequences

Conversation participants can identify one another using the username and email
returned with membership information. Email is therefore exposed to every
authorized participant in the conversation, not only to the participant who owns
the address. Clients can rely on these four fields while this MVP policy remains
in effect.

## Reconsider when

Reconsider this decision if privacy requirements change, participant visibility
needs differ by conversation type or role, or the product introduces a separate
profile/privacy policy. Any change should update the DTO, API contract, and client
expectations together.
