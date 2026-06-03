# ADR-0001 — Durable workflow (saga) vs synchronous request

**Status:** Accepted

## Context
A refund spans several external systems (commercetools, Adyen) and settles asynchronously via
a webhook that may be delayed, duplicated, out-of-order, or never arrive. A synchronous
request/response can't survive a process crash mid-flight without risking a lost or double refund.

## Decision
Model a refund as a **durable, resumable saga**, persisted as a state machine *before* any
external call, and drive it with **Azure Durable Functions**. The orchestration awaits the
webhook with a timeout and falls back to reconciliation.

## Consequences
- Crash-safe: any failure is recoverable by replaying persisted state.
- Forward-only transitions + immutable terminal states prevent corruption from late events.
- More moving parts (orchestrator, activities, timers) than a synchronous handler — justified by
  the correctness guarantees for money movement.
