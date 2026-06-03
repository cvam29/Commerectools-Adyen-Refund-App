# Master Prompt — Production-Grade Commercetools + Adyen Refund Platform

> Paste this entire file into your coding agent (Claude Code or equivalent) as the
> opening instruction. It is executed by an **orchestrator** that spawns
> **specialised subagents**, one phase at a time. Replace the placeholders first:
> `{{GITHUB_USERNAME}}`, `{{REPO_NAME}}` (suggest `commercetools-adyen-refunds`). Use the
> resolved values **verbatim and consistently** everywhere — the created repo, the `origin`
> remote, and every README badge/link must carry the exact same owner/name. GitHub paths are
> spelling- and case-sensitive, so a hand-typed "nicer" variant makes the CI badges 404.
> 
> This is a **money-movement system**. “Mostly works” is a failure. Correctness
> under partial failure is the primary requirement; features are secondary.

-----

## 0. Orchestrator Role & Non-Negotiable Principles

You are the **orchestrator**. You write no feature code. You plan, spawn subagents
per Section 5, verify each phase’s Definition of Done (DoD) before the next begins,
and maintain `PROGRESS.md`. A phase cannot start until the previous phase’s tests
are green and committed.

Principles every subagent must obey:

1. **TDD, always.** Red -> Green -> Refactor. No production line exists without a
   failing test that demanded it. Commit at every green bar (Conventional Commits).
1. **A refund is a durable, resumable workflow - never a single in-request call.**
   The refund intent is persisted as a state machine *before* any external call.
   Any crash must be recoverable by replaying state, with zero risk of double refund.
1. **The gateway is the source of truth for money; our state is eventually consistent
   with it.** Indeterminate outcomes are parked for reconciliation, never auto-retried.
1. **Money is integer minor units + explicit currency. Floats are banned** - a lint
   rule must fail the build if a `decimal`/`double` is used for money amounts.
1. **Hexagonal boundary is sacred.** `Refunds.Core` references no SDK, no Azure,
   no Adyen, no commercetools - only interfaces it defines. A build check enforces this.
1. **Idempotency end to end.** Every externally-triggered action is idempotent and
   safe to replay.
1. **Security & auditability are features, not afterthoughts.** Every refund is
   authorised, rate-limited, and recorded in an immutable audit log. No PII/PAN in logs.
1. **Observable by default.** One correlation ID flows frontend -> API -> gateway ->
   webhook -> reconciliation. Structured logs, metrics, health checks.

Stop and ask the user only if: credentials are needed, an external API’s *current*
shape cannot be verified from official docs, or a DoD fails twice for one subagent.

-----

## 1. What We Are Building

A refund platform with three refund modes and full failure handling.

- **Frontend:** Next.js (App Router, TS) - order lookup, refund composer, live status,
  and an operations view of stuck/failed refunds.
- **Backend:** .NET 10 **isolated worker** Azure Functions (GA on Functions 4.x as of
  Feb 2026; all plans except Linux Consumption). Uses **Durable Functions** for the
  refund saga + timers for reconciliation.
- **Payments:** Adyen (Checkout refund API; async signed webhook).
- **Commerce:** commercetools (Order + Payment; refund modelled as Payment Transaction
  with custom fields recording mode, lines, and shipping).
- **Durable state:** the refund saga record + idempotency + audit log (Azure Table /
  Cosmos via an interface - Core doesn’t know which).

### Refund modes (symmetric by design)

|Mode          |Items                 |Shipping|
|--------------|----------------------|--------|
|`ItemOnly`    |selected line(s) x qty|excluded|
|`ShippingOnly`|excluded              |included|
|`FullOrder`   |all remaining         |included|

-----

## 2. Refund Saga - the State Machine (design in Phase 1, drive in Phase 6)

```
Requested -> Validated -> SubmittedToGateway -> AwaitingWebhook -+-> Succeeded
   |            |               |                    |           +-> Failed
   |            |               |                    +-(timeout)-> Reconciling -> Succeeded/Failed
   +-> Rejected +-> Rejected    +-> Indeterminate -> Reconciling
```

