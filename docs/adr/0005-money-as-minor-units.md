# ADR-0005 — Money as integer minor units + explicit currency

**Status:** Accepted

## Context
Floating-point money causes rounding drift — unacceptable when moving real money. Currencies
also differ in fraction digits (USD 2, JPY 0, BHD 3), so blind `×100` is wrong.

## Decision
Represent all amounts as a `Money` value type = integer **minor units** + an explicit
`Currency` (ISO-4217 code + fraction digits). Arithmetic throws on currency mismatch; there is
no implicit conversion and **no floating-point representation anywhere** in the domain. A
reflection-based Architecture test fails the build if any Core member is `float`/`double`/`decimal`.

## Consequences
- Exact arithmetic: three units at 33 sum to 99, never silently rounded to 100.
- Zero-decimal currencies (JPY) carry their fraction digits — no implicit scaling.
- Persistence/serialization use a custom converter so Money stays integer across the wire and
  Core stays free of serialization attributes.
