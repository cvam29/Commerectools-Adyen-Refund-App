# ADR-0004 — Idempotency-first ordering

**Status:** Accepted

## Context
Double-clicks, client retries, concurrent operators, and at-least-once delivery can all trigger
the same refund more than once. A double refund is the worst failure mode.

## Decision
**Reserve before acting.** The saga atomically reserves the idempotency key (insert-or-fail,
not check-then-write) and persists the record *before* any external call. The loser of a race
returns the existing record with no second gateway call. The same idempotency key is sent to
Adyen, so even a retry there returns the original result. Webhooks are de-duplicated on
`pspReference + eventCode`.

## Consequences
- Exactly-one-wins under concurrency; replays are safe no-ops.
- Requires an atomic store primitive (Azure Table `AddEntityAsync`; ConcurrentDictionary in tests).
- Identity is unified: orchestration instance id = refund id = Adyen merchantReference, so the
  webhook routes to the right saga.