Rules:

- Transition only forward; every transition is persisted + appended to the audit log.
- `Indeterminate` (gateway timeout/5xx with unknown result) -> **never** re-submit;
  go to `Reconciling`.
- `AwaitingWebhook` longer than threshold -> `Reconciling` (pull status from gateway).
- Terminal states (`Succeeded`, `Failed`, `Rejected`) are immutable.
- Re-entry with the same idempotency key returns the current record, never re-runs.

-----

## 3. Target Repository Layout

```
{{REPO_NAME}}/
|- README.md  PROGRESS.md  .gitignore  .editorconfig  LICENSE(MIT)  CLAUDE.md
|- docs/  (architecture.md, runbook.md, threat-model.md, adr/, diagrams/)
|- .github/workflows/  (backend-ci.yml, frontend-ci.yml, codeql.yml)
|- frontend/
|  |- app/  (orders/[orderId], refunds, ops/ - stuck & failed refunds)
|  |- components/ (RefundComposer, RefundModeToggle, LineItemSelector,
|  |               RefundStatusBadge, AmountSummary)
|  |- lib/ (refund-api-client.ts, money.ts, correlation.ts)
|  |- __tests__/
|- backend/
   |- Refunds.sln
   |- Refunds.Api/                 (HTTP + Durable + Timer triggers only)
   |  |- Functions/ (CreateRefundFunction, GetRefundStatusFunction,
   |  |              RefundOrchestrator[Durable], AdyenWebhookFunction,
   |  |              ReconciliationTimerFunction, HealthFunction)
   |- Refunds.Core/                (pure; zero SDK refs)
   |  |- Refunds/ (RefundValidator, RefundAmountCalculator, RefundSaga,
   |  |           RefundStateMachine)
   |  |- Money/   (Money, Currency, MinorUnits)
   |  |- Models/  (RefundRequest, RefundMode, LineItemRefund, OrderSnapshot,
   |  |           PaymentSnapshot, RefundRecord, RefundState, RefundError, AuditEntry)
   |  |- Abstractions/ (IPaymentGateway, ICommerceRepository, IRefundStore,
   |  |                 IIdempotencyStore, IAuditLog, IClock, IAuthorizationPolicy)
   |- Refunds.Infrastructure/      (Adyen, Commercetools, Storage, Telemetry)
   |- Refunds.Tests/ (Unit, Integration, Functions, Contract, Architecture)
```

`Architecture` tests assert the hexagonal rule and the no-floats-for-money rule
programmatically (e.g. NetArchTest) so violations fail CI.

-----

## 4. Git & Portfolio Setup (Phase 0)

1. `git init`, default branch `main`, trunk-based with short-lived `feat/phase-N-*`
   branches -> PR -> CI green -> squash-merge. No direct pushes to `main`.
1. `.gitignore` (bin/ obj/ .vs/ local.settings.json node_modules/ .next/ *.env*
   coverage/ .DS_Store), MIT `LICENSE`, `.editorconfig`, `CLAUDE.md` (standing rules:
   the 8 principles, commit style, hexagonal + money lint rules).
1. Create remote & push:
   `gh repo create {{GITHUB_USERNAME}}/{{REPO_NAME}} --public --source=. --remote=origin --push`
   (no `gh` -> print exact manual steps; never invent credentials).
1. Enable Actions. The README's CI/coverage/CodeQL badge URLs are built from the exact
   `{{GITHUB_USERNAME}}/{{REPO_NAME}}` of the repo just created (never a hand-typed variant),
   so they resolve against the real `origin`. Tag `v0.1.0` when Phase 9 is green.

-----

## 5. Subagent Roster & Phases

Each: **Mission / Scope / DoD.** Orchestrator verifies DoD before continuing.

### Phase 0 - `repo-scaffolder`

- **Mission:** Tree, git, tooling, MIT license, CLAUDE.md, empty README/PROGRESS,
  `Refunds.sln` with project refs (Api->Core,Infra; Infra->Core; Tests->all), Next.js
  (TS + Jest + RTL + Playwright). Add NetArchTest-based Architecture test project.
