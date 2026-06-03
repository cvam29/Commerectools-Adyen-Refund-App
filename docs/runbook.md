# Runbook

Operational procedures for the refund platform. The golden rule: **the gateway is the source
of truth for money.** When in doubt, reconcile against Adyen — never guess and never re-submit
an indeterminate refund.

## A stuck refund (AwaitingWebhook / Indeterminate / Reconciling)

A refund is "stuck" when it has not reached a terminal state.

1. **Inspect:** `GET /api/refunds/{refundId}` → state, amount, gatewayReference, correlationId.
   Pull the audit trail (`IAuditLog.GetForRefundAsync`) to see every transition + actor + time.
2. **Let reconciliation work first.** The `ReconciliationTimerFunction` sweeps every 5 minutes
   and converges stuck refunds against the gateway. Most resolve themselves.
3. **Force a reconcile** (if urgent): invoke `ReconcileActivity` / `RefundSaga.ReconcileAsync`
   for the refund id. It pulls the gateway's truth and converges to Succeeded/Failed.
4. **Never** re-issue the refund manually with a new idempotency key — that risks a double
   refund. Reconciliation re-uses the original key, so the gateway returns the original result.

## A dead-letter / poison message

Durable activity failures retry with backoff (TaskOptions). A refund whose activity keeps
failing remains non-terminal and is caught by the reconciliation sweep.

1. Find the orchestration instance (instance id = `refund-{idempotencyKey}`); inspect its history.
2. If a transient dependency caused it, the next sweep or a manual `ReconcileAsync` resolves it.
3. If the input is genuinely bad (malformed), the refund stays `Rejected`/parked — no money moved.
4. Alert on dead-letter depth > 0; investigate the underlying dependency before replaying.

## Secret rotation (Adyen API key / HMAC key, commercetools credentials)

Secrets are Key Vault references; rotation has **zero double-refund risk** because idempotency
is keyed on the request, not the secret.

1. Add the new secret version in Key Vault.
2. Update the app setting's Key Vault reference (or let versionless references pick it up).
3. For the **Adyen HMAC key**: configure the new key in the Adyen Customer Area, deploy the new
   `Adyen:HmacKey`, then disable the old key. Briefly accept both during the overlap if needed.
4. Restart/slot-swap the Functions app to reload settings. In-flight refunds are unaffected —
   they resume from persisted state.

## Health & alerts

- `GET /api/health` — readiness incl. dependency pings.
- **Metrics:** refund success rate, time-to-settle, stuck-refund count, dead-letter depth.
- **Alerts:** stuck-count over threshold, DLQ depth > 0, success-rate drop, circuit breaker open.
  First response: check the gateway/commerce dependency health, then let reconciliation converge.
