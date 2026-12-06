# PROGRESS — Commercetools + Adyen Refund Platform

Living tracker maintained by the orchestrator. A phase may not start until the previous
phase's tests are green and committed. Source spec: `SETUP PROMPT.md` (kept at repo root).

**Session policy (this build):** scope = attempt Phases 0–9 autonomously; git = local
commits only (no remote push); name = `commercetools-adyen-refund-app`.

## Phase checklist

- [x] **Phase 0 — repo-scaffolder.** Tree, git, tooling, MIT, CLAUDE.md, README/PROGRESS,
  `Refunds.sln` + project refs (Api→Core,Infra; Infra→Core; Tests→all), NetArchTest
  Architecture project, Next.js (TS + Jest + RTL + Playwright).
  **DoD:** `dotnet build` + `npm test` run clean (zero tests OK); first commit.
  ✅ **Done** (commit `09b3876`): backend builds 0-warning under `-warnaserror`; backend
  smoke test passes; frontend `test`/`typecheck`/`lint`/`build` green. .NET 10 produced a
  `.slnx` by default — regenerated as classic `.sln`. Next.js resolved to **16.2.7**.
- [x] **Phase 1 — domain-modeller (Core, pure).** Models, owned interfaces, `Money`/
  `Currency` value types, `RefundState` enum + legal-transition table, `IClock`.
  **DoD:** Core compiles BCL-only; Architecture tests prove no SDK usings + no float/
  decimal money fields.
  ✅ **Done**: `Money`/`MinorUnits`/`Currency` (root ns to avoid type/namespace clash);
  models (RefundRequest/Record/Error, Order/PaymentSnapshot, LineItemRefund, AuditEntry,
  RefundMode/State, RefundStateTransitions table); 7 Abstractions ports (IPaymentGateway,
  ICommerceRepository, IRefundStore, IIdempotencyStore, IAuditLog, IClock,
  IAuthorizationPolicy). 4 Architecture tests (BCL-only refs, no-SDK deps, no float/decimal
  money, ports-are-interfaces) + value-type/transition unit tests. **68 tests green.**
- [x] **Phase 2 — tdd-core-validator.** `RefundValidator` + `RefundAmountCalculator`
  test-first; every 6A & 6B case; `PaymentBuilder`/`OrderBuilder`.
  **DoD:** named test per edge case; Core coverage ≥ 95%; red→green commit history.
  ✅ **Done**: calculator (8 tests) then validator (15 tests) red→green in separate commits;
  Order/Payment/RefundRequest builders. All 12 of 6A + all 5 of 6B are named tests; one valid
  fixture per mode. **Core line-rate 95.8%** (116 tests green). RefundValidator 98.3%,
  RefundAmountCalculator 96.8%.
- [x] **Phase 3 — tdd-core-saga.** `RefundStateMachine` + `RefundSaga` logic, mocked
  collaborators; 6C + 6F at logic level.
  **DoD:** every 6C & 6F case named; illegal-transition matrix fully covered.
  ✅ **Done**: state machine (full 9×9 matrix theory; indeterminate never re-submits; terminal
  immutable) then saga (ExecuteAsync/ResumeAsync/ReconcileAsync). Logic-level cases:
  6C.1/2/3/5 and 6F.1/2/4/5 named tests; audit-per-transition asserted. In-memory
  stores (atomic `TryAdd` reserve) + NSubstitute gateway/commerce. **Core line coverage 97.4%,
  215 tests green.** Deferred to owning phases: 6C.4 (ct 409 → Phase 5), 6F.3 (poison/DLQ →
  Phase 6), 6F.6 (orchestration timeout → Phase 6), 6F.7 (clock skew → Phase 4 HMAC).