- **DoD:** `dotnet build` + `npm test` run clean (zero tests OK); first commit pushed.

### Phase 1 - `domain-modeller` (Core, pure)

- **Mission:** All models in Section 3; the **interfaces Core owns**; the
  `Money`/`Currency` value types (minor units, fraction digits, arithmetic that throws
  on currency mismatch); `RefundState` enum + legal-transition table; `IClock` for
  testable time.
- **DoD:** Core compiles with **only BCL** deps; Architecture tests prove no SDK
  using-directives and no float/decimal money fields exist.

### Phase 2 - `tdd-core-validator` (strict TDD)

- **Mission:** `RefundValidator` + `RefundAmountCalculator` test-first. Cover **every**
  case in Section 6A & 6B. One test fixture per refund mode. `PaymentBuilder` /
  `OrderBuilder` test data builders.
- **DoD:** Each listed edge case is a named test; Core coverage >= 95%; red->green
  history visible in commits.

### Phase 3 - `tdd-core-saga` (strict TDD)

- **Mission:** `RefundStateMachine` + `RefundSaga` orchestration logic, test-first,
  with all collaborators mocked. Cover Section 6C (concurrency/idempotency) and 6F
  (workflow/resume) at the *logic* level - illegal transitions throw, indeterminate
  never re-submits, replay returns existing record, audit entry written per transition.
- **DoD:** Every 6C & 6F case is a named test; illegal-transition matrix fully covered.

### Phase 4 - `adyen-integrator` (Infrastructure)

- **Mission:** `AdyenPaymentGateway : IPaymentGateway`, `AdyenHmacValidator`. Send
  **Idempotency-Key** header. Classify responses into `Success | PermanentFailure | Retryable | Indeterminate` (Section 6D). Verify webhook HMAC before *any* processing.
  Circuit breaker + bounded retry-with-backoff for retryable only.
- **Scope:** `Infrastructure/Adyen` + integration tests gated on sandbox creds
  (skipped in CI when absent) + **contract tests** against recorded Adyen fixtures.
- **DoD:** HMAC pass/fail tested; response->classification mapping tested incl.
  timeout/429/5xx/4xx; **the Checkout API version, endpoint path, and HMAC scheme are
  verified against current Adyen docs with the URL cited in code comments - not recalled
  from memory.**

### Phase 5 - `commercetools-integrator` (Infrastructure)

- **Mission:** `CommercetoolsRepository : ICommerceRepository` - fetch Order+Payment,
  add **pending** refund transaction storing mode/lines/shipping in **custom fields**,
  transition transaction state on webhook, expose per-line refunded quantity &
  shipping-refunded flag for the calculator. **409 optimistic-concurrency**:
  refetch->reapply->capped backoff. `IRefundStore`/`IIdempotencyStore`/`IAuditLog`
  on Azure Table or Cosmos with **atomic** reserve (ETag/insert-or-fail, not
  check-then-write).
- **DoD:** 409 retry tested (conflict then success); atomic idempotency reserve tested
  under simulated concurrent callers; **commercetools .NET SDK package name + the
  AddTransaction/custom-field shape verified against docs, URL cited in code.**

### Phase 6 - `durable-orchestration-engineer` (the host)

- **Mission:** Wire the saga to **Durable Functions**: `CreateRefundFunction` (HTTP,
  auth + rate-limit + idempotency, starts orchestration), `RefundOrchestrator`
  (durable, drives the state machine, awaits external event from webhook with a
  **timeout** -> reconciliation), `AdyenWebhookFunction` (verify HMAC -> dedupe on
  `pspReference+eventCode` -> raise external event -> always return `[accepted]` 200),
  `ReconciliationTimerFunction` (sweeps `AwaitingWebhook`/`Reconciling`/`Indeterminate`,
  pulls gateway status, resolves), `GetRefundStatusFunction`, `HealthFunction`
  (readiness incl. dependency pings). DI via `FunctionsApplication` builder. Domain
  error -> HTTP map (422 validation, 403 authz, 409 conflict, 429 rate-limit,
  502 gateway-indeterminate). Poison-message handling -> dead-letter after N attempts.
