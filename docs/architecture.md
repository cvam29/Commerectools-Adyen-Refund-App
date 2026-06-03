# Architecture

> Stub — completed in Phase 9 with Mermaid saga + sequence diagrams. The authoritative
> design lives in `SETUP PROMPT.md` (§1–§3) and `CLAUDE.md` until then.

## Overview

Hexagonal (ports & adapters). `Refunds.Core` owns the domain and the interfaces (ports);
`Refunds.Infrastructure` provides adapters (Adyen, commercetools, Azure storage,
telemetry); `Refunds.Api` is the Azure Functions host that wires everything and drives the
saga with Durable Functions.

## Refund saga (state machine)

```
Requested → Validated → SubmittedToGateway → AwaitingWebhook ─┬─→ Succeeded
   │            │               │                 │           ├─→ Failed
   │            │               │                 └─(timeout)──→ Reconciling → Succeeded/Failed
   └─→ Rejected └─→ Rejected    └─→ Indeterminate → Reconciling
```

_TODO (Phase 9): Mermaid state diagram, create→pending→succeeded sequence diagram,
webhook + reconciliation sequence diagrams._
