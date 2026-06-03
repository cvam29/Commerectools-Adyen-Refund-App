// Refunds.Api — the Azure Functions isolated-worker host.
//
// Phase 0 placeholder: this is currently a minimal console entry point so the solution
// builds and references resolve (Api -> Core, Infrastructure). In Phase 6
// (durable-orchestration-engineer) this is converted into the isolated-worker Functions
// host using the FunctionsApplication builder, wiring DI and the HTTP/Durable/Timer
// triggers (CreateRefund, RefundOrchestrator, AdyenWebhook, ReconciliationTimer,
// GetRefundStatus, Health).
System.Console.WriteLine("Refunds.Api host placeholder — Functions host wired in Phase 6.");
