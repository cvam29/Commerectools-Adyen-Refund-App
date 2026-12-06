# CLAUDE.md — Standing Rules for the Refund Platform

This is a **money-movement system**. "Mostly works" is a failure. Correctness under
partial failure is the primary requirement; features are secondary. Every contributor
(human or agent) obeys the rules below. They override convenience.

## The 8 Non-Negotiable Principles

1. **TDD, always.** Red → Green → Refactor. No production line exists without a failing
   test that demanded it. Commit at every green bar.
2. **A refund is a durable, resumable workflow — never a single in-request call.** The
   refund intent is persisted as a state machine *before* any external call. Any crash
   must be recoverable by replaying state, with zero risk of double refund.
3. **The gateway is the source of truth for money; our state is eventually consistent
   with it.** Indeterminate outcomes are parked for reconciliation, never auto-retried.
4. **Money is integer minor units + explicit currency. Floats are banned.** A build/lint
   rule fails if `decimal`/`double`/`float` is used for a money amount. Use `Money`.
5. **Hexagonal boundary is sacred.** `Refunds.Core` references no SDK, no Azure, no
   Adyen, no commercetools — only interfaces it defines. An Architecture test enforces this.
6. **Idempotency end to end.** Every externally-triggered action is idempotent and safe
   to replay.
7. **Security & auditability are features, not afterthoughts.** Every refund is
   authorised, rate-limited, and recorded in an immutable audit log. No PII/PAN in logs.
8. **Observable by default.** One correlation ID flows frontend → API → gateway →
   webhook → reconciliation. Structured logs, metrics, health checks.

## Architecture (Hexagonal / Ports & Adapters)

```
Refunds.Core            pure domain — owns the interfaces (ports). Zero SDK refs.
Refunds.Infrastructure  adapters — Adyen, commercetools, Azure storage, telemetry.
Refunds.Api             host — HTTP + Durable + Timer triggers. Wires DI.
Refunds.Tests           Unit / Integration / Functions / Contract / Architecture.
```

- Dependencies point **inward**: `Api → Core, Infrastructure`; `Infrastructure → Core`;
  Core depends on nothing but the BCL.
- Architecture tests (NetArchTest) fail CI if Core gains an SDK/`Azure.*`/`Adyen.*`/
  `commercetools.*` reference, or if a money amount is stored as a floating type.

## Money Rule (enforced)

- All amounts are `Money` = integer minor units + ISO-4217 `Currency`.
- Arithmetic throws on currency mismatch. No implicit conversion. No floats.
- Zero-decimal currencies (e.g. JPY) carry fraction-digits metadata — never `×100`.
- Forbidden in domain/money code: `decimal`, `double`, `float` fields/properties for
  amounts. An Architecture test asserts this.

## Refund Saga (state machine)

```
Requested → Validated → SubmittedToGateway → AwaitingWebhook ─┬─→ Succeeded
   │            │               │                 │           ├─→ Failed
   │            │               │                 └─(timeout)──→ Reconciling → Succeeded/Failed
   └─→ Rejected └─→ Rejected    └─→ Indeterminate → Reconciling
```

- Transitions are **forward-only**, persisted, and appended to the audit log.
- `Indeterminate` (timeout/5xx, unknown result) → **never** re-submit → `Reconciling`.
- `AwaitingWebhook` past threshold → `Reconciling` (pull status from gateway).
- Terminal states (`Succeeded`, `Failed`, `Rejected`) are immutable.
- Re-entry with the same idempotency key returns the current record, never re-runs.

## Commit & Branch Style

- **Conventional Commits**: `feat:`, `fix:`, `test:`, `refactor:`, `docs:`, `chore:`,
  `ci:`, `build:`. Scope optional, e.g. `feat(core): add Money value type`.
- Commit at **every green bar**. Small, atomic commits; tests included in the same commit
  as the code they cover.
- Trunk-based: short-lived `feat/phase-N-*` branches → PR → CI green → squash-merge.
  No direct pushes to `main` once a remote exists.

## Definition of Done (per phase)

A phase is done only when its DoD in `docs/SETUP-PROMPT.md` / `docs/PROGRESS.md` is met: tests green,
coverage gates satisfied, Architecture tests passing, and changes committed.

## Doc Verification Rule

External API shapes (Adyen Checkout version/endpoint/HMAC scheme; commercetools SDK
package + transaction/custom-field shape) are **verified against current official docs**
and the source URL is cited in a code comment — never recalled from memory.

## No Secrets in Repo

No credentials in code or committed env files. `local.settings.json` is gitignored;
`local.settings.json.example` documents the keys. Production secrets load via Key Vault
references.
