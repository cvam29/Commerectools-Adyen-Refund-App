# ADR-0006 — Reconciliation strategy for indeterminate / missing webhooks

**Status:** Accepted

## Context
A gateway call can time out (unknown outcome) and a settlement webhook can be delayed,
duplicated, out-of-order, or never arrive. The local state must converge to the gateway's truth
without ever risking a double refund.

## Decision
- An **indeterminate** outcome (timeout/5xx/circuit-open) is **parked**, never re-submitted.
- The `RefundOrchestrator` awaits the webhook with a timeout; on timeout it **reconciles**.
- A `ReconciliationTimerFunction` sweeps every 5 minutes for refunds stuck in
  AwaitingWebhook/Indeterminate/Reconciling and reconciles them.
- Reconciliation converges against the gateway (the source of truth). Because the original
  idempotency key is reused, querying/replaying returns the original result with no duplicate
  refund. A gateway with no record converges the refund to Failed.

## Consequences
- Zero double-refund risk even when outcomes are unknown.
- Eventual consistency: a stuck refund may take up to one sweep interval to converge.
- Terminal states are immutable, so a late webhook arriving after reconciliation is a no-op.