- **Scope:** `Refunds.Api` + `Tests/Functions`.
- **DoD:** Function tests assert status mapping, HMAC-before-processing, webhook
  dedupe, orchestration timeout->reconciliation, replay safety; `local.settings.json.example`
  provided; `func start` runs locally.

### Phase 7 - `frontend-engineer`

- **Mission:** `RefundComposer` (mode toggle Item-only/Shipping-only/Full order,
  line selector, live amount summary from server-computed refundable), submit disabled
  while `Pending`/in-flight, optimistic-lock-aware (re-fetch on 409), surfaces server
  validation verbatim, generates + sends a **correlation ID**. `ops/` page lists
  stuck/failed/reconciling refunds with retry-status (read-only; no client-side money
  math is authoritative). `money.ts` mirrors minor-units rule.
- **Scope:** `frontend/`. RTL component tests + a Playwright happy-path + one
  failure-path E2E, **written first**.
- **DoD:** `npm test` + `npm run build` green; client guard blocks over-refund but
  server remains source of truth; E2E covers submit->pending->succeeded and a rejected case.

### Phase 8 - `security-and-observability-engineer`

- **Mission:** Implement `IAuthorizationPolicy` (role + per-refund amount cap +
  large-refund approval threshold), endpoint rate-limiting, request validation/
  sanitisation, secret loading via Key Vault references (no secrets in code/env files),
  structured logging with correlation ID propagation, metrics (success rate,
  time-to-settle, stuck count, DLQ depth), alert definitions, and a **redaction layer**
  guaranteeing no PAN/PII in logs. Author `docs/threat-model.md`.
- **Scope:** cross-cutting in `Infrastructure/Telemetry` + `Core/Abstractions` + Api.
- **DoD:** Tests prove unauthorized/over-cap refunds are rejected; a log-redaction test
  proves card/PII fields never serialise; correlation ID asserted end-to-end in a
  Functions test.

### Phase 9 - `ci-docs-release`

- **Mission:** `backend-ci.yml` (restore/build/test + coverage gate + Architecture
  tests + format check), `frontend-ci.yml` (install/lint/typecheck/test/build/Playwright),
  `codeql.yml`. Every workflow also declares a `workflow_dispatch` trigger so its status
  badge can be seeded on demand — a `paths:`-filtered workflow may not run on the initial
  push (if that push's tip commit doesn't touch its filtered paths), leaving the badge with
  no status. Write `docs/architecture.md` (with Mermaid saga + sequence diagrams),
  `docs/runbook.md` (how to handle a stuck refund, a DLQ message, a secret rotation),
  ADRs (durable workflow vs sync, isolated worker, hexagonal, idempotency-first
  ordering, money-as-minor-units, reconciliation strategy), and a portfolio README
  (pitch, diagram, badges, local-run, the failure-handling story, the doc-verification note).
  README badge URLs are built from the exact `{{GITHUB_USERNAME}}/{{REPO_NAME}}` (matching
  the real `origin`, exact spelling + case) and each badge links to its Actions page.
- **DoD:** All workflows pass on clean checkout; coverage gate enforced; **each workflow has
  ≥1 completed run on `main` and its `badge.svg` resolves (HTTP 200) showing a real status**
  — seed via `workflow_dispatch` if a path filter skipped it on the first push; README
  renders well; tag `v0.1.0`.

-----

## 6. The Complete Edge-Case & Failure Catalogue (each -> >=1 named test)

### 6A. Validation & business rules - Phase 2

