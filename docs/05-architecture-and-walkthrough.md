# 05 - Architecture and Walkthrough

[Documentation home](README.md) · Previous: [04 Event IDs and naming](04-event-ids-and-naming.md) · Next: [06 Structured logging and scopes](06-structured-logging-and-scopes.md)

How the sample application is put together, how one order flows through it, and exactly which events
each of the seven scenarios emits. Event sequences in this module were captured from a real run with
`--formatter json` and parsed by script.

---

## Table of contents

1. [Overview](#1-overview)
2. [Components](#2-components)
3. [The processing pipeline](#3-the-processing-pipeline)
4. [Scenario walkthrough](#4-scenario-walkthrough)
5. [Application lifecycle](#5-application-lifecycle)
6. [Cross-cutting design](#6-cross-cutting-design)
7. [Design decisions](#7-design-decisions)
8. [Extension points](#8-extension-points)
9. [Exercises](#9-exercises)

---

## 1. Overview

OrderFlow is a deliberately small order-fulfilment pipeline. The business logic is intentionally thin;
its purpose is to **generate realistic logging situations**: happy paths, validation failures,
retries, a declined payment, a failed compensation and a tripped circuit breaker.

```mermaid
flowchart LR
    P["Program.cs<br/>host and logging pipeline"] --> W["OrderFlowWorker<br/>BackgroundService"]
    W --> OP["OrderProcessor<br/>stage orchestration"]
    OP --> V["OrderValidator"]
    OP --> I["InventoryService"]
    OP --> PG["PaymentGateway"]
    OP --> S["ShippingService"]

    V -. "IntakeLog" .-> LF["ILogger / ILoggerFactory"]
    I -. "InventoryLog" .-> LF
    PG -. "PaymentLog" .-> LF
    S -. "ShippingLog" .-> LF
    OP -. "PipelineLog" .-> LF
    W -. "AppLog" .-> LF
    P -. "AppLog / AuditLog" .-> LF

    LF --> C["Console provider<br/>simple or JSON"]
    LF --> A["EventIdAudit provider"]
    A --> SK["LogEventAuditSink"]
    SK --> R["LogEventAuditReporter<br/>end-of-run report"]
```

Dotted edges are the generated log methods. Every record flows through one `ILoggerFactory` to two
providers: the console, and a custom provider that counts records per event id
([08](08-observability-and-audit.md)).

---

## 2. Components

| Component | Responsibility | Log class it uses | Logger category |
| --- | --- | --- | --- |
| [Program.cs](../src/OrderFlow/Program.cs) | Builds the host, configures providers, registers services, hooks lifecycle and fault events | `AppLog`, `AuditLog` | `OrderFlow.Bootstrap` |
| [OrderFlowWorker](../src/OrderFlow/Services/OrderFlowWorker.cs) | Runs the batch once, tallies outcomes, stops the host | `AppLog` | `OrderFlow.Services.OrderFlowWorker` |
| [OrderProcessor](../src/OrderFlow/Services/OrderProcessor.cs) | Runs one order through four stages, compensates on failure, records the outcome | `PipelineLog` | `OrderFlow.Services.OrderProcessor` |
| [OrderValidator](../src/OrderFlow/Services/OrderValidator.cs) | Six validation rules and the high-value flag | `IntakeLog` | `OrderFlow.Services.OrderValidator` |
| [InventoryService](../src/OrderFlow/Services/InventoryService.cs) | Warehouse routing, stock lookup, reservations, backorders, release | `InventoryLog` | `OrderFlow.Services.InventoryService` |
| [PaymentGateway](../src/OrderFlow/Services/PaymentGateway.cs) | Authorization with retry, backoff and a circuit breaker | `PaymentLog` | `OrderFlow.Services.PaymentGateway` |
| [ShippingService](../src/OrderFlow/Services/ShippingService.cs) | Address normalisation, carrier choice, label, dispatch | `ShippingLog` | `OrderFlow.Services.ShippingService` |
| [LogEventAuditReporter](../src/OrderFlow/Diagnostics/LogEventAuditReporter.cs) | Prints the audit report | `AuditLog` | `OrderFlow.Audit.EventIds` |

> **Note - a log class is a facade, not a category.** The category comes from the `ILogger` that is
> handed to the log class. `IntakeLog` records appear under `OrderFlow.Services.OrderValidator`, the
> owning service. That is what lets you filter by component with a rule like
> `OrderFlow.Services.PaymentGateway: Debug` ([07](07-configuration-filtering-sampling.md)).

**Data model.** [Order.cs](../src/OrderFlow/Models/Order.cs) and [Results.cs](../src/OrderFlow/Models/Results.cs) are immutable records
(`init` properties, positional records). Stage results (`ValidationResult`, `ReservationResult`,
`PaymentResult`, `ShipmentResult`, `OrderOutcome`) carry only what the next step needs.

---

## 3. The processing pipeline

```mermaid
sequenceDiagram
    participant W as OrderFlowWorker
    participant OP as OrderProcessor
    participant V as OrderValidator
    participant I as InventoryService
    participant PG as PaymentGateway
    participant S as ShippingService

    W->>OP: ProcessAsync(order)
    Note over OP: scope Order + Activity<br/>6007 snapshot (Trace)
    OP->>V: stage 1 validate
    V-->>OP: ValidationResult
    alt invalid
        OP-->>W: Rejected (6008 skipped, 6003 outcome)
    else valid
        OP->>I: stage 2 reserve
        I-->>OP: ReservationResult
        alt backordered
            OP-->>W: Backordered (6008, 6004, 6003)
        else reserved
            OP->>PG: stage 3 authorize
            PG-->>OP: PaymentResult
            alt declined or unavailable
                OP->>I: Release reservation (compensate)
                OP-->>W: PaymentDeclined or Failed
            else approved
                OP->>S: stage 4 dispatch
                S-->>OP: ShipmentResult
                OP-->>W: Completed (6002, 6003)
            end
        end
    end
```

### 3.1 Stages

| # | Stage | Success output | Failure behaviour |
| ---: | --- | --- | --- |
| 1 | `validate` | `ValidationResult` | Rejected; remaining three stages skipped |
| 2 | `reserve` | A reservation id | Insufficient stock creates a backorder; remaining two stages skipped |
| 3 | `authorize` | An authorization code | Declined or gateway unavailable: reservation released, order ends |
| 4 | `dispatch` | A tracking number | Exception: `UnexpectedPipelineError`, then compensation |

### 3.2 The stage timer

Each stage runs inside a small `using` object, `StageTimer`, in [OrderProcessor.cs](../src/OrderFlow/Services/OrderProcessor.cs).
Its constructor opens a `Stage` scope and logs `6000 StageEntered`; its `Dispose` logs `6001
StageCompleted` with the elapsed time and the stage's result, then closes the scope. A stage therefore
logs its exit **even when it throws**, which is why `6001` still appears before `6006
UnexpectedPipelineError` for order 1006.

### 3.3 Compensation

When payment fails, or an unexpected exception occurs after stock has been reserved, the processor
calls `InventoryService.Release`. A release can itself fail. That case is `6005 CompensationFailed`,
which carries **two exceptions**: the original failure as the record's exception and the compensation
error as a template argument ([03 - section 3.1](03-loggermessage-reference.md#31-two-exceptions-in-one-record)).

### 3.4 Terminal outcome and severity

Every order ends with exactly one `6003 OrderOutcomeRecorded`, written at a severity chosen from the
terminal status:

| Status | Level of `6003` |
| --- | --- |
| `Completed` | `Information` |
| `Rejected`, `Backordered` | `Warning` |
| `PaymentDeclined` | `Error` |
| `Failed` | `Critical` |

One event id, four severities: a good use of a dynamic level, and a clear summary line per order for
operators who read only the outcome.

---

## 4. Scenario walkthrough

The batch contains seven orders from [SampleOrders.cs](../src/OrderFlow/Services/SampleOrders.cs). Each carries a
`SimulationProfile` that injects its failure deterministically.

| Order | Scenario | Outcome |
| --- | --- | --- |
| `ORD-1001` | Clean path | `Completed` |
| `ORD-1002` | Five validation rule violations | `Rejected` |
| `ORD-1003` | Twelve units of a sku with three in stock | `Backordered` |
| `ORD-1004` | Two gateway timeouts, approved on the third attempt | `Completed` |
| `ORD-1005` | Voucher balance too low | `PaymentDeclined` |
| `ORD-1006` | High value, carrier API fails, compensating release also fails | `Failed` |
| `ORD-1007` | Gateway down on every attempt, circuit breaker opens | `Failed` |

### 4.1 Captured event sequences

The ids each order wrote, in order, with consecutive repeats compressed as `idxN`
(**Observed**, one real run; `--formatter json`):

| Order | Records | Event id sequence |
| --- | ---: | --- |
| `ORD-1001` | 38 | `6007 6000 2000 2001 2002x8 2005 2006 6001 6000 3007 3000 3001x2 3002 6001 6000 4008 4000 4005 4001 4003 6001 6000 5000 5001 5002 5003 5004 6001 6002 6003` |
| `ORD-1002` | 20 | `6007 6000 2000 2001 2002x6 2003x5 2004 2006 6001 6008 6003` |
| `ORD-1003` | 23 | `6007 6000 2000 2001 2002x6 2005 2006 6001 6000 3007 3000 3001 3003 3004 6001 6008 6004 6003` |
| `ORD-1004` | 43 | `6007 6000 2000 2001 2002x6 2005 2006 6001 6000 3007 3000 3001 3002 6001 6000 4008 4000 4005 4002 4001 4006 4005 4002 4001 4006 4005 4001 4003 6001 6000 5000 5001 5002 5003 5004 6001 6002 6003` |
| `ORD-1005` | 29 | `6007 6000 2000 2001 2002x6 2005 2006 6001 6000 3007 3000 3001 3002 6001 6000 4008 4000 4005 4001 4004 6001 6008 3005 6003` |
| `ORD-1006` | 36 | `6007 6000 2000 2001 2002x6 2005 2007 2006 6001 6000 3007 3000 3001 3002 6001 6000 4008 4000 4005 4001 4003 6001 6000 5000 5001 6001 6006 3007 3006 6005 6003` |
| `ORD-1007` | 38 | `6007 6000 2000 2001 2002x6 2005 2006 6001 6000 3007 3000 3001 3002 6001 6000 4008 4000 4005 4002 4001 4006 4005 4002 4001 4006 4005 4002 4001 4007 6001 6008 3005 6003` |

Use the [event catalog](reference/event-catalog.md) to decode any number.

### 4.2 Reading `ORD-1001` line by line

The happy path, annotated:

| Ids | Meaning |
| --- | --- |
| `6007` | Order snapshot (Trace) before any stage |
| `6000` | Stage 1 `validate` entered |
| `2000` `2001` | Order received; validation started against ruleset `intake-v3` |
| `2002x8` | Eight per-field checks (two lines contribute two checks each) |
| `2005` `2006` | Validation succeeded; validation completed with timing |
| `6001` | Stage 1 completed |
| `6000` `3007` `3000` `3001x2` `3002` `6001` | Stage 2: route to warehouse, start lookup, two sku levels, reservation created |
| `6000` `4008` `4000` `4005` `4001` `4003` `6001` | Stage 3: idempotency key, authorization started, latency probe, attempt completed, payment approved |
| `6000` `5000` `5001` `5002` `5003` `5004` `6001` | Stage 4: address, carrier, label, dispatched, delivery estimate |
| `6002` `6003` | Order completed; outcome recorded |

### 4.3 Reading the failure paths

- **`ORD-1002`** has five `2003` issues, then `2004 OrderRejectedByValidation`. There is no `2005`, and
  `6008 StagesSkipped` explains why the next three stages never ran.
- **`ORD-1003`** hits `3003 InsufficientStock` then `3004 BackorderCreated`, then `6008`, then
  `6004 PipelineAborted`, then the outcome.
- **`ORD-1004`** shows retry in action: `4002 4001 4006` repeated twice, then success. The three `4001`
  records are written at `Information`, `Warning` and `Information`: the same id at different severities
  ([03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)).
- **`ORD-1005`** ends payment with `4004 PaymentDeclinedByIssuer`, then `6008`, then `3005
  ReservationReleased`: a successful compensation.
- **`ORD-1006`** shows the worst case. `2007 HighValueOrderFlagged` appears between `2005` and `2006`
  (at `Error`, since the total is more than twice the threshold). The shipping stage throws after `5001`;
  `6001` is still written by the stage timer's `Dispose`, then `6006 UnexpectedPipelineError`, then
  the compensation logs `3007` (routing, evaluated while building the failure message) and `3006
  ReservationReleaseFailed`, then `6005 CompensationFailed`, then the outcome.
- **`ORD-1007`** exhausts three attempts (`4002 4001 4006` twice, then `4002 4001`), opens the circuit with
  `4007 CircuitBreakerOpened` (`Critical`), skips dispatch and releases the reservation (`3005`).

---

## 5. Application lifecycle

[Program.cs](../src/OrderFlow/Program.cs) logs the lifecycle with the `AppLog` events `1000` to `1010`.

**Startup order (Observed):**

```text
1000 AppStarting             version, runtime, OS, process id, environment
1001 ConfigurationResolved   batch size, formatter, thresholds, seed
9000 AuditSinkInitialized    tracking N registered event ids
1002 LoggingPipelineConfigured   providers, minimum level, scopes, activity tracking
9005 EventIdCatalogVerified  57 ids across 7 subsystems, with per-range counts
     (host starts)
1003 ApplicationReady        startup duration in ms
1004 BatchStarting           (in the batch scope)
```

`1003` and `1004` are written from different threads and can appear in either order.

**Shutdown order:** `1005 BatchCompleted` (with the outcome tally) → `1006 ApplicationStopping` → host
stops → `1007 ApplicationStopped` → the audit report (`9001`...`9004`).

**Fault hooks.** `1008 ShutdownSignalReceived` is written on Ctrl+C, `1009 UnhandledExceptionObserved`
from `AppDomain.UnhandledException`, and `1010 UnobservedTaskException` from
`TaskScheduler.UnobservedTaskException`. They only fire on genuine events, so a clean run lists them as
"never emitted" in the audit report ([08](08-observability-and-audit.md)).

> **Warning - `RunAsync` disposes the host.** The usual `await host.RunAsync()` disposes the host in a
> `finally` block, which tears down the logging providers before the shutdown records and the audit
> report could be written. **Observed:** the first version of this sample failed with
> `ObjectDisposedException` for that reason. [Program.cs](../src/OrderFlow/Program.cs) therefore calls
> `StartAsync` and `WaitForShutdownAsync` and lets the `using` declaration dispose the host afterwards.

---

## 6. Cross-cutting design

| Concern | Technique | Where |
| --- | --- | --- |
| Correlation | `Activity` per order; `ActivityTrackingOptions` adds `TraceId`, `SpanId`, `ParentId` to every scope | [Telemetry.cs](../src/OrderFlow/Infrastructure/Telemetry.cs), [Program.cs](../src/OrderFlow/Program.cs) |
| Ambient context | Scopes for batch, order, stage and gateway attempt with structured state | [LogScopes.cs](../src/OrderFlow/Diagnostics/LogScopes.cs), [StructuredScope.cs](../src/OrderFlow/Diagnostics/StructuredScope.cs) |
| Cheap diagnostics | `IsEnabled(Trace)` guard before building the snapshot payload | `OrderProcessor.CaptureSnapshot` |
| Exit logging | `StageTimer` is `IDisposable` so completion is logged even on exceptions | `OrderProcessor.StageTimer` |
| One summary per order | `6003` at a severity derived from the outcome | `OrderProcessor.Record` |
| Reproducibility | Seeded `Random`, deterministic fault injection | [JitterSource.cs](../src/OrderFlow/Infrastructure/JitterSource.cs), `SimulationProfile` |
| Safe data | Cards are masked before they reach a log; no email address is ever logged | `Order.MaskedCard`; [06](06-structured-logging-and-scopes.md) |
| Configuration safety | Options validated with data annotations on start | [OrderFlowOptions.cs](../src/OrderFlow/Infrastructure/OrderFlowOptions.cs), `ValidateOnStart` |

> **Note** - `SimulationProfile` on `Order` exists only to make the demo reproducible. It is not a
> pattern to copy into a real domain model.

---

## 7. Design decisions

| # | Decision | Rationale | Trade-off |
| ---: | --- | --- | --- |
| D1 | Event ids are `const` fields in one registry | Compile-time constant requirement; one place to review ([04](04-event-ids-and-naming.md)) | The registry and the log methods must be kept in step by discipline and a test |
| D2 | `EventName = nameof(Method)` everywhere | Readable, compiler-checked, explicit | A method rename changes the event name ([04 - section 4.3](04-event-ids-and-naming.md#43-the-trade-off-of-nameof)) |
| D3 | One log class per component, named after the subsystem | Keeps all messages for a component together and reviewable | More classes than a single `Log` class |
| D4 | Four method shapes in one project | Teaching: lets you compare them | A production codebase should pick one |
| D5 | A custom audit provider alongside the console | Lets the app verify its own logging, and demonstrates `ILoggerProvider` ([08](08-observability-and-audit.md)) | Extra code that a production system would replace with real telemetry |
| D6 | `TreatWarningsAsErrors` | Every `SYSLIB1xxx` diagnostic breaks the build | Occasional friction when upgrading the SDK or generator |
| D7 | Deterministic simulation | Identical event sequences on every run make the tutorial verifiable | The "business" is artificial |
| D8 | `StartAsync` + `WaitForShutdownAsync` instead of `RunAsync` | Keeps providers alive for shutdown logs and the audit report | A little more code than the template |

---

## 8. Extension points

- **Add a stage.** Add a method that wraps its work in `StageTimer.Start(...)`, add a name to the `Stages`
  array, and give it a log class and an id range. The stage scope, entry and exit records come for free.
- **Add a provider.** Register another `ILoggerProvider` in `Program.cs`; every generated method
  reaches it with no change to call sites.
- **Replace the simulation.** Swap the services for real implementations; keep the log classes and the
  registry as they are.
- **Move to another host.** See [11 Azure Functions and New Relic](11-azure-functions-and-new-relic.md)
  for what changes and what does not.

---

## 9. Exercises

> **Exercise 1 - trace by id.** Run `dotnet run --project src/OrderFlow -- --formatter json`. For `ORD-1006`, find the record
> for `6006` and read its `Exception` and its `Scopes`. Notice that the scope chain contains the batch
> and order scopes but **no `Stage` scope**: the stage timer disposed it as the exception propagated,
> before the `catch` block ran. That is why `UnexpectedPipelineError` carries `{Stage}` as an explicit
> argument. What does that teach you about relying on scopes for information you need in an error record?

> **Exercise 2 - predict the sequence.** Add a new sample order whose payment is declined *and* whose
> compensation throws. Before running, write down the expected id sequence from the table in
> section 4.1, then compare.

> **Exercise 3 - add a stage.** Add a `fraud-check` stage between `reserve` and `authorize`. Which
> existing records appear for it without writing any new log method? Which new ids do you need?

> **Exercise 4 - the disposal trap.** Change `Program.cs` back to `await host.RunAsync()` in a scratch
> copy. Run it and read the failure.

Next: [06 - Structured logging and scopes](06-structured-logging-and-scopes.md)
