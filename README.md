# Commercetools + Adyen Refund Platform

> A production-grade, failure-resilient **refund platform** for commercetools orders paid
> via Adyen. A refund is modelled as a **durable, resumable saga** — persisted as a state
> machine before any external call — so that no crash, timeout, or duplicate event can ever
> cause a double refund.

<!-- Badges added in Phase 9 -->
<!-- ![backend-ci](...) ![frontend-ci](...) ![codeql](...) ![coverage](...) -->

This is a money-movement system. **Correctness under partial failure is the primary
requirement; features are secondary.** See [`CLAUDE.md`](CLAUDE.md) for the standing rules
and [`PROGRESS.md`](PROGRESS.md) for build status.

## Refund modes

| Mode           | Items                  | Shipping |
|----------------|------------------------|----------|
| `ItemOnly`     | selected line(s) × qty | excluded |
| `ShippingOnly` | excluded               | included |
| `FullOrder`    | all remaining          | included |

## Architecture at a glance

Hexagonal (ports & adapters). Dependencies point inward.

```
frontend/ (Next.js, App Router, TS)
   └── order lookup · refund composer · live status · ops view

backend/
  Refunds.Api             HTTP + Durable Functions + Timer triggers (the host)
  Refunds.Core            pure domain — owns the ports. Zero SDK references.
  Refunds.Infrastructure  adapters — Adyen · commercetools · Azure storage · telemetry
  Refunds.Tests           Unit · Integration · Functions · Contract · Architecture
```

- **Backend:** .NET 10 isolated-worker Azure Functions; Durable Functions drive the refund
  saga; a timer sweeps for reconciliation.
- **Payments:** Adyen Checkout refund API + signed async webhook (HMAC verified).
- **Commerce:** commercetools Order + Payment; refund modelled as a Payment Transaction
  with custom fields recording mode, lines, and shipping.
- **Durable state:** saga record + idempotency store + immutable audit log, behind
  interfaces (Azure Table / Cosmos — Core doesn't know which).

## Repository layout

See [`SETUP PROMPT.md`](SETUP%20PROMPT.md) §3 for the full target tree and the 10-phase
build plan, and [`PROGRESS.md`](PROGRESS.md) for what's done.

## Local development

### Backend

```bash
cd backend
dotnet restore
dotnet build
dotnet test
```

### Frontend

```bash
cd frontend
npm install
npm test
npm run build
```

> Full local-run instructions (Azure Functions host, sandbox credentials, the
> failure-handling walkthrough) are completed in Phase 9 (`docs/runbook.md`).

## Documentation

- [`docs/architecture.md`](docs/architecture.md) — system + saga + sequence diagrams
- [`docs/runbook.md`](docs/runbook.md) — operating a stuck refund, a DLQ message, secret rotation
- [`docs/threat-model.md`](docs/threat-model.md) — security model
- [`docs/adr/`](docs/adr/) — architecture decision records

## License

[MIT](LICENSE) © 2026 Shivam Panchal