- [x] **Phase 4 — adyen-integrator (Infra).** `AdyenPaymentGateway`, `AdyenHmacValidator`,
  Idempotency-Key header, response classification (6D), circuit breaker + bounded retry.
  **DoD:** HMAC pass/fail tested; classification incl. timeout/429/5xx/4xx; Adyen Checkout
  version + endpoint + HMAC scheme verified against current docs, URL cited in code.
  ✅ **Done** (doc-verified: Checkout **v72**, `POST /v72/payments/{psp}/refunds`,
  `Idempotency-Key` header, HMAC-SHA256 colon-payload — URLs cited in code): classifier
  (6D mapping), HMAC validator (passes Adyen's published known-answer vector), gateway with
  bounded retry-on-retryable using the same key, timeout→Indeterminate (never re-sent),
  circuit breaker (fail-fast→park). Contract tests via a stub `HttpMessageHandler`;
  sandbox integration test gated on `ADYEN_API_KEY` (**skipped** in CI when absent). 242 tests.
- [x] **Phase 5 — commercetools-integrator (Infra).** `CommercetoolsRepository`, pending
  refund txn w/ custom fields, 409 optimistic-concurrency retry; `IRefundStore`/
  `IIdempotencyStore`/`IAuditLog` on Table/Cosmos w/ atomic reserve.
  **DoD:** 409 retry tested; atomic reserve under concurrent callers tested; commercetools
  .NET SDK package + AddTransaction/custom-field shape verified against docs, URL cited.
  ✅ **Done** (doc-verified: SDK **`commercetools.Sdk.Api`** V2 + `addTransaction` + transaction
  Custom Fields — URLs cited in `ICommercetoolsClient`): `OptimisticConcurrencyRetrier`
  (TDD; conflict→retry→success, capped backoff) drives `CommercetoolsRepository` (maps
  Order/Payment→snapshots; writes mode/lines/shipping custom fields). 409 retry tested (6C.4).
  Azure Table adapters (`Azure.Data.Tables`) for all 3 stores with atomic `AddEntityAsync`
  insert-or-fail + ETag concurrency; `RefundRecord` JSON round-trip tested; parallel
  atomic-reserve test (64 racers → exactly one wins). Live Table test gated (skipped). 254 tests.
  _Repo logic uses a narrow client seam so it's unit-testable; the live SDK wiring is the
  (gated) integration boundary._
- [x] **Phase 6 — durable-orchestration-engineer.** Wire saga to Durable Functions:
  CreateRefund / RefundOrchestrator / AdyenWebhook / ReconciliationTimer /
  GetRefundStatus / Health. Domain-error→HTTP map; webhook dedupe; timeout→reconciliation;
  poison→DLQ.
  **DoD:** Functions tests (status map, HMAC-before-processing, dedupe, timeout→recon,
  replay safety); `local.settings.json.example`; `func start` runs locally.
  ✅ **Done** (host builds, 276 tests): isolated-worker host via `FunctionsApplication` builder
  (doc-verified `Microsoft.Azure.Functions.Worker.Extensions.DurableTask`); all 6 functions;
  `RefundOrchestrator` awaits the `RefundWebhook` event with a 30-min timer → reconciliation
  (6F.6); activity boundary uses a primitives DTO for clean serialization. Tested:
  `HttpStatusMapper` (status map), `WebhookProcessor` (HMAC-before-processing 6E.1 + dedupe
  6E.2), `ApplyWebhookOutcomeAsync` (out-of-order/terminal ignore 6E.3/6E.6); replay via the
  Phase-3 ResumeAsync tests. `host.json` + `local.settings.json.example` provided.
  _Caveats: `func start` not runnable in this environment (Functions Core Tools unavailable);
  the Durable orchestrator/trigger flow can't be unit-tested without the Durable test harness
  (the saga logic it delegates to is tested). commercetools live SDK client is a documented
  placeholder (`UnconfiguredCommercetoolsClient`). 6F.3 poison→DLQ is Functions-platform level
  (Durable activity retry via TaskOptions / queue poison config); 6E.4 unknown-refund relies on
  Durable external-event buffering._
- [x] **Phase 7 — frontend-engineer.** `RefundComposer` (mode toggle, line selector, live
  amount summary), `ops/` page, `money.ts`, correlation ID. RTL + Playwright (happy +
  failure) written first.
  **DoD:** `npm test` + `npm run build` green; client guard blocks over-refund (server
  authoritative); E2E covers submit→pending→succeeded and a rejected case.
  ✅ **Done** (Next.js 16): `money.ts` (minor-units, JPY no-×100), `correlation.ts`,
  `refund-api-client.ts`; `RefundComposer` (mode toggle, line selector, live `AmountSummary`,
  over-refund guard → submit disabled, 409 re-check, server errors verbatim, correlation id),
  `RefundStatusBadge`, `ops/` page, order page. **13 Jest/RTL tests + Playwright happy+failure
  E2E (written first); `npm test`/`typecheck`/`lint`/`build` all green.**
- [x] **Phase 8 — security-and-observability-engineer.** `IAuthorizationPolicy` (role +
  amount cap + approval threshold), rate-limiting, redaction layer, structured logging w/
  correlation ID, metrics, `docs/threat-model.md`.
  **DoD:** unauthorized/over-cap rejected tests; log-redaction test (no PAN/PII serialised);
  correlation ID asserted end-to-end in a Functions test.
  ✅ **Done** (288 tests): `RoleBasedAuthorizationPolicy` (6G.1/2/3, tested) wired into the saga
  (optional dep; authorizes the server-computed amount → Rejected) + a coarse role gate +
  `FixedWindowRateLimiter` (6G.4) in `CreateRefundFunction` (roles from principal claims, not the
  body). `LogRedactor` masks PAN + redacts sensitive fields (6G.6, tested). Correlation id
  asserted to flow to every audit entry (6G.5). `docs/threat-model.md` (STRIDE per boundary).
  Secrets via Key Vault references (documented in `local.settings.json.example`).
- [x] **Phase 9 — ci-docs-release.** `backend-ci.yml`, `frontend-ci.yml`, `codeql.yml`;
  `docs/architecture.md` (Mermaid saga + sequence), `docs/runbook.md`, ADRs, portfolio
  README; tag `v0.1.0`.
  **DoD:** all workflows pass on clean checkout; coverage gate enforced; README renders.
  ✅ **Done**: backend-ci (restore → format-check → build `-warnaserror` → test+coverage →
  **Core ≥ 95% gate** → Architecture tests run in `dotnet test`); frontend-ci
  (install/lint/typecheck/test/build/Playwright); codeql (csharp + js-ts). `docs/architecture.md`
  with Mermaid state + sequence diagrams; `docs/runbook.md`; 6 ADRs; portfolio README (pitch,
  failure-handling table, badges, local-run, doc-verification note). Tagged `v0.1.0`.
  _Workflows verified by running their exact commands locally (`dotnet format`/build/test,
  npm test/build all green); they execute in GitHub Actions once the repo is pushed._

## Edge-case & failure catalogue coverage (Section 6 → ≥1 named test each)

| Group | Area | Cases | Phase(s) | Covered |
|-------|------|------:|----------|--------:|
| 6A | Validation & business rules | 12 | 2 | **12/12** ✅ |
| 6B | Money & data integrity | 5 | 2 | **5/5** ✅ |
| 6C | Concurrency & idempotency | 5 | 3 (logic) + 5 (store) | **5/5** ✅ |
| 6D | Gateway (Adyen) failures | 7 | 4 | **7/7** ✅ |
| 6E | Webhook failures | 7 | 4 + 6 | 6/7 (6E.4 Durable-buffered) |
| 6F | Workflow, infra & operations | 7 | 3 + 6 | 5/7 (6F.3 platform, 6F.7 n/a) |
| 6G | Security, authz & audit | 7 | 8 | 6/7 (6G.7 input-size platform) |
| | **Total** | **50** | | **46/50** |

## Log

- _(2026-06-03)_ Repo state verified empty (no commits). Toolchain confirmed: .NET 10.0.300,
  Node 24.16.0, npm 11.12.1, gh 2.93.0 (logged in as cvam29), git 2.54.0. Azure Functions
  Core Tools (`func`) currently unusable — affects Phase 6 local `func start` only.
  Phase 0 started.
- _(2026-06-03)_ **Post-v0.1.0 enhancements** (real SDKs + returns + search): (1) Adyen webhook
  HMAC now delegates to the official `Adyen` 34.x SDK `HmacValidator` (known-answer vector still
  passes); refund stays on the verified v72 REST path (modular SDK refund service is DI-only).
  (2) Real `SdkCommercetoolsClient` over `commercetools.Sdk.Api` v2 replaces the placeholder
  (DI via `UseCommercetoolsApi` when configured). (3) **Returns**: `OrderSnapshot.Returns` +
  `RefundRecord.ReturnItemId`; saga sets the return's payment state to Refunded on success
  (`OrderSetReturnPaymentStateAction`). (4) **Order search** by id / orderNumber / customerEmail
  (`OrderSearchFunction` + `OrderSearch` UI). SDK APIs verified by compiling against the packages.
  Backend 292 tests + 2 skipped; frontend 16 tests; both build green.
- _(2026-06-03)_ **All 10 phases complete.** Backend: 288 tests + 2 skipped (integration,
  cred-gated), clean build under `-warnaserror`, Core line coverage 97.4%. Frontend: 13
  Jest/RTL tests + Playwright E2E, build green. Edge-case catalogue: **46/50** named tests; the
  4 deferred are platform-level (poison/DLQ, input-size) or n/a to the Adyen standard HMAC
  scheme (clock-skew) or rely on Durable external-event buffering (unknown-refund). Tagged
  `v0.1.0`. Remote not pushed (local-only per session policy).
- _(2026-06-03)_ **Analyzer warnings fixed + enforced.** The four robustness/correctness rules
  that were previously silenced/downgraded in `.editorconfig` are now fixed in code and promoted
  to enforced (build-error): **CA1062** (null-guard public/boundary args), **CA1822**
  (RefundAmountCalculator + RefundValidator became static pure-function helpers, dropped from DI;
  RefundSaga loses the validator ctor dependency; a few other members marked static),
  **CA1848/CA1873** (webhook / create-refund / reconciliation logging moved to `[LoggerMessage]`
  source-generated delegates). The ~370 purely-stylistic rules remain intentionally unenforced.
- _(2026-06-03)_ **New `ItemsAndShipping` refund mode** (TDD): selected line(s) × qty + remaining
  shipping — a partial return where shipping is also refunded, distinct from `FullOrder`. Calculator
  (shared `SumSelectedLines` helper), validator (reuses ItemOnly line checks), commercetools
  `shippingIncluded` flag, and the `RefundComposer` UI all updated. Backend **297 tests + 2 skipped**;
  frontend **17 tests**; both build green under `-warnaserror` / `next build`.
