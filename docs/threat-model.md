# Threat Model

A money-movement system. The assets are (1) the ability to move money (issue refunds) and
(2) cardholder/PII data. This model follows the data flow
**frontend → API → gateway (Adyen) → webhook → reconciliation** and applies STRIDE per trust
boundary. Each control names the test or mechanism that enforces it.

## Assets & trust boundaries

| Boundary | From → To | Trusted? |
|----------|-----------|----------|
| B1 | Browser → Refund API (HTTP) | untrusted client |
| B2 | Refund API → Adyen (HTTPS) | trusted egress (API key) |
| B3 | Adyen → Webhook endpoint (HTTP) | untrusted ingress (HMAC-signed) |
| B4 | Saga ↔ Durable storage / commercetools | trusted, in-VNet |

## Controls

### Spoofing
- **Webhook authenticity (B3):** every webhook's HMAC-SHA256 signature is verified **before
  any processing**; a forged signature is rejected (`AdyenHmacValidator`, `WebhookProcessor`;
  tests `AdyenHmacValidatorTests`, `WebhookProcessorTests` — 6E.1).
- **Caller identity (B1):** roles are taken from the authenticated principal's claims, never
  the request body (`CreateRefundFunction.ResolveRoles`).

### Tampering
- **Money integrity:** amounts are integer minor units + currency end to end; the Architecture
  test fails the build if any Core member is `float`/`double`/`decimal` (`MoneyRuleTests`).
- **Forward-only saga:** illegal/backward transitions throw; terminal states are immutable, so a
  tampered/late event cannot corrupt a settled refund (`RefundStateMachineTests` — 6E.3).

### Repudiation
- **Immutable audit log:** every transition is appended with who/what/when/amount/mode/
  correlation-id (`IAuditLog`, `RefundSaga`; test `Correlation_id_flows_through_to_every_audit_entry` — 6G.5).

### Information disclosure
- **No PAN/PII in logs:** `LogRedactor` masks card numbers (last-4 only) and redacts sensitive
  fields before logging (`LogRedactorTests` — 6G.6).
- **Secrets:** Adyen API key / HMAC key and commercetools credentials load from configuration /
  **Key Vault references** — never committed (`local.settings.json.example` documents the keys;
  `.gitignore` excludes `local.settings.json` and `*.env`).

### Denial of service
- **Rate limiting:** per-caller fixed-window limiter on the create endpoint returns 429 when
  exceeded (`FixedWindowRateLimiter` — 6G.4).
- **Circuit breaker:** a struggling gateway is shielded; refunds fail fast and park for
  reconciliation rather than hammering Adyen (`CircuitBreaker` — 6D.7).

### Elevation of privilege
- **Authorization:** role check + per-refund amount cap + a large-refund approval threshold that
  requires a second authoriser (`RoleBasedAuthorizationPolicy`; tests
  `RoleBasedAuthorizationPolicyTests`, `ExecuteAsync_rejects_an_unauthorized_caller_before_the_gateway`
  — 6G.1/6G.2/6G.3).

## Observability (defence in depth)

- One **correlation id** flows frontend → API → gateway → webhook → reconciliation and is on
  every audit entry and structured log line.
- **Metrics** to emit: refund success rate, time-to-settle, stuck-refund count, dead-letter
  depth. **Alerts:** stuck-count > threshold, DLQ depth > 0, success-rate drop, circuit open.
- The **reconciliation timer** is the safety net: any refund stuck in
  AwaitingWebhook/Indeterminate/Reconciling is swept and converged against the gateway.
