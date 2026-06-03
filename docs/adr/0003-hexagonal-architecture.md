# ADR-0003 — Hexagonal architecture & a sacred Core boundary

**Status:** Accepted

## Context
A money-movement system must be exhaustively testable and resistant to coupling its business
rules to vendor SDKs (Adyen, commercetools) or infrastructure (Azure).

## Decision
Adopt **hexagonal (ports & adapters)**. `Refunds.Core` is pure: it owns the domain and the
interfaces (ports) and references nothing but the BCL. Adapters live in
`Refunds.Infrastructure`; the host (`Refunds.Api`) composes them. An **Architecture test**
(NetArchTest + reflection) fails the build if Core gains an SDK/outer-layer reference.

## Consequences
- The validator, calculator, state machine, and saga are unit-tested with zero external deps
  (Core line coverage ≥ 95%).
- Adapters are swappable (e.g. Azure Table → Cosmos) without touching the domain.
- A little extra indirection (DTO mapping at the boundary) — a worthwhile trade for the isolation.
