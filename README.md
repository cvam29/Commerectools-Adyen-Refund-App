# Commercetools + Adyen Refund Platform

> A production-grade, **failure-resilient** refund platform for commercetools orders paid via
> Adyen. A refund is modelled as a **durable, resumable saga** — persisted as a state machine
> *before* any external call — so that no crash, timeout, duplicate webhook, or concurrent
> operator can ever cause a double refund.

[![backend-ci](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/backend-ci.yml/badge.svg)](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/backend-ci.yml)
[![frontend-ci](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/frontend-ci.yml/badge.svg)](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/frontend-ci.yml)
[![codeql](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/codeql.yml/badge.svg)](https://github.com/cvam29/Commerectools-Adyen-Refund-App/actions/workflows/codeql.yml)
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

| Mode               | Items                  | Shipping |
|--------------------|------------------------|----------|
| `ItemOnly`         | selected line(s) × qty | excluded |
| `ShippingOnly`     | excluded               | included |
| `FullOrder`        | all remaining          | included |
| `ItemsAndShipping` | selected line(s) × qty | included |

`ItemsAndShipping` covers the common partial return where the customer keeps some
items but the shipping is also refunded — without refunding the whole order.

## Architecture

Hexagonal (ports & adapters); dependencies point inward. Full diagrams (Mermaid saga + sequence)
in [`docs/architecture.md`](docs/architecture.md).

- **Backend:** .NET 10 isolated-worker Azure Functions; Durable Functions drive the refund saga;
  a timer sweeps for reconciliation.
- **Payments:** Adyen Checkout API (**v72**) + signed async webhook (HMAC verified via the
  official **`Adyen`** .NET SDK's `HmacValidator`).
- **Commerce:** the official **`commercetools.Sdk.Api`** v2 SDK — Order + Payment; refund
  modelled as a pending Payment Transaction with custom fields (mode, lines, shipping); order
  search by id / order number / email; returns marked refunded via `setReturnPaymentState`.
- **Durable state:** saga record + idempotency store + immutable audit log behind interfaces
  (Azure Table; Cosmos-swappable).

## Project structure

```
Commerectools-Adyen-Refund-App/
├─ README.md  PROGRESS.md  CLAUDE.md  SETUP PROMPT.md  LICENSE  .editorconfig  .gitattributes
├─ .github/workflows/        backend-ci.yml · frontend-ci.yml · codeql.yml
├─ docs/
│  ├─ architecture.md  runbook.md  threat-model.md
│  └─ adr/                    0001–0006 architecture decision records
├─ backend/
│  ├─ Refunds.sln  Directory.Build.props
│  ├─ Refunds.Core/                       ← pure domain, BCL-only (zero SDK refs)
│  │  ├─ Money/                            Money · MinorUnits · Currency · CurrencyMismatchException
│  │  ├─ Models/                           RefundRequest/Record/Error, Order/PaymentSnapshot,
│  │  │                                    ReturnItemSnapshot, OrderSearch, RefundMode/State + transitions
│  │  ├─ Abstractions/                     IPaymentGateway · ICommerceRepository · IRefundStore ·
│  │  │                                    IIdempotencyStore · IAuditLog · IWebhookDeduplicationStore ·
│  │  │                                    IAuthorizationPolicy · IRateLimiter · IClock · IIdGenerator
│  │  └─ Refunds/                          RefundValidator · RefundAmountCalculator ·
│  │                                       RefundStateMachine · RefundSaga
│  ├─ Refunds.Infrastructure/              ← adapters
│  │  ├─ Adyen/                            AdyenPaymentGateway · AdyenHmacValidator (official SDK) ·
│  │  │                                    AdyenResponseClassifier · CircuitBreaker · AdyenOptions
│  │  ├─ Commercetools/                    SdkCommercetoolsClient (commercetools.Sdk.Api) ·
│  │  │                                    CommercetoolsRepository · OptimisticConcurrencyRetrier
│  │  ├─ Storage/                          Table{Refund,Idempotency,Audit,WebhookDedup}Store ·
│  │  │                                    RefundRecordJson · MoneyJsonConverter
│  │  ├─ Security/                         RoleBasedAuthorizationPolicy · FixedWindowRateLimiter
│  │  ├─ Telemetry/                        LogRedactor
│  │  └─ Common/                           SystemClock · GuidIdGenerator
│  ├─ Refunds.Api/                         ← isolated-worker Functions host
│  │  ├─ Functions/                        CreateRefund · RefundOrchestrator(+activities) ·
│  │  │                                    AdyenWebhook · ReconciliationTimer · GetRefundStatus ·
│  │  │                                    OrderSearch · OpsStuckRefunds · Health
│  │  ├─ Processing/                       HttpStatusMapper · WebhookProcessor
│  │  ├─ Contracts/                        RefundStatusDto · AdyenWebhookPayload
│  │  ├─ Program.cs  RefundsServiceRegistration.cs  host.json  local.settings.json.example
│  └─ Refunds.Tests/                       Unit · Integration · Functions · Contract · Architecture
│     ├─ Architecture/  Unit/  Integration/  Builders/  Fakes/
└─ frontend/                               ← Next.js 16 (App Router, TS)
   ├─ app/                                 page (home + search) · orders/[orderId] · ops
   ├─ components/                          RefundComposer · OrderSearch · AmountSummary · RefundStatusBadge
   ├─ lib/                                 money.ts · correlation.ts · refund-api-client.ts · types.ts
   ├─ __tests__/                           Jest + React Testing Library
   └─ e2e/                                 Playwright (happy + failure)
```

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

Published at [`github.com/cvam29/Commerectools-Adyen-Refund-App`](https://github.com/cvam29/Commerectools-Adyen-Refund-App)
with all backend + frontend checks green; the CI badges above reflect the latest `main` run.
Tagged `v0.1.0` locally (tag not yet pushed).

## License

[MIT](LICENSE) © 2026 Shivam Panchal
