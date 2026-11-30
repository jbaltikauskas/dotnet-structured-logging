# 08 - Observability and Audit

[Documentation home](README.md) · Previous: [07 Configuration, filtering and sampling](07-configuration-filtering-sampling.md) · Next: [09 Enterprise guidelines](09-enterprise-guidelines.md)

This module explains the project's custom `ILoggerProvider`, which counts every record by event id, and
the **audit report** it produces when the run ends. It doubles as a worked example of writing a
provider and a way to check that your logging contract matches what the application really emits.

---

## Table of contents

1. [Purpose](#1-purpose)
2. [Anatomy](#2-anatomy)
3. [What is counted, and what is not](#3-what-is-counted-and-what-is-not)
4. [Reading the report](#4-reading-the-report)
5. [Reconciling the numbers](#5-reconciling-the-numbers)
6. [When the report runs](#6-when-the-report-runs)
7. [Limitations](#7-limitations)
8. [Using the idea in practice](#8-using-the-idea-in-practice)
9. [Writing your own provider](#9-writing-your-own-provider)
10. [Exercises](#10-exercises)

---

## 1. Purpose

A registry of event ids ([04](04-event-ids-and-naming.md)) states what the application *can* log. The
audit answers a different question: **what did it actually log?**

| Question | Answered by |
| --- | --- |
| Does every declared event ever fire? | Declared ids listed as "never emitted" |
| Does anything log an id that is not in the registry? | The `9006 EventIdCatalogMismatch` warning |
| Which severities does each event use? | One row per id and level |
| How noisy is each component? | Counts per category |
| Do the level totals look sane? | The summary line |

> **Note** - This is a teaching and verification tool, not production telemetry. In production you want
> metrics and a log backend; the audit shows how a provider receives and classifies records, and is
> useful as a smoke test.

---

## 2. Anatomy

Three small classes in [Diagnostics/](../src/OrderFlow/Diagnostics/), wired together in [Program.cs](../src/OrderFlow/Program.cs).

```mermaid
flowchart LR
    LF["ILoggerFactory"] --> PR["LogEventAuditProvider<br/>alias EventIdAudit"]
    PR --> AL["AuditingLogger<br/>one per category"]
    AL -->|"Record(category, level, eventId)"| SK["LogEventAuditSink<br/>ConcurrentDictionary"]
    SK --> RP["LogEventAuditReporter<br/>Report()"]
    RP -. "AuditLog events 9001..9006" .-> LF
```

### 2.1 The provider

[LogEventAuditProvider.cs](../src/OrderFlow/Diagnostics/LogEventAuditProvider.cs) is a minimal `ILoggerProvider`. It
creates one lightweight logger per category, and each logger forwards every record to the sink:

```csharp
[ProviderAlias("EventIdAudit")]
public sealed class LogEventAuditProvider(LogEventAuditSink sink) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new AuditingLogger(categoryName, sink);

    public void Dispose() { }

    private sealed class AuditingLogger(string category, LogEventAuditSink sink) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel is not LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
            => sink.Record(category, logLevel, eventId);
    }
}
```

Points worth noticing:

- `[ProviderAlias("EventIdAudit")]` lets the provider have its own configuration section
  (`Logging:EventIdAudit:LogLevel`) **[R4]**, which is why it can be at `Trace` while the console is quieter
  ([07 - section 4](07-configuration-filtering-sampling.md#4-this-projects-configuration-explained)).
- `Log` **never calls `formatter`**. Building the message string is the expensive part of a log record, and
  the audit needs only the id, level and category, so it skips it entirely.
- `BeginScope` returns a do-nothing scope: this provider is not interested in context.
- `IsEnabled` is true for everything except `None`; the level decision is left to the filter rules.

### 2.2 The sink

[LogEventAuditSink.cs](../src/OrderFlow/Diagnostics/LogEventAuditSink.cs) is a thread-safe counter. Its key identifies
a kind of record:

```csharp
public readonly record struct LogEventKey(int EventId, string EventName, LogLevel Level, string Category);

_counts.AddOrUpdate(key, 1L, static (_, current) => current + 1L);
```

A `readonly record struct` gives value equality for free, so the same id, name, level and category always
land in the same slot. `ConcurrentDictionary.AddOrUpdate` makes the counting safe across threads.

The event name comes from the record (`eventId.Name`); if a framework record has an id but no name,
the sink falls back to the registry, and then to `(unnamed)`.

### 2.3 The reporter

[LogEventAuditReporter.cs](../src/OrderFlow/Diagnostics/LogEventAuditReporter.cs) reads a snapshot from the sink and
writes the report using the `AuditLog` messages `9001` to `9006`. It logs under the category
`OrderFlow.Audit.EventIds`, which the sink deliberately ignores (next section).

### 2.4 Registration

```csharp
LogEventAuditSink auditSink = new();

builder.Logging.ClearProviders();
// ... AddSimpleConsole or AddJsonConsole ...
builder.Logging.AddProvider(new LogEventAuditProvider(auditSink));

builder.Services.AddSingleton(auditSink);
builder.Services.AddSingleton<LogEventAuditReporter>();
```

The sink is created first so that the same instance is shared by the provider and by the reporter.

---

## 3. What is counted, and what is not

| Rule | Implementation | Why |
| --- | --- | --- |
| Every record that reaches the provider is counted | `AuditingLogger.Log` | Completeness: the provider sits at `Trace` |
| Records from categories starting `OrderFlow.Audit` are **not** counted | `IgnoredCategoryPrefix` in the sink | The report writes log records; without this exclusion the report would count itself and inflate its own totals |
| Framework records **are** counted | No filter on `Microsoft.*` | You see everything the pipeline carried |
| A mismatch (`9006`) is raised only for categories starting `OrderFlow` | `UnregisteredEventIds` | Framework ids (`Starting`, `Started`, ...) are not this application's to register |

Consequences you will see in the report:

- The ids `9001`, `9002`, `9003`, `9004` and `9006` are always shown as **`(not counted)`**, because the
  reporter writes them under the ignored category.
- The framework's own ids appear as ordinary rows with no subsystem (`-`).

---

## 4. Reading the report

The report is a series of `9002 AuditRow` records between a header (`9001`) and a footer (`9004`).
**Observed**, header and footer of a full run:

```text
Event id audit: 54 distinct ids, 245 records, 8 declared ids never emitted
...rows...
Event id audit complete: 67 trace, 93 debug, 57 information, 19 warning, 5 error, 4 critical
```

Each row is aligned by the template `{EmittedEventId,5} {EventName,-32} {Subsystem,-10} {Level,-11} {Count,5}  {Category}`
([03 - section 4.2](03-loggermessage-reference.md#42-format-specifiers-and-alignment)). **Observed** rows:

```text
   1000 AppStarting                      Lifecycle  Information     1  OrderFlow.Bootstrap
   2004 OrderRejectedByValidation        Intake     Warning         1  OrderFlow.Services.OrderValidator
   2007 HighValueOrderFlagged            Intake     Error           1  OrderFlow.Services.OrderValidator
   4001 AuthorizationAttemptCompleted    Payment    Information     5  OrderFlow.Services.PaymentGateway
   4001 AuthorizationAttemptCompleted    Payment    Warning         4  OrderFlow.Services.PaymentGateway
   4004 PaymentDeclinedByIssuer          Payment    Error           1  OrderFlow.Services.PaymentGateway
   4007 CircuitBreakerOpened             Payment    Critical        1  OrderFlow.Services.PaymentGateway
   6003 OrderOutcomeRecorded             Pipeline   Information     2  OrderFlow.Services.OrderProcessor
   6003 OrderOutcomeRecorded             Pipeline   Warning         2  OrderFlow.Services.OrderProcessor
   6003 OrderOutcomeRecorded             Pipeline   Error           1  OrderFlow.Services.OrderProcessor
   6003 OrderOutcomeRecorded             Pipeline   Critical        2  OrderFlow.Services.OrderProcessor
   6007 SnapshotCaptured                 Pipeline   Trace           7  OrderFlow.Services.OrderProcessor
   9005 EventIdCatalogVerified           Audit      Information     1  OrderFlow.Bootstrap
```

What the rows tell you:

- **One row per id, level and category.** `4001` has two rows because it was written at `Information`
  five times and `Warning` four times: the dynamic level in action
  ([03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)). `6003` has four rows
  for its four severities.
- **Subsystem** comes from the registry, so it is a check that the id lives where you expect.
- **Rows with no subsystem (`-`)** are ids the registry does not know.

After the counted rows come the declared ids that were not counted, **Observed**:

```text
   1008 ShutdownSignalReceived           Lifecycle  (not emitted)     0  -
   1009 UnhandledExceptionObserved       Lifecycle  (not emitted)     0  -
   1010 UnobservedTaskException          Lifecycle  (not emitted)     0  -
   9001 AuditReportStarted               Audit      (not counted)     0  -
   9002 AuditRow                         Audit      (not counted)     0  -
   9003 TimingProbe                      Audit      (not counted)     0  -
   9004 AuditReportCompleted             Audit      (not counted)     0  -
   9006 EventIdCatalogMismatch           Audit      (not counted)     0  -
```

The three `(not emitted)` rows are healthy: they are the fault and signal handlers, which fire only on
a real fault or Ctrl+C. Any *other* id in this section would be an event that is declared but never
reached, which is either dead code or a missing test scenario.

---

## 5. Reconciling the numbers

The header's numbers are not arbitrary; they follow from the registry and the run. This is a useful
exercise in trusting, and checking, your own tooling.

| Quantity | Value | Derivation |
| --- | ---: | --- |
| Declared ids | 57 | [Event catalog](reference/event-catalog.md) |
| Declared ids never emitted | 8 | 3 fault-only ids (`1008`, `1009`, `1010`) + 5 ids in the ignored audit category (`9001`, `9002`, `9003`, `9004`, `9006`) |
| Declared ids that fired | 49 | 57 - 8 |
| Framework ids also seen | 5 | Ids `0` (host lifetime) and `1`-`4` (`Starting`, `Started`, `Stopping`, `Stopped` on the host) |
| **Distinct ids reported** | **54** | 49 + 5 |
| Records by level | 245 | 67 + 93 + 57 + 19 + 5 + 4 |

> **Note** - Both audit-category and framework records follow the rules in section 3, which is why the
> reconciliation needs them. The `9000` and `9005` ids count as emitted because they are written by
> `Program.cs` under the `OrderFlow.Bootstrap` category, not the ignored one.

If your own run does not reconcile, something unexpected is logging.

---

## 6. When the report runs

```csharp
await host.StartAsync().ConfigureAwait(false);
await host.WaitForShutdownAsync().ConfigureAwait(false);

bootstrapLogger.ApplicationStopped(exitCode: 0, uptimeMs: ...);

if (bootstrapOptions.EmitAuditReport)
{
    host.Services.GetRequiredService<LogEventAuditReporter>().Report();
}
```

The report must run **after** the host has stopped, so that shutdown events (`1006`, `1007`) are
already counted, and **before** the host is disposed, so that the providers can still write it. That is
exactly the window `RunAsync` removes by disposing the host in its `finally`
([05 - section 5](05-architecture-and-walkthrough.md#5-application-lifecycle)).

The report goes through the **console provider**, so it is subject to the console level filter. With
`--level Warning` the counting still happens but the printing is filtered out
([07 - section 4](07-configuration-filtering-sampling.md#4-this-projects-configuration-explained)).

---

## 7. Limitations

| Limitation | Detail |
| --- | --- |
| In-memory only | Counters live in a dictionary; nothing is persisted |
| Not for production volume | Bounded by distinct (id, name, level, category) tuples, which is small here, but it is a diagnostic tool, not telemetry |
| Trusts the logged `EventId` | It reports what records *claim*; it cannot know whether two methods intended different events |
| Reuse of an id is visible, not blocked | Two methods sharing an id appear as two rows with the same id and different names. It does not fail the run. See [04 - section 7](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id) |
| "Unused" is judged by id | If two methods share an id and only one fires, the other is not reported as unused |
| Mismatch check is category-scoped | Only `OrderFlow*` categories are checked |
| One run, one scenario set | A declared id that needs a different input to fire shows as "never emitted" |

---

## 8. Using the idea in practice

**Recommendation.** The pattern generalises beyond a demo.

- **Smoke-test your logging contract in CI.** Run the application against a fixed scenario set and assert
  that the set of "never emitted" ids equals the expected set, and that there are no `9006` mismatches.
  A new event with no scenario, or an id logged from the wrong place, fails the build.
- **Use it to find dead events.** Ids that never fire across all your scenarios and in production are
  candidates for removal (retire, do not delete: [04 - section 8](04-event-ids-and-naming.md#8-governance-rules)).
- **Use real telemetry in production.** Count events as metrics in your observability platform. An
  event id is an ideal metric dimension because it has bounded cardinality.

---

## 9. Writing your own provider

**Recommendation.** If you write a production `ILoggerProvider`, follow these points. They are
engineering guidance; **[R5]** describes the provider model they build on.

| Concern | Guidance |
| --- | --- |
| Alias | Add `[ProviderAlias("...")]` so it can be configured under `Logging:<Alias>` |
| Levels | Implement `IsEnabled`; leave the decision to the framework's filter rules unless you have a reason |
| Performance | Do not format the message unless you need it; the `formatter` delegate is where the cost is |
| Thread safety | `Log` is called concurrently from many threads |
| Failure | A logger must never throw; swallow and report internally rather than breaking the caller |
| Scopes | If you need scope data, implement `ISupportExternalScope`; this project's provider ignores scopes |
| Disposal | Flush buffered records in `Dispose` so the final records are not lost |
| Registration | `builder.Logging.AddProvider(...)` for an instance, or a `TryAddEnumerable` extension for DI-built providers |

---

## 10. Exercises

> **Exercise 1 - reconcile your run.** Run the application and compute each row of the table in
> section 5 from your own output. Do they match?

> **Exercise 2 - spot a dead event.** Temporarily delete the call to `logger.RetryScheduled(...)` in
> `PaymentGateway` and run. Which row appears in the "not emitted" section? Restore it.

> **Exercise 3 - provoke `9006`.** Add a logging call from a class under `OrderFlow` using the built-in
> `logger.LogInformation(new EventId(7777, "Rogue"), "rogue")`. What does the report say about id `7777`?

> **Exercise 4 - make the report fail the run.** Change `LogEventAuditReporter.Report` to return the number
> of mismatches and make `Program.cs` exit with a non-zero code when it is greater than zero. Why is
> that useful in CI?

> **Exercise 5 - count Ctrl+C.** Run the application and press Ctrl+C early. Which id moves from
> "never emitted" to emitted?

Next: [09 - Enterprise guidelines](09-enterprise-guidelines.md)
