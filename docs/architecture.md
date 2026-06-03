# Architecture

Hexagonal (ports & adapters). The pure domain (`Refunds.Core`) owns the interfaces;
`Refunds.Infrastructure` provides adapters (Adyen, commercetools, Azure storage, telemetry);
`Refunds.Api` is the .NET 10 isolated-worker Azure Functions host that wires DI and drives the
refund **saga** with Durable Functions. Dependencies point inward; an Architecture test fails
the build if `Refunds.Core` gains an SDK reference or stores money as a float.

```
frontend (Next.js)  ──HTTP──►  Refunds.Api (Functions host)
                                  │  CreateRefund · RefundOrchestrator (Durable) · AdyenWebhook
                                  │  ReconciliationTimer · GetRefundStatus · Health
                                  ▼
                               Refunds.Core  ◄── ports ──  Refunds.Infrastructure
                               (saga, validator,           (Adyen gateway, commercetools,
                                calculator, Money,          Azure Table stores, redaction,
                                state machine)              authz, rate-limit)
```

## Refund saga — state machine

```mermaid
stateDiagram-v2
    [*] --> Requested
    Requested --> Validated
    Requested --> Rejected
    Validated --> SubmittedToGateway
    Validated --> Rejected
    SubmittedToGateway --> AwaitingWebhook
    SubmittedToGateway --> Failed
    SubmittedToGateway --> Indeterminate
    AwaitingWebhook --> Succeeded
    AwaitingWebhook --> Failed
    AwaitingWebhook --> Reconciling: webhook timeout
    Indeterminate --> Reconciling
    Reconciling --> Succeeded
    Reconciling --> Failed
    Succeeded --> [*]
    Failed --> [*]
    Rejected --> [*]
```

Transitions are **forward-only** and persisted; each appends an immutable audit entry.
`Indeterminate` (timeout/5xx/circuit-open) is **never re-submitted** — only reconciled.
Terminal states are immutable, so a late/duplicate webhook is a no-op.

## Create → submit → settle (happy path)

```mermaid
sequenceDiagram
    participant UI as Frontend
    participant API as CreateRefund / Orchestrator
    participant Saga
    participant CT as commercetools
    participant Adyen
    UI->>API: POST /api/refunds (idempotencyKey, correlationId)
    API->>Saga: ExecuteAsync (atomic reserve → Requested)
    Saga->>CT: fetch order + payment
    Saga->>Saga: validate + compute amount + authorize
    Saga->>CT: add pending Refund transaction (custom fields)
    Saga->>Adyen: POST /v72/payments/{psp}/refunds (Idempotency-Key)
    Adyen-->>Saga: received → AwaitingWebhook
    Adyen-->>API: REFUND webhook (HMAC-signed)
    API->>API: verify HMAC, dedupe, raise event
    API->>Saga: ApplyWebhookOutcome → Succeeded
    Saga->>CT: transition transaction → Success
```

## Failure handling (the point of the build)

```mermaid
sequenceDiagram
    participant Saga
    participant Adyen
    participant Timer as ReconciliationTimer
    Saga->>Adyen: refund (Idempotency-Key)
    Adyen--xSaga: timeout / 5xx (unknown)
    Saga->>Saga: classify → Indeterminate (PARK, never re-submit)
    Note over Timer: every 5 min
    Timer->>Saga: ReconcileAsync(refundId)
    Saga->>Adyen: idempotent status pull / replay
    Adyen-->>Saga: original outcome (no duplicate refund)
    Saga->>Saga: converge → Succeeded / Failed
```

See [`../SETUP PROMPT.md`](../SETUP%20PROMPT.md) §6 for the full edge-case catalogue and
[`../PROGRESS.md`](../PROGRESS.md) for the test coverage of each case. ADRs: [`adr/`](adr/).