1. Amount > (captured - refunded) -> `ExceedsRefundable`.
1. Currency mismatch request vs payment -> `CurrencyMismatch`.
1. Zero or negative amount -> `InvalidAmount`.
1. Payment authorized but not captured -> `NotCaptured`.
1. Order already fully refunded (refundable == 0) -> `NothingToRefund`.
1. `ShippingOnly` with free shipping (0) -> `NothingToRefund`.
1. `ShippingOnly` when shipping already refunded -> `ShippingAlreadyRefunded`.
1. `ItemOnly` qty exceeds line remaining (incl. prior partials) -> `QuantityExceedsLine`.
1. `ItemOnly` line id not on order -> `LineItemNotFound`.
1. `ItemOnly` multi-line where one line invalid -> whole request rejected, 0 refunded (atomic).
1. `ItemOnly` never includes shipping even if it would fit captured.
1. `FullOrder` after partial refunds -> refunds only remainder (items + shipping).

### 6B. Money & data integrity - Phase 2

1. Partial refund summing across multiple capture transactions.
1. Zero-decimal currency (JPY) - no implicit x100.
1. Three items at 33-unit gross on a 100-unit line -> sums to 99, never silently “rounds up”.
1. Mixed-currency order -> rejected.
1. Per-line refunded-quantity history correctly reduces future refundable.

### 6C. Concurrency & idempotency - Phase 3 (logic) + Phase 5 (store)

1. Same idempotency key twice -> second returns first record, no second gateway call.
1. Two concurrent callers, same key -> exactly one wins the atomic reserve.
1. Double-click double-submit -> single refund.
1. commercetools 409 version conflict -> refetch/reapply/backoff succeeds.
1. Two operators refunding same order concurrently -> no over-refund (server arbitrates).

### 6D. Gateway (Adyen) failures - Phase 4

1. Timeout / connection reset (unknown) -> `Indeterminate`, parked, never re-submitted.
1. 5xx -> `Retryable`, bounded backoff, then park.
1. 429 rate-limit -> honour backoff.
1. 4xx permanent (e.g. payment too old) -> `PermanentFailure`, saga -> `Failed`.
1. Adyen idempotency replay -> original result returned, no duplicate refund.
1. Refund exceeds gateway’s captured balance -> `PermanentFailure`.
1. Circuit open (gateway down) -> fail fast, saga parks for reconciliation.

### 6E. Webhook failures - Phase 4 + Phase 6

1. Invalid/forged HMAC -> rejected before any processing.
1. Duplicate webhook (`pspReference+eventCode`) -> idempotent no-op.
1. Out-of-order (success then late failure, or vice versa) -> state machine ignores
   illegal backward transition.
1. Webhook for unknown refund -> upsert/park, never assume record exists.
1. Malformed payload -> 200 `[accepted]` (so Adyen stops retrying) but logged + parked.
1. Replayed stale webhook -> no effect on terminal state.
1. Webhook never arrives -> reconciliation resolves it.

### 6F. Workflow, infra & operations - Phase 3 + Phase 6

1. Crash after reserve, before gateway call -> resume re-validates, safe to proceed.
1. Crash after gateway call, before persisting result -> reconciliation determines truth.
1. Poison message -> dead-letter after N attempts, alert raised.
1. Reconciliation finds gateway succeeded but local says pending -> converge to success.
1. Reconciliation finds gateway has no record -> converge to failed/cancelled.
1. Orchestration timeout waiting for webhook -> transition to `Reconciling`.
1. Clock skew on signature/timestamp -> tolerance window; `IClock` makes it testable.

### 6G. Security, authz & audit - Phase 8

1. Caller lacks refund permission -> 403, nothing happens.
1. Refund above caller’s amount cap -> rejected pending approval.
1. Large refund over approval threshold -> requires second authoriser.
1. Endpoint rate-limit exceeded -> 429.
1. Audit log records who/what/when/amount/mode/correlation-id for every transition,
   immutable.
1. Log redaction: PAN/PII/full PSP payloads never serialise to logs.
1. Malicious/oversized input -> validated/rejected, no injection.

-----

## 7. Kickoff

1. Print your execution plan + subagent dispatch order.
1. Create `PROGRESS.md` with all 10 phases unchecked and a link to Section 6 counts.
1. Dispatch `repo-scaffolder` (Phase 0).
1. After each phase: run tests, update `PROGRESS.md`, commit, report DoD result,
   then continue. Do not skip the failure-case tests - they are the point of this build.