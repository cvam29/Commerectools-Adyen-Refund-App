# Threat Model

> Stub — authored in Phase 8 (`security-and-observability-engineer`).

## Scope

A money-movement system: the assets are (1) the ability to move money (refunds) and
(2) cardholder/PII data. Planned analysis covers authentication/authorization, webhook
authenticity (HMAC), idempotency/replay, rate-limiting, secret handling (Key Vault), audit
immutability, and log redaction (no PAN/PII).

_TODO (Phase 8): STRIDE per trust boundary (frontend → API → gateway → webhook →
reconciliation), mitigations, and the test that proves each control._
