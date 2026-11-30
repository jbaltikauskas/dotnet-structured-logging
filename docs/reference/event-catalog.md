# Event Catalog

> **Generated reference.** This catalog was produced by parsing `Diagnostics/LogEvents.cs` and every
> `[LoggerMessage]` attribute in `Diagnostics/*Log.cs` on 2026-11-22. It is a snapshot: when you add,
> rename or retire an event, regenerate it or edit it in the same pull request. The authoritative
> runtime view is the end-of-run audit report described in [08 - Observability and Audit](../08-observability-and-audit.md).

[Documentation home](../README.md) · [Event ID strategy](../04-event-ids-and-naming.md)

## Table of contents

1. [Summary](#1-summary)
2. [Reading this catalog](#2-reading-this-catalog)
3. [1000-1099 - Lifecycle](#3-1000-1099---lifecycle)
4. [2000-2099 - Intake](#4-2000-2099---intake)
5. [3000-3099 - Inventory](#5-3000-3099---inventory)
6. [4000-4099 - Payment](#6-4000-4099---payment)
7. [5000-5099 - Shipping](#7-5000-5099---shipping)
8. [6000-6099 - Pipeline](#8-6000-6099---pipeline)
9. [9000-9099 - Audit](#9-9000-9099---audit)

## 1. Summary

The application declares **57** event ids across **7** subsystems. Every id and every
event name is unique (57 unique ids, 57 unique names).

| Subsystem | Range | Declared | Purpose |
| --- | --- | ---: | --- |
| Lifecycle | 1000-1099 | 11 | Application and host lifecycle |
| Intake | 2000-2099 | 8 | Order intake and validation |
| Inventory | 3000-3099 | 8 | Inventory and reservations |
| Payment | 4000-4099 | 9 | Payment authorization |
| Shipping | 5000-5099 | 5 | Shipping and fulfilment |
| Pipeline | 6000-6099 | 9 | Pipeline orchestration |
| Audit | 9000-9099 | 7 | Self-diagnostics and audit |
| **Total** | | **57** | |

Declared severity of each event (the level written in the attribute):

| Level | Events |
| --- | ---: |
| Trace | 5 |
| Debug | 14 |
| Information | 21 |
| Warning | 7 |
| Error | 4 |
| Critical | 3 |
| Dynamic (caller chooses per call) | 3 |

## 2. Reading this catalog

- **ID** is the numeric `EventId.Id` that every logging provider receives and that dashboards, alerts and sampling rules key on.
- **Event name** is the `EventId.Name`. By convention it equals the log method's name (`EventName = nameof(Method)`).
  Two events deliberately use a more specific name than their registry constant; they are marked with a dagger (†).
- **Level** is the severity declared in the attribute. `dynamic` means the attribute omits `Level` and the caller supplies it
  as a `LogLevel` argument, so the same id can be written at different severities.
- **Method** is `LogClass.Method`, the strongly typed entry point used at call sites.
- **Template** is the message template; each `{Placeholder}` becomes a named property in the structured state.

## 3. 1000-1099 - Lifecycle

Application and host lifecycle. 11 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 1000 | `AppStarting` | Information | `AppLog.AppStarting` | `OrderFlow {Version} starting on {Runtime} / {Os} (pid {ProcessId}, env {Environment})` |
| 1001 | `ConfigurationResolved` | Debug | `AppLog.ConfigurationResolved` | `Configuration resolved: batchSize={BatchSize}, formatter={Formatter}, highValueThreshold={HighValueThreshold:F2}, maxPaymentAttempts={MaxPaymentAttempts}, seed={Seed}` |
| 1002 | `LoggingPipelineConfigured` | Debug | `AppLog.LoggingPipelineConfigured` | `Logging pipeline configured: providers=[{Providers}], minimumLevel={MinimumLevel}, scopes={ScopesEnabled}, activityTracking={ActivityTracking}, registeredEventIds={RegisteredEventIds}` |
| 1003 | `ApplicationReady` | Information | `AppLog.ApplicationReady` | `Application ready after {StartupMs} ms` |
| 1004 | `BatchStarting` | Information | `AppLog.BatchStarting` | `Processing batch {BatchId} with {OrderCount} orders` |
| 1005 | `BatchCompleted` | Information | `AppLog.BatchCompleted` | `Batch {BatchId} completed in {ElapsedMs} ms: {Completed} completed, {Rejected} rejected, {Backordered} backordered, {Declined} declined, {Failed} failed` |
| 1006 | `ApplicationStopping` | Information | `AppLog.ApplicationStopping` | `Application stopping (reason {Reason})` |
| 1007 | `ApplicationStopped` | Information | `AppLog.ApplicationStopped` | `Application stopped with exit code {ExitCode} after {UptimeMs} ms` |
| 1008 | `ShutdownSignalReceived` | Warning | `AppLog.ShutdownSignalReceived` | `Shutdown signal {Signal} received; cancelling in-flight work` |
| 1009 | `UnhandledExceptionObserved` | Critical | `AppLog.UnhandledExceptionObserved` | `Unhandled exception observed in {Source}; terminating={IsTerminating}` |
| 1010 | `UnobservedTaskException` | Error | `AppLog.UnobservedTaskException` | `Unobserved task exception was retrieved and marked observed` |

## 4. 2000-2099 - Intake

Order intake and validation. 8 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 2000 | `OrderReceived` | Information | `IntakeLog.OrderReceived` | `Order {OrderId} received from customer {CustomerId}: {LineCount} lines, total {Total:F2} {Currency}, payment {PaymentMethod}` |
| 2001 | `ValidationStarted` | Debug | `IntakeLog.ValidationStarted` | `Validation started for order {OrderId} against ruleset {RuleSet} ({RuleCount} rules)` |
| 2002 | `FieldChecked` | Trace | `IntakeLog.FieldChecked` | `Rule {Rule} checked field {Field} of order {OrderId}: {Verdict}` |
| 2003 | `ValidationIssueFound` | Warning | `IntakeLog.ValidationIssueFound` | `Validation issue {Code} on order {OrderId}, field {Field}: {Detail}` |
| 2004 | `OrderRejectedByValidation` † | Warning | `IntakeLog.OrderRejected` | `Order {OrderId} rejected with {IssueCount} issues: {Codes}` |
| 2005 | `ValidationSucceeded` | Information | `IntakeLog.ValidationSucceeded` | `Order {OrderId} passed validation` |
| 2006 | `ValidationCompleted` | Debug | `IntakeLog.ValidationCompleted` | `Validation of order {OrderId} completed in {ElapsedMs} ms ({RulesEvaluated} rules evaluated, {IssueCount} issues)` |
| 2007 | `HighValueOrderFlagged` | dynamic | `IntakeLog.HighValueOrderFlagged` | `Order {OrderId} flagged as high value: {Total:F2} {Currency} exceeds the {Threshold:F2} review threshold` |

## 5. 3000-3099 - Inventory

Inventory and reservations. 8 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 3000 | `StockLookupStarted` | Debug | `InventoryLog.StockLookupStarted` | `Stock lookup started for order {OrderId} across {SkuCount} skus in warehouse {Warehouse}` |
| 3001 | `StockLevelResolved` | Trace | `InventoryLog.StockLevelResolved` | `Sku {Sku} in {Warehouse}: onHand={OnHand}, reserved={Reserved}, available={Available}, requested={Requested}` |
| 3002 | `ReservationCreated` | Information | `InventoryLog.ReservationCreated` | `Reservation {ReservationId} created for order {OrderId}: {UnitCount} units across {SkuCount} skus, expires {ExpiresAt:O}` |
| 3003 | `InsufficientStock` | Warning | `InventoryLog.InsufficientStock` | `Insufficient stock for sku {Sku} on order {OrderId}: requested {Requested}, available {Available}, short {Shortfall}` |
| 3004 | `BackorderCreated` | Information | `InventoryLog.BackorderCreated` | `Backorder {BackorderId} created for order {OrderId}: sku {Sku} x{Quantity}, expected restock {RestockOn:yyyy-MM-dd}` |
| 3005 | `ReservationReleased` | Information | `InventoryLog.ReservationReleased` | `Reservation {ReservationId} released for order {OrderId} (reason {Reason}, {UnitCount} units returned to stock)` |
| 3006 | `ReservationReleaseFailed` | Error | `InventoryLog.ReservationReleaseFailed` | `Failed to release reservation {ReservationId} for order {OrderId}; stock may be stranded` |
| 3007 | `WarehouseRoutingDecided` | Debug | `InventoryLog.WarehouseRoutingDecided` | `Routing order {OrderId} to warehouse {Warehouse} (region {Region}, distance {DistanceKm:F1} km)` |

## 6. 4000-4099 - Payment

Payment authorization. 9 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 4000 | `AuthorizationStarted` | Information | `PaymentLog.AuthorizationStarted` | `Authorizing {Amount:F2} {Currency} for order {OrderId} via {Gateway} (card {MaskedCard}, risk {RiskScore:P1})` |
| 4001 | `AuthorizationAttemptCompleted` | dynamic | `PaymentLog.AuthorizationAttemptCompleted` | `Authorization attempt {Attempt}/{MaxAttempts} for order {OrderId} returned {Outcome} in {ElapsedMs} ms` |
| 4002 | `TransientGatewayFailure` | Warning | `PaymentLog.TransientGatewayFailure` | `Transient gateway failure on attempt {Attempt} for order {OrderId} (gateway {Gateway}, http {StatusCode})` |
| 4003 | `PaymentApproved` | Information | `PaymentLog.PaymentApproved` | `Payment approved for order {OrderId}: auth {AuthorizationCode}, {Amount:F2} {Currency}, captured {Captured}, attempts {Attempts}` |
| 4004 | `PaymentDeclinedByIssuer` † | Error | `PaymentLog.PaymentDeclined` | `Payment declined for order {OrderId}: code {DeclineCode}, reason {Reason}, retryable {IsRetryable}` |
| 4005 | `GatewayLatencyProbe` | Trace | `PaymentLog.GatewayLatencyProbe` | `Gateway {Gateway} latency probe {Probe}: {Seconds:E} s (p99 budget {BudgetSeconds:E} s)` |
| 4006 | `RetryScheduled` | Information | `PaymentLog.RetryScheduled` | `Retry {Attempt} for order {OrderId} scheduled in {DelayMs} ms (backoff {Strategy}, jitter {JitterMs} ms)` |
| 4007 | `CircuitBreakerOpened` | Critical | `PaymentLog.CircuitBreakerOpened` | `Circuit breaker opened for gateway {Gateway} after {Failures} consecutive failures; order {OrderId} abandoned. Fallback gateway also failed: {FallbackError}` |
| 4008 | `IdempotencyKeyIssued` | Debug | `PaymentLog.IdempotencyKeyIssued` | `Idempotency key {IdempotencyKey} issued for order {OrderId} (ttl {TtlSeconds}s)` |

## 7. 5000-5099 - Shipping

Shipping and fulfilment. 5 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 5000 | `AddressNormalized` | Debug | `ShippingLog.AddressNormalized` | `Address for order {OrderId} normalized to {City}, {Province} {PostalCode} ({Country}) with confidence {Confidence:P0}` |
| 5001 | `CarrierSelected` | Debug | `ShippingLog.CarrierSelected` | `Carrier {Carrier} selected for order {OrderId}: service {Service}, quote {Quote:F2} {Currency}, transit {TransitDays} days` |
| 5002 | `LabelGenerated` | Debug | `ShippingLog.LabelGenerated` | `Label {LabelId} generated for order {OrderId}: {Format}, {SizeBytes} bytes, weight {WeightKg:F2} kg` |
| 5003 | `ShipmentDispatched` | Information | `ShippingLog.ShipmentDispatched` | `Order {OrderId} dispatched to {City}, {Province} via {Carrier}: tracking {TrackingNumber}` |
| 5004 | `DeliveryEstimated` | Information | `ShippingLog.DeliveryEstimated` | `Delivery for order {OrderId} estimated {EstimatedDelivery:yyyy-MM-dd HH:mm} ({TransitDays} days, SLA met {SlaMet})` |

## 8. 6000-6099 - Pipeline

Pipeline orchestration. 9 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 6000 | `StageEntered` | Debug | `PipelineLog.StageEntered` | `-> stage {Stage} ({StageIndex}/{StageCount}) entered for order {OrderId}` |
| 6001 | `StageCompleted` | Debug | `PipelineLog.StageCompleted` | `<- stage {Stage} completed for order {OrderId} in {ElapsedMs} ms with {Result}` |
| 6002 | `OrderCompleted` | Information | `PipelineLog.OrderCompleted` | `Order {OrderId} completed: status {Status}, total {Total:F2} {Currency}, tracking {TrackingNumber}, {ElapsedMs} ms` |
| 6003 | `OrderOutcomeRecorded` | dynamic | `PipelineLog.OrderOutcomeRecorded` | `Outcome for order {OrderId}: {Status} - {Summary} ({ElapsedMs} ms)` |
| 6004 | `PipelineAborted` | Warning | `PipelineLog.PipelineAborted` | `Pipeline aborted for order {OrderId} at stage {Stage}: {Reason}` |
| 6005 | `CompensationFailed` | Error | `PipelineLog.CompensationFailed` | `Compensation for order {OrderId} at stage {Stage} failed; manual intervention required. Compensation error: {CompensationError}` |
| 6006 | `UnexpectedPipelineError` | Critical | `PipelineLog.UnexpectedPipelineError` | `Unexpected error in stage {Stage} for order {OrderId}; pipeline integrity for batch {BatchId} is in doubt` |
| 6007 | `SnapshotCaptured` | Trace | `PipelineLog.SnapshotCapturedCore` | `Snapshot of {TypeName} for order {OrderId}: {Snapshot}` |
| 6008 | `StagesSkipped` | Debug | `PipelineLog.StagesSkipped` | `Skipping {SkippedCount} remaining stages for order {OrderId} after {Stage}: {Reason}` |

## 9. 9000-9099 - Audit

Self-diagnostics and audit. 7 events.

| ID | Event name | Level | Method | Template |
| ---: | --- | --- | --- | --- |
| 9000 | `AuditSinkInitialized` | Debug | `AuditLog.AuditSinkInitialized` | `Event id audit sink initialized; tracking {RegisteredEventIds} registered event ids` |
| 9001 | `AuditReportStarted` | Information | `AuditLog.AuditReportStarted` | `Event id audit: {DistinctEventIds} distinct ids, {TotalRecords} records, {UnusedEventIds} declared ids never emitted` |
| 9002 | `AuditRow` | Information | `AuditLog.AuditRow` | `  {EmittedEventId,5} {EventName,-32} {Subsystem,-10} {Level,-11} {Count,5}  {Category}` |
| 9003 | `TimingProbe` | Trace | `AuditLog.TimingProbe` | `Timing probe {Probe}: {Seconds:E} s` |
| 9004 | `AuditReportCompleted` | Information | `AuditLog.AuditReportCompleted` | `Event id audit complete: {Trace} trace, {Debug} debug, {Information} information, {Warning} warning, {Error} error, {Critical} critical` |
| 9005 | `EventIdCatalogVerified` | Information | `AuditLog.EventIdCatalogVerified` | `Event id catalog verified: {EventIdCount} ids across {SubsystemCount} subsystems, ranges {Ranges}` |
| 9006 | `EventIdCatalogMismatch` | Warning | `AuditLog.EventIdCatalogMismatch` | `Event id {EventId} was emitted by category {Category} but is not declared in LogEvents` |

† Event name differs from the registry constant on purpose: 
`2004` is `OrderRejectedByValidation` (constant `OrderRejected`); `4004` is `PaymentDeclinedByIssuer` (constant `PaymentDeclined`).

---

Back to [documentation home](../README.md).
