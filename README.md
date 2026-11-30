# OrderFlow: Enterprise Logging with .NET Source Generation

**A hands-on tutorial for compile-time (source-generated) logging in .NET, and the techniques that make it work in
enterprise applications.**

`.NET 10` · `C# (latest)` · `Microsoft.Extensions.Logging 11.0.0` · `57 documented events` · `13 tutorial modules`

OrderFlow is a small but realistic order-fulfilment pipeline whose real purpose is to **generate logging
situations**: success, validation failure, retries, a declined payment, a failed compensation and a tripped
circuit breaker. Every concept in the documentation is anchored in code you can run, read and break.

---

## Table of contents

1. [Overview](#1-overview)
2. [What you will learn](#2-what-you-will-learn)
3. [Who this is for](#3-who-this-is-for)
4. [Quick start](#4-quick-start)
5. [How the tutorial is organised](#5-how-the-tutorial-is-organised)
6. [The application at a glance](#6-the-application-at-a-glance)
7. [Key concepts in five snippets](#7-key-concepts-in-five-snippets)
8. [Capability matrix](#8-capability-matrix)
9. [Event id map](#9-event-id-map)
10. [Configuration summary](#10-configuration-summary)
11. [Project structure](#11-project-structure)
12. [Verification status and findings](#12-verification-status-and-findings)
13. [Troubleshooting](#13-troubleshooting)
14. [Maintaining the documentation](#14-maintaining-the-documentation)
15. [References](#15-references)
16. [Status and licence](#16-status-and-licence)

---

## 1. Overview

.NET can generate your logging code at compile time. You write a body-less `partial` method and an attribute;
the compiler writes the rest: a cached delegate, a level guard, strongly typed arguments, no boxing and no
per-call template parsing **[R1][R2]**.

```csharp
[LoggerMessage(
    EventId = LogEvents.Payment.PaymentApproved,
    EventName = nameof(PaymentApproved),
    Level = LogLevel.Information,
    Message = "Payment approved for order {OrderId}: auth {AuthorizationCode}, {Amount:F2} {Currency}, captured {Captured}, attempts {Attempts}")]
public static partial void PaymentApproved(
    this ILogger logger, string orderId, string authorizationCode, decimal amount,
    string currency, bool captured, int attempts);
```

Speed is the smaller benefit. The larger one is that **log statements become a contract the compiler
checks and operations can build on**: stable event ids and names, typed structured state, and
build-time diagnostics. This project shows how to turn that into an enterprise practice.

**The sample application**

| | |
| --- | --- |
| Domain | Order fulfilment: validate, reserve stock, authorize payment, dispatch |
| Input | Seven built-in orders, each deliberately driving a different path |
| Output | About 250 structured log records and an end-of-run audit of its own event ids |
| Size | 28 source files, roughly 2,650 lines of C# |
| Determinism | A seeded random source and injected faults: the same run produces the same event sequences |

---

## 2. What you will learn

By the end of the tutorial you will be able to:

- Explain why classic `LogInformation(...)` calls cost more, and read the code the generator produces.
- Use every `[LoggerMessage]` feature: four method shapes, templates, format specifiers, dynamic levels, exceptions and generics.
- Design an **event id registry** with ranges, names and governance rules, and understand a compiler gap
  that lets duplicate ids through, with a tested fix.
- Produce **structured, correlated** logs: typed state, scopes, trace ids and a correlation id.
- Control volume with **filtering, sampling and buffering**, and predict which rule wins.
- Write a custom `ILoggerProvider` and use it to audit your own logging contract.
- **Test** log output with `FakeLogger`, including a registry contract test that can fail.
- Apply standards, security rules, a migration playbook and a review checklist.
- Reason about hosting the same logging in **Azure Functions** with **New Relic**.

---

## 3. Who this is for

| Reader | Best starting point |
| --- | --- |
| Developer new to structured logging | [01 Fundamentals](docs/01-fundamentals.md) |
| Developer writing log methods daily | [03 LoggerMessage reference](docs/03-loggermessage-reference.md) |
| Tech lead or architect | [04 Event IDs](docs/04-event-ids-and-naming.md) and [09 Enterprise guidelines](docs/09-enterprise-guidelines.md) |
| SRE or platform engineer | [07 Configuration](docs/07-configuration-filtering-sampling.md) and [11 Azure Functions and New Relic](docs/11-azure-functions-and-new-relic.md) |
| QA or test engineer | [10 Testing log output](docs/10-testing-log-output.md) |

**Prerequisites:** working knowledge of C#, dependency injection and the .NET Generic Host. No prior
experience with source generators is needed.

---

## 4. Quick start

**Requirements.** A .NET SDK that can build `net10.0`. The project was built and verified with SDK `11.0.100`; other
SDKs were not tested.

```bash
dotnet build
```

```bash
dotnet run --project src/OrderFlow
```

```bash
dotnet run --project src/OrderFlow -- --formatter json
```

A normal run exits with code `0`, processes the seven orders, and ends with an audit report such as:

```text
Event id audit: 54 distinct ids, 245 records, 8 declared ids never emitted
Event id audit complete: 67 trace, 93 debug, 57 information, 19 warning, 5 error, 4 critical
```

**Useful options** (full list in [02 Getting started](docs/02-getting-started.md#4-command-line-options)):

| Option | Effect |
| --- | --- |
| `--formatter simple\|json` | Console format |
| `--batch N` | Process the first `N` of the seven orders |
| `--level L` | Minimum level for this application's categories on the console |
| `--seed N` | Seed for the simulated latency |

**In Visual Studio**, pick a profile from the debug-target dropdown instead of typing arguments;
[src/OrderFlow/Properties/launchSettings.json](src/OrderFlow/Properties/launchSettings.json) ships eleven (plain, JSON, one order,
each log level, no audit report, every option as arguments, every option as environment variables). See
[02 - section 4.1](docs/02-getting-started.md#41-visual-studio-launch-profiles). From the command line:
`dotnet run --project src/OrderFlow --launch-profile "OrderFlow (json)"`.

**In VS Code**, press F5 and pick a configuration: [.vscode/launch.json](.vscode/launch.json) has the same
eleven, plus one that reuses a `launchSettings.json` profile, and [.vscode/tasks.json](.vscode/tasks.json)
supplies the `build` pre-launch task. The C# Dev Kit also reads `launchSettings.json` directly. See
[02 - section 4.2](docs/02-getting-started.md#42-vs-code-launch-configurations).

**To read the code the generator wrote:** just build. `src/OrderFlow/OrderFlow.csproj` sets
`EmitCompilerGeneratedFiles=true` and `CompilerGeneratedFilesOutputPath=obj/generated`, so every build
writes `obj/generated/Microsoft.Extensions.Logging.Generators/.../LoggerMessage.g.cs`
([02 - section 6](docs/02-getting-started.md#6-inspecting-the-generated-code)).

---

## 5. How the tutorial is organised

Start at the [documentation hub](docs/README.md), or follow the modules in order.

| # | Module | Level | Core idea |
| ---: | --- | --- | --- |
| 01 | [Fundamentals](docs/01-fundamentals.md) | Foundation | What the generator emits and how it compares with the alternatives |
| 02 | [Getting started](docs/02-getting-started.md) | Foundation | Build, run, read the output, change behaviour |
| 03 | [LoggerMessage reference](docs/03-loggermessage-reference.md) | Intermediate | Every option, shape and compiler diagnostic |
| 04 | [Event IDs and naming](docs/04-event-ids-and-naming.md) | Intermediate | Registry, ranges, names, governance, a known gap |
| 05 | [Architecture and walkthrough](docs/05-architecture-and-walkthrough.md) | Intermediate | The pipeline and the seven scenarios, event by event |
| 06 | [Structured logging and scopes](docs/06-structured-logging-and-scopes.md) | Intermediate | State, scopes, correlation, personal data |
| 07 | [Configuration, filtering, sampling](docs/07-configuration-filtering-sampling.md) | Advanced | The filter algorithm and volume control |
| 08 | [Observability and audit](docs/08-observability-and-audit.md) | Advanced | A custom provider and the audit report |
| 09 | [Enterprise guidelines](docs/09-enterprise-guidelines.md) | Advanced | Standards, performance, security, operations, checklists |
| 10 | [Testing log output](docs/10-testing-log-output.md) | Advanced | `FakeLogger`, **TUnit**, and the registry contract test |
| 11 | [Azure Functions and New Relic](docs/11-azure-functions-and-new-relic.md) | Advanced | Hosting and vendor delivery |
| 12 | [Troubleshooting and FAQ](docs/12-troubleshooting-and-faq.md) | Reference | Real problems and their fixes |
| 13 | [References](docs/13-references.md) | Reference | The numbered sources cited throughout |
| | [Event catalog](docs/reference/event-catalog.md) | Reference | All 57 events: id, name, level, method, template |

Each module ends with exercises that you can complete in this repository.

---

## 6. The application at a glance

```mermaid
flowchart LR
    P["Program.cs<br/>host + logging pipeline"] --> W["OrderFlowWorker"]
    W --> OP["OrderProcessor"]
    OP --> V["Validate"]
    OP --> I["Reserve"]
    OP --> PG["Authorize"]
    OP --> S["Dispatch"]
    V -. "IntakeLog" .-> LF["ILogger"]
    I -. "InventoryLog" .-> LF
    PG -. "PaymentLog" .-> LF
    S -. "ShippingLog" .-> LF
    OP -. "PipelineLog" .-> LF
    LF --> C["Console<br/>simple or JSON"]
    LF --> A["EventIdAudit provider"]
    A --> R["End-of-run audit report"]
```

### 6.1 The seven scenarios

| Order | Scenario | Outcome | Distinctive events |
| --- | --- | --- | --- |
| `ORD-1001` | Clean path | `Completed` | `2000` `3002` `4003` `5003` `6002` |
| `ORD-1002` | Five rule violations | `Rejected` | `2003` x5, `2004` |
| `ORD-1003` | Insufficient stock | `Backordered` | `3003` `3004` `6004` |
| `ORD-1004` | Two timeouts, then approved | `Completed` | `4002` x2, `4006` x2 |
| `ORD-1005` | Voucher balance too low | `PaymentDeclined` | `4004` `3005` |
| `ORD-1006` | High value; carrier fails; compensation fails | `Failed` | `2007` `6006` `3006` `6005` |
| `ORD-1007` | Gateway down | `Failed` | `4007` (two exceptions in one record) |

The batch summary of a run is `2 completed, 1 rejected, 1 backordered, 1 declined, 2 failed`. The full event
sequence of each order is in [05 - section 4](docs/05-architecture-and-walkthrough.md#4-scenario-walkthrough).

---

## 7. Key concepts in five snippets

**1. A log method is a declaration.** The compiler writes the implementation
([01](docs/01-fundamentals.md)).

```csharp
[LoggerMessage(EventId = LogEvents.Inventory.StockLookupStarted, EventName = nameof(StockLookupStarted),
    Level = LogLevel.Debug, Message = "Stock lookup started for order {OrderId} across {SkuCount} skus in warehouse {Warehouse}")]
public partial void StockLookupStarted(string orderId, int skuCount, string warehouse);
```

**2. Event ids live in one registry** ([04](docs/04-event-ids-and-naming.md)).

```csharp
public static class Payment
{
    public const int PaymentApproved = 4003;
    public const int PaymentDeclined = 4004;
    public const int CircuitBreakerOpened = 4007;
}
```

**3. The level can be the caller's decision** ([03](docs/03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)).

```csharp
[LoggerMessage(EventId = LogEvents.Payment.AuthorizationAttemptCompleted,
    EventName = nameof(AuthorizationAttemptCompleted),
    Message = "Authorization attempt {Attempt}/{MaxAttempts} for order {OrderId} returned {Outcome} in {ElapsedMs} ms")]
public static partial void AuthorizationAttemptCompleted(
    this ILogger logger, LogLevel level, int attempt, int maxAttempts, string orderId, string outcome, long elapsedMs);
```

**4. Scopes carry context** ([06](docs/06-structured-logging-and-scopes.md)).

```csharp
using IDisposable? orderScope = logger.Order(order.OrderId, order.CustomerId, correlationId);
```

**5. The contract can be tested** ([10](docs/10-testing-log-output.md)).

```csharp
[Test]
public async Task ValidationSucceeded_WritesEvent2005AtInformation()
{
    FakeLogger logger = new();
    new IntakeLog(logger).ValidationSucceeded("ORD-1");

    FakeLogRecord record = logger.Collector.LatestRecord;
    await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.ValidationSucceeded);
    await Assert.That(record.Level).IsEqualTo(LogLevel.Information);
}
```

The examples use [TUnit](https://tunit.dev), the test framework this project's documentation standardises on.

---

## 8. Capability matrix

Where each technique is demonstrated in code and explained in the documentation.

| Technique | Code | Documentation |
| --- | --- | --- |
| Static extension log methods | [AppLog](src/OrderFlow/Diagnostics/AppLog.cs), [PaymentLog](src/OrderFlow/Diagnostics/PaymentLog.cs) | [03 - section 2.1](docs/03-loggermessage-reference.md#21-static-extension-shape-1) |
| Instance methods using an `ILogger` field | [IntakeLog](src/OrderFlow/Diagnostics/IntakeLog.cs) | [03 - section 2.2](docs/03-loggermessage-reference.md#22-instance-with-a-field-shape-3) |
| Instance methods using a primary constructor | [InventoryLog](src/OrderFlow/Diagnostics/InventoryLog.cs) | [03 - section 2.3](docs/03-loggermessage-reference.md#23-instance-with-a-primary-constructor-shape-4) |
| Dynamic log level | `HighValueOrderFlagged`, `AuthorizationAttemptCompleted`, `OrderOutcomeRecorded` | [03 - section 5](docs/03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic) |
| Format and alignment specifiers | [PaymentLog](src/OrderFlow/Diagnostics/PaymentLog.cs), [AuditLog](src/OrderFlow/Diagnostics/AuditLog.cs) | [03 - section 4.2](docs/03-loggermessage-reference.md#42-format-specifiers-and-alignment) |
| Two exceptions in one record | `CircuitBreakerOpened`, `CompensationFailed` | [03 - section 3.1](docs/03-loggermessage-reference.md#31-two-exceptions-in-one-record) |
| Generics and the older-generator workaround | [PipelineLog](src/OrderFlow/Diagnostics/PipelineLog.cs) | [03 - section 7](docs/03-loggermessage-reference.md#7-generic-log-methods) |
| Event id registry and catalog check | [LogEvents](src/OrderFlow/Diagnostics/LogEvents.cs), [LogEventCatalog](src/OrderFlow/Diagnostics/LogEventCatalog.cs) | [04](docs/04-event-ids-and-naming.md) |
| `EventName = nameof(Method)` convention | Every `*Log.cs` | [04 - section 4](docs/04-event-ids-and-naming.md#4-event-names) |
| Structured scopes | [LogScopes](src/OrderFlow/Diagnostics/LogScopes.cs), [StructuredScope](src/OrderFlow/Diagnostics/StructuredScope.cs) | [06 - section 3](docs/06-structured-logging-and-scopes.md#3-scopes) |
| Trace correlation with `Activity` | [Telemetry](src/OrderFlow/Infrastructure/Telemetry.cs), [Program](src/OrderFlow/Program.cs) | [06 - section 4](docs/06-structured-logging-and-scopes.md#4-trace-correlation-with-activity) |
| Provider-specific filtering and aliases | [appsettings.json](src/OrderFlow/appsettings.json) | [07](docs/07-configuration-filtering-sampling.md) |
| Custom `ILoggerProvider` and audit | [LogEventAuditProvider](src/OrderFlow/Diagnostics/LogEventAuditProvider.cs), [Sink](src/OrderFlow/Diagnostics/LogEventAuditSink.cs), [Reporter](src/OrderFlow/Diagnostics/LogEventAuditReporter.cs) | [08](docs/08-observability-and-audit.md) |
| Level guard on expensive arguments | `OrderProcessor.CaptureSnapshot` | [09 - section 3](docs/09-enterprise-guidelines.md#3-performance) |
| Exit logging that survives exceptions | `OrderProcessor.StageTimer` | [05 - section 3.2](docs/05-architecture-and-walkthrough.md#32-the-stage-timer) |
| Safe shutdown logging | [Program.cs](src/OrderFlow/Program.cs) | [05 - section 5](docs/05-architecture-and-walkthrough.md#5-application-lifecycle) |
| Build-time enforcement | `TreatWarningsAsErrors` in [src/OrderFlow/OrderFlow.csproj](src/OrderFlow/OrderFlow.csproj) | [09 - section 1.2](docs/09-enterprise-guidelines.md#12-enforce-do-not-hope) |

---

## 9. Event id map

57 events in seven blocks. The full table, with names, levels, methods and templates, is the
[event catalog](docs/reference/event-catalog.md).

| Range | Subsystem | Events | Examples |
| --- | --- | ---: | --- |
| 1000-1099 | Lifecycle | 11 | `1000 AppStarting`, `1003 ApplicationReady`, `1009 UnhandledExceptionObserved` |
| 2000-2099 | Intake | 8 | `2000 OrderReceived`, `2003 ValidationIssueFound`, `2007 HighValueOrderFlagged` |
| 3000-3099 | Inventory | 8 | `3002 ReservationCreated`, `3003 InsufficientStock`, `3006 ReservationReleaseFailed` |
| 4000-4099 | Payment | 9 | `4001 AuthorizationAttemptCompleted`, `4004 PaymentDeclinedByIssuer`, `4007 CircuitBreakerOpened` |
| 5000-5099 | Shipping | 5 | `5001 CarrierSelected`, `5003 ShipmentDispatched` |
| 6000-6099 | Pipeline | 9 | `6002 OrderCompleted`, `6005 CompensationFailed`, `6006 UnexpectedPipelineError` |
| 9000-9099 | Audit | 7 | `9002 AuditRow`, `9005 EventIdCatalogVerified`, `9006 EventIdCatalogMismatch` |

---

## 10. Configuration summary

Settings come from `appsettings.json`, environment variables or the command line
([07](docs/07-configuration-filtering-sampling.md#1-configuration-sources)).

| Setting | Default | Meaning |
| --- | --- | --- |
| `OrderFlow:BatchSize` | `0` | Orders to process; `0` means all seven |
| `OrderFlow:Seed` | `20261121` | Seed for simulated latency |
| `OrderFlow:HighValueThreshold` | `5000` | Above this an order is flagged; above double it escalates to `Error` |
| `OrderFlow:MaxPaymentAttempts` | `3` | Attempts before the circuit breaker opens |
| `OrderFlow:Formatter` | `simple` | `simple` or `json` console output |
| `OrderFlow:EmitAuditReport` | `true` | Print the event id audit at the end |
| `OrderFlow:DelayBetweenOrdersMs` | `40` | Pacing, for readable output |
| `Logging:Console:LogLevel:OrderFlow` | `Trace` | Console level for this app's categories (what `--level` sets) |
| `Logging:EventIdAudit:LogLevel:Default` | `Trace` | The audit provider counts everything |

> **Remember:** a provider's own `Logging:<Provider>:LogLevel` section **replaces** the general
> `Logging:LogLevel` section for that provider. See [07 - section 3](docs/07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied).

---

## 11. Project structure

```text
LogMessage/
├── README.md                           this file
├── docs/                               the tutorial (13 modules + event catalog)
├── OrderFlow.slnx                      solution: src/OrderFlow + tests/OrderFlow.Tests
├── global.json                         pins the test runner to Microsoft.Testing.Platform
├── .vscode/                            launch.json (12 debug configurations), tasks.json, extensions.json
├── src/
│   └── OrderFlow/                      the application project
│       ├── OrderFlow.csproj            net10.0, TreatWarningsAsErrors, emits generated files to obj/generated
│       ├── Program.cs                  host, logging pipeline, DI, lifecycle hooks
│       ├── appsettings.json            levels, provider overrides, OrderFlow settings
│       ├── appsettings.Development.json
│       ├── Properties/launchSettings.json  11 Visual Studio launch profiles
│       ├── GlobalUsings.cs
│       ├── Diagnostics/                everything about logging itself
│       │   ├── LogEvents.cs            the event id registry (const ids)
│       │   ├── LogEventCatalog.cs      reflection over the registry, duplicate detection
│       │   ├── AppLog.cs  IntakeLog.cs  InventoryLog.cs  PaymentLog.cs
│       │   ├── ShippingLog.cs  PipelineLog.cs  AuditLog.cs        the [LoggerMessage] classes
│       │   ├── LogScopes.cs  StructuredScope.cs                   scope helpers
│       │   └── LogEventAuditProvider.cs  LogEventAuditSink.cs  LogEventAuditReporter.cs
│       ├── Services/                   OrderFlowWorker, OrderProcessor, OrderValidator,
│       │                               InventoryService, PaymentGateway, ShippingService, SampleOrders
│       ├── Models/                     Order.cs, Results.cs (immutable records)
│       └── Infrastructure/             OrderFlowOptions, JitterSource, Telemetry
└── tests/
    └── OrderFlow.Tests/                TUnit test project (unit, contract, DI, smoke)
```

---

## 12. Verification status and findings

### 12.1 What was verified, and how

| Claim | Evidence |
| --- | --- |
| Builds clean: 0 warnings, 0 errors, with `TreatWarningsAsErrors` | `dotnet build` on SDK `11.0.100` |
| Runs to completion with exit code `0` | `dotnet run --project src/OrderFlow` |
| Audit numbers reconcile: 57 declared - 8 never emitted + 5 framework ids = **54** distinct; 67+93+57+19+5+4 = **245** records | [08 - section 5](docs/08-observability-and-audit.md#5-reconciling-the-numbers) |
| The event catalog is complete and unique: 57 ids, 57 names | Generated from source by script |
| Each documented compiler diagnostic | Reproduced by compiling deliberately invalid methods ([03 - section 8](docs/03-loggermessage-reference.md#8-compiler-diagnostics)) |
| The TUnit examples compile and pass (17 tests); the contract tests fail when the contract is broken (a shared event id, a renamed method) | Run in a scratch solution, in both `dotnet test` and `dotnet run` modes, with deliberate mutations ([10](docs/10-testing-log-output.md)) |
| `CA1848` / `CA2254` at error severity: this project is clean, and a direct call fails the build | Built a copy of this project ([09 - section 1.2](docs/09-enterprise-guidelines.md#12-enforce-do-not-hope)) |
| Environment variables and the command line override logging and app settings | Observed ([07 - section 1](docs/07-configuration-filtering-sampling.md#1-configuration-sources)) |

### 12.2 What was **not** verified

- Hosting in **Azure Functions** and delivery to **New Relic**: module 11 is guidance from vendor
  documentation, with each statement sourced, and ends with a checklist to run in your environment.
- The **sampling** and **buffering** snippets in module 07 and the **redaction** description in module 06:
  taken from the documentation, not compiled here.

### 12.3 Findings made while writing the documentation

These surfaced because every claim was tested. They are recorded because they are useful to anyone
adopting the technique.

| Finding | Where |
| --- | --- |
| **The compiler does not stop duplicate event ids** with generator `11.0.15.3018`, although `SYSLIB1006` is documented; a registry test does | [04 - section 7](docs/04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id), [10 - section 5](docs/10-testing-log-output.md#5-test-3-the-registry-contract) |
| A provider's own configuration section **replaces** the general one: general `Logging:LogLevel` rules are ignored by the console once it has its own | [07 - section 3](docs/07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied) |
| Generic log methods are rejected by `Abstractions 10.0.0` (`SYSLIB1011`) but compile with `11.0.0` | [03 - section 7](docs/03-loggermessage-reference.md#7-generic-log-methods) |
| `nameof(Method)` couples the event **name** to the method name; a rename is a contract change | [04 - section 4.3](docs/04-event-ids-and-naming.md#43-the-trade-off-of-nameof) |
| Scopes end before `catch` blocks run, so error records must carry essential context as arguments | [06 - section 3.4](docs/06-structured-logging-and-scopes.md#34-a-trap-scopes-end-before-catch-blocks) |
| `host.RunAsync()` disposes the logging providers before shutdown logs can be written | [05 - section 5](docs/05-architecture-and-walkthrough.md#5-application-lifecycle) |

### 12.4 Two corrections to the code made during documentation

1. The `--level` command-line alias originally targeted the general `Logging:LogLevel:Default` key and had
   **no effect** (117 console records at every level, **Observed**). It now targets
   `Logging:Console:LogLevel:OrderFlow` ([Program.cs](src/OrderFlow/Program.cs)).
2. A comment in [LogEvents.cs](src/OrderFlow/Diagnostics/LogEvents.cs) claimed the compiler would warn about reused ids. It does
   not (finding above); the comment now says so and points to the fix.

---

## 13. Troubleshooting

The most common problems, each with a verified cause and fix, are in
[12 Troubleshooting and FAQ](docs/12-troubleshooting-and-faq.md). Three that catch most people:

- **A logging setting has no effect on the console.** The console's own section overrides the general one
  ([07 - section 3](docs/07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied)).
- **`ObjectDisposedException` when logging at shutdown.** Do not use `RunAsync` if you log after it returns
  ([05 - section 5](docs/05-architecture-and-walkthrough.md#5-application-lifecycle)).
- **Two methods share an event id and the build is green.** Expected; add the contract test
  ([10 - section 5](docs/10-testing-log-output.md#5-test-3-the-registry-contract)).

---

## 14. Maintaining the documentation

- **Code and docs change together.** A pull request that adds, renames or retires an event also updates
  [the event catalog](docs/reference/event-catalog.md).
- **Source markers.** Statements are tagged **[R#]** (cited), **Observed** (verified in code) or
  **Recommendation** (judgement). Keep the tags honest when you edit
  ([docs hub - section 4](docs/README.md#4-conventions-used-in-these-documents)).
- **Re-verify on upgrades.** Generator behaviour changed between `Abstractions 10.0.0` and `11.0.0`. After an
  upgrade, rebuild, run, and re-read [03 - section 8](docs/03-loggermessage-reference.md#8-compiler-diagnostics).
- **If code and documentation disagree, the code is right.** Fix the document in the same change.

---

## 15. References

The numbered sources used throughout are listed, with what each supports, in
[13 References](docs/13-references.md). The most important:

- Compile-time logging source generation: <https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/source-generation>
- High-performance logging in .NET: <https://learn.microsoft.com/en-us/dotnet/core/extensions/high-performance-logging>
- `LoggerMessageAttribute`: <https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loggermessageattribute>
- Logging in C# and .NET (configuration and filtering): <https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/overview>
- Source-generator diagnostics: <https://learn.microsoft.com/en-us/dotnet/fundamentals/syslib-diagnostics/source-generator-overview>
- Log sampling: <https://learn.microsoft.com/en-us/dotnet/core/extensions/log-sampling>

---

## 16. Status and licence

- **Status:** a teaching sample. The business logic is simulated; do not copy the `SimulationProfile`
  fault injection into a real domain model.
- **Licence:** this repository does not currently include a licence file. Add one before sharing or
  reusing the material outside your organisation.
- **Last verified:** 2026-11-22, .NET SDK `11.0.100`, target framework `net10.0`,
  `Microsoft.Extensions.*` `11.0.0`, logging generator `11.0.15.3018`.
