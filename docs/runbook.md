# Runbook

> Stub — completed in Phase 9. Operational procedures for the refund platform.

## Planned sections

- **A stuck refund** (`AwaitingWebhook`/`Reconciling`/`Indeterminate`): how to inspect the
  saga record, how reconciliation resolves it, when to intervene manually.
- **A dead-letter (poison) message**: how to inspect, replay, or discard safely.
- **Secret rotation**: rotating the Adyen HMAC key and API key via Key Vault references
  with zero double-refund risk.
- **Health & alerts**: what each metric/alert means and the first response.
