# Commercetools + Adyen Refund Platform

> A production-grade, **failure-resilient** refund platform for commercetools orders paid via
> Adyen. A refund is modelled as a **durable, resumable saga** — persisted as a state machine
> *before* any external call — so that no crash, timeout, duplicate webhook, or concurrent
> operator can ever cause a double refund.

<!-- Badges activate once the repo is pushed to GitHub (see "Repository status" below). -->
![backend-ci](https://github.com/cvam29/commercetools-adyen-refund-app/actions/workflows/backend-ci.yml/badge.svg)
![frontend-ci](https://github.com/cvam29/commercetools-adyen-refund-app/actions/workflows/frontend-ci.yml/badge.svg)
![codeql](https://github.com/cvam29/commercetools-adyen-refund-app/actions/workflows/codeql.yml/badge.svg)
![coverage](https://img.shields.io/badge/Refunds.Core%20coverage-97%25-brightgreen)

**This is a money-movement system. Correctness under partial failure is the primary
requirement; features are secondary.** See [`CLAUDE.md`](CLAUDE.md) for the standing rules and
[`PROGRESS.md`](PROGRESS.md) for build status and the per-edge-case test coverage.

## The pitch

Most "refund" demos issue one synchronous API call and hope. This one treats a refund as what it
really is in production: a **distributed, eventually-consistent money movement** across
commercetools and Adyen, where the network lies, webhooks arrive late/twice/out-of-order, and
processes crash mid-flight. The whole design exists to make a **double refund impossible** while
still converging every refund to the truth.

## Refund modes

| Mode           | Items                  | Shipping |
|----------------|------------------------|----------|
| `ItemOnly`     | selected line(s) × qty | excluded |
| `ShippingOnly` | excluded               | included |
| `FullOrder`    | all remaining          | included |

## Architecture

Hexagonal (ports & adapters); dependencies point inward. Full diagrams (Mermaid saga + sequence)
in [`docs/architecture.md`](docs/architecture.md).

```
frontend/ (Next.js 16, App Router, TS)   order lookup · refund composer · live status · ops view
backend/
  Refunds.Api             isolated-worker Azure Functions host (HTTP + Durable + Timer)
  Refunds.Core            pure domain — saga, validator, calculator, Money, state machine. Zero SDK refs.
  Refunds.Infrastructure  adapters — Adyen · commercetools · Azure Table storage · telemetry · security
  Refunds.Tests           Unit · Integration · Functions · Contract · Architecture
```

- **Backend:** .NET 10 isolated-worker Azure Functions; Durable Functions drive the refund saga;
  a timer sweeps for reconciliation.
- **Payments:** Adyen Checkout API (**v72**) + signed async webhook (HMAC-SHA256 verified).
- **Commerce:** commercetools Order + Payment; refund modelled as a pending Payment Transaction
  with custom fields recording mode, lines, and shipping.
- **Durable state:** saga record + idempotency store + immutable audit log behind interfaces
  (Azure Table; Cosmos-swappable).

## The failure-handling story

| Failure | What the platform does |
|---------|------------------------|
| Double-click / client retry / concurrent operators | Atomic idempotency reserve → exactly one refund; the rest replay the existing record. |
| Gateway timeout (unknown outcome) | Classified **Indeterminate**, parked, **never re-submitted** → reconciled. |
| Gateway 5xx / 429 | Bounded retry with the **same Idempotency-Key** (can't double-refund); then park. |
| Gateway down | Circuit breaker fails fast → park for reconciliation. |
| Forged/duplicate/out-of-order webhook | HMAC verified before any processing; de-duped on `pspReference+eventCode`; terminal states immutable. |
| Webhook never arrives | Orchestration timeout → reconciliation sweep converges against the gateway. |
| Crash mid-flight | Saga resumes from persisted state; submitted-but-unconfirmed → reconcile, never re-submit. |
| commercetools 409 | Refetch → reapply → capped backoff. |
| Over-refund / unauthorized / over-cap | Server validates + authorizes (role + cap + approval threshold); the client guard is advisory only. |

Every one of the ~50 cases in [`SETUP PROMPT.md`](SETUP%20PROMPT.md) §6 maps to a named test —
see the coverage table in [`PROGRESS.md`](PROGRESS.md).

## Local development

### Backend (≈290 tests)

```bash
cd backend
dotnet restore
dotnet build -warnaserror
dotnet test
# func start    # requires Azure Functions Core Tools + Azurite; see local.settings.json.example
```

### Frontend

```bash
cd frontend
npm install
npm test          # Jest + RTL
npm run build
npm run test:e2e  # Playwright (installs browsers)
```

## Documentation

- [`docs/architecture.md`](docs/architecture.md) — system + saga + sequence diagrams (Mermaid)
- [`docs/runbook.md`](docs/runbook.md) — stuck refund, dead-letter, secret rotation, health/alerts
- [`docs/threat-model.md`](docs/threat-model.md) — STRIDE per trust boundary, control → test
- [`docs/adr/`](docs/adr/) — six architecture decision records

## A note on doc verification

External API shapes were **verified against current official docs, not recalled from memory**,
with the source URLs cited in code: the Adyen Checkout API version (**v72**), refund endpoint, and
HMAC scheme (`AdyenHmacValidator` passes Adyen's published known-answer vector); and the
commercetools .NET SDK package (`commercetools.Sdk.Api`) + `addTransaction` / transaction
Custom Fields shape (`ICommercetoolsClient`).

## Repository status

Built locally with all backend + frontend checks green. Not yet pushed to a remote — push to
`github.com/cvam29/commercetools-adyen-refund-app` to activate the CI badges above. Tagged
`v0.1.0`.

## License

[MIT](LICENSE) © 2026 Shivam Panchal
