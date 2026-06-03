# ADR-0002 — .NET isolated worker for Azure Functions

**Status:** Accepted

## Context
We target .NET 10 and want full control over dependency injection, middleware, and .NET
versioning, plus a clean hexagonal composition root.

## Decision
Use the **.NET isolated worker** model (`FunctionsApplication` builder,
`Microsoft.Azure.Functions.Worker.Extensions.DurableTask`) rather than the in-process model.

## Consequences
- Independent .NET versioning and standard `IServiceCollection` DI for wiring Core ↔ Infrastructure.
- Isolated-worker Durable APIs (`TaskOrchestrationContext`, `DurableTaskClient`) differ from
  in-process — verified against current docs.
- The host process is separate from the Functions host (a minor runtime cost).
