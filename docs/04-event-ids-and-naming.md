# 04 - Event IDs and Naming Strategy

[Documentation home](README.md) · Previous: [03 LoggerMessage reference](03-loggermessage-reference.md) · Next: [05 Architecture and walkthrough](05-architecture-and-walkthrough.md)

Event ids and names are the part of a log record that machines key on. This module shows a registry
design that keeps them stable and unique, the naming convention used here, how ids surface in
different sinks, a **known gap in compiler protection** found while writing this tutorial, and the
governance rules that make the scheme survive a team.

---

## Table of contents

1. [Why event ids matter](#1-why-event-ids-matter)
2. [The registry](#2-the-registry)
3. [Id ranges](#3-id-ranges)
4. [Event names](#4-event-names)
5. [The catalog check](#5-the-catalog-check)
6. [How ids surface in sinks](#6-how-ids-surface-in-sinks)
7. [Known limitation: duplicate use of one event id](#7-known-limitation-duplicate-use-of-one-event-id)
8. [Governance rules](#8-governance-rules)
9. [Adding a new event](#9-adding-a-new-event)
10. [Exercises](#10-exercises)

---

## 1. Why event ids matter

A message template is for people. An event id is for **machines and for contracts**:

| Use | How the id helps |
| --- | --- |
| **Alerting** | "Page me when event `4007` (circuit breaker opened) occurs" does not break when someone rewords the message |
| **Dashboards** | Count of `4004` per hour is a stable metric; searching for the text "declined" is not |
| **Sampling** | Volume rules can target an id: the sampler accepts rules for category, level and **event id** **[R11]** |
| **Runbooks** | A runbook can be linked to an id and survive refactors |
| **Cross-system correlation** | The id is a short, language-neutral key shared by logs, tickets and documentation |
| **Review** | A diff that changes an id is visibly a contract change |

A method name is not a substitute: it can be renamed in a refactor. An id is declared once and
treated as permanent.

---

## 2. The registry

Every id lives in one file, [LogEvents.cs](../src/OrderFlow/Diagnostics/LogEvents.cs), as a `const int` grouped in
a nested static class per subsystem:

```csharp
public static class LogEvents
{
    public static class Payment
    {
        public const int AuthorizationStarted = 4000;
        public const int AuthorizationAttemptCompleted = 4001;
        public const int TransientGatewayFailure = 4002;
        public const int PaymentApproved = 4003;
        public const int PaymentDeclined = 4004;
        public const int GatewayLatencyProbe = 4005;
        public const int RetryScheduled = 4006;
        public const int CircuitBreakerOpened = 4007;
        public const int IdempotencyKeyIssued = 4008;
    }
    // ... Lifecycle, Intake, Inventory, Shipping, Pipeline, Audit
}
```

The log methods reference the constants rather than literals:

```csharp
[LoggerMessage(
    EventId = LogEvents.Payment.PaymentApproved,
    EventName = nameof(PaymentApproved),
    Level = LogLevel.Information,
    Message = "...")]
```

**Why constants?** An attribute argument must be a compile-time constant. **Observed** (isolated
compile, 2026-11-22):

| Form | Result |
| --- | --- |
| `EventId = Ids.Const` (`public const int`) | Compiles |
| `EventId = (int)Ev.Started` (a cast of an enum member) | **Compiles**; a cast of an enum member is itself a constant expression |
| `EventId = Ids.Dynamic` (`public static readonly int`) | **Error `CS0182`**: an attribute argument must be a constant expression |

This project uses `const int` in nested static classes: ids read as plain numbers at the definition, with
no cast noise at every call site. An **enum** is a legitimate alternative that gives a closed, typed set and
easy enumeration, at the cost of a cast in each attribute. Either way, the uniqueness problem of
[section 7](#7-known-limitation-duplicate-use-of-one-event-id) is the same: two members of an enum may
share a value just as two constants may.

**What the registry buys you**

- One place to answer "what is event 4004?" (it is `PaymentDeclined`).
- Related ids sit together, so gaps and neighbours are obvious in review.
- Method bodies and attributes stay free of magic numbers.
- A single file whose diff shows exactly which contracts a pull request changed.

---

## 3. Id ranges

Ranges are reserved per subsystem, 100 ids each, so that an id's thousands digit tells you where it
came from:

| Range | Subsystem | Declared | Free in block | Log class |
| --- | --- | ---: | ---: | --- |
| 1000-1099 | Lifecycle | 11 | 89 | [AppLog](../src/OrderFlow/Diagnostics/AppLog.cs) |
| 2000-2099 | Intake | 8 | 92 | [IntakeLog](../src/OrderFlow/Diagnostics/IntakeLog.cs) |
| 3000-3099 | Inventory | 8 | 92 | [InventoryLog](../src/OrderFlow/Diagnostics/InventoryLog.cs) |
| 4000-4099 | Payment | 9 | 91 | [PaymentLog](../src/OrderFlow/Diagnostics/PaymentLog.cs) |
| 5000-5099 | Shipping | 5 | 95 | [ShippingLog](../src/OrderFlow/Diagnostics/ShippingLog.cs) |
| 6000-6099 | Pipeline | 9 | 91 | [PipelineLog](../src/OrderFlow/Diagnostics/PipelineLog.cs) |
| 9000-9099 | Audit | 7 | 93 | [AuditLog](../src/OrderFlow/Diagnostics/AuditLog.cs) |
| **Total** | | **57** | | |

The thousands-gap between 6000 and 9000 is intentional headroom for subsystems that do not exist yet.
The full list is in the [event catalog](reference/event-catalog.md).

**Recommendations for choosing ranges in a real organisation**

- Give each **assembly or service** its own range, so a shared log store never has two meanings for one id.
- Leave generous gaps. Running out of a block is far costlier than wasting a few thousand numbers.
- Do **not** encode severity in the id (for example "all errors start with 9"); severity is already a field
  and the same event can legitimately be logged at more than one level
  ([03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)).
- Publish the range table in the registry file header, as this project does, and treat it as the allocation record.

---

## 4. Event names

### 4.1 The convention

Every message in this project sets `EventName = nameof(MethodName)`:

```csharp
EventId = LogEvents.Payment.AuthorizationStarted,
EventName = nameof(AuthorizationStarted),
```

| Reason | Detail |
| --- | --- |
| **Readable** | A backend that shows names next to ids lets a person read `4007 CircuitBreakerOpened` instead of looking up a number. Structured stores can use the event name when it accompanies the id; Serilog is cited as an example **[R2]** |
| **Compiler-checked** | `nameof` cannot drift from the method it labels or contain a typo |
| **Explicit** | **Observed:** when `EventName` is omitted the generator already uses the method name (the generated code contains `nameof(A)`). Stating it makes the name a visible, reviewable part of the contract rather than an implicit default |
| **Unique** | **Observed:** all 57 names are unique. The compiler enforces uniqueness only *within a class*, via `SYSLIB1025` **[R10]** |

### 4.2 Deliberate exceptions

Two events use a string literal because a more specific name is more useful than the method name:

| Id | Event name | Registry constant | Reason |
| --- | --- | --- | --- |
| `2004` | `OrderRejectedByValidation` | `OrderRejected` | Says *why*: a rejection could in future also come from fraud checks |
| `4004` | `PaymentDeclinedByIssuer` | `PaymentDeclined` | Distinguishes an issuer decline from other ways a payment can fail |

A third message, `6007`, uses the literal `"SnapshotCaptured"` because its method is the private
`SnapshotCapturedCore`; a literal keeps the word `Core` out of the logs.

### 4.3 The trade-off of `nameof`

`nameof(Method)` couples the **event name** to the **method name**. Renaming the method in a refactor
silently renames the event as every backend sees it, and any dashboard or alert keyed on the old name
stops matching.

> **Warning** - Treat renaming a log method as a contract change, not a free refactor.

**Mitigation (Recommendation).** Pin the `(id, name, level)` of the events your alerts depend on in a
data-driven test that uses **string literals**, so that a rename fails a test instead of a dashboard.
[10 - section 5.2](10-testing-log-output.md#52-pinning-the-events-your-alerts-depend-on) has the TUnit test
and shows the failing row for a rename. **Observed:** a uniqueness test does **not** catch a rename, because
the renamed name is still unique, and a test that asserts `nameof(Method)` cannot catch one either, because
an IDE rename updates it along with the code. If your organisation prefers names that are independent of
code, use string literals in the attributes and enforce them with the same kind of test.

### 4.4 Naming style

The names follow *subject + past-tense verb* (`PaymentApproved`, `ReservationCreated`,
`OrderRejectedByValidation`) because an event records something that **already happened**. Starting
events (`AuthorizationStarted`, `ValidationStarted`) pair with completion events
(`AuthorizationAttemptCompleted`, `ValidationCompleted`) so durations can be derived.

---

## 5. The catalog check

[LogEventCatalog.cs](../src/OrderFlow/Diagnostics/LogEventCatalog.cs) reflects over the nested classes of `LogEvents`
once, builds a `FrozenDictionary<int, LogEventDescriptor>` and **throws if two constants share a
value**:

```csharp
foreach (Type subsystem in typeof(LogEvents).GetNestedTypes(BindingFlags.Public))
{
    IEnumerable<FieldInfo> constants = subsystem
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(static field => field.IsLiteral && field.FieldType == typeof(int));

    foreach (FieldInfo field in constants)
    {
        int value = (int)field.GetRawConstantValue()!;
        LogEventDescriptor descriptor = new(value, field.Name, subsystem.Name);

        if (!map.TryAdd(value, descriptor))
        {
            LogEventDescriptor existing = map[value];
            throw new InvalidOperationException(
                $"Duplicate event id {value} declared as {existing.Subsystem}.{existing.Name} and " +
                $"{descriptor.Subsystem}.{descriptor.Name}.");
        }
    }
}
```

It is touched at startup (`Program.cs` reads `LogEventCatalog.Count` when it logs `9000
AuditSinkInitialized`), so a duplicate constant stops the application immediately. The catalog also
feeds the audit report ([08](08-observability-and-audit.md)), which names each id it counted.

**What it protects against:** two *constants* given the same number, for example
`PaymentDeclined = 4004` and `RefundIssued = 4004`.

**What it does not protect against:** see the next section.

---

## 6. How ids surface in sinks

The id and the name travel in the record's `EventId` structure, but each sink decides what to show.

| Sink | Id shown | Name shown | Evidence |
| --- | :---: | :---: | --- |
| Simple console | Yes, as `[4003]` | No | **Observed** |
| JSON console | Yes, `"EventId": 4003` | No | **Observed**; the JSON contains `EventId`, `LogLevel`, `Category`, `Message`, `State`, `Scopes` and `Exception` only |
| The audit sink in this repo | Yes | Yes | **Observed**; it reads `eventId.Id` and `eventId.Name` ([LogEventAuditSink.cs](../src/OrderFlow/Diagnostics/LogEventAuditSink.cs)) |
| `FakeLogger` in tests | Yes, `record.Id.Id` | Yes, `record.Id.Name` | **Observed** ([10](10-testing-log-output.md)) |
| Serilog | Yes | Yes | Cited as using the event name **[R2]** |
| OpenTelemetry OTLP exporter | Only with an opt-in flag | See below | **[R19][R20]**, version-dependent |

**OpenTelemetry detail.** The .NET OTLP log exporter can export `EventId.Id` and `EventId.Name` as the
attributes `logrecord.event.id` and `logrecord.event.name` when the environment variable
`OTEL_DOTNET_EXPERIMENTAL_OTLP_EMIT_EVENT_LOG_ATTRIBUTES` is enabled **[R19]**. A later change describes the
name being exported as the log record's `EventName` by default while the id still needs the flag
**[R20]**. Behaviour depends on the exporter version you deploy, so verify it. If you route logs
through OpenTelemetry and your alerts key on the numeric id, you must enable the flag or the id will
not arrive as an attribute. [11](11-azure-functions-and-new-relic.md) covers the New Relic path.

---

## 7. Known limitation: duplicate use of one event id

> **This section documents a gap found while writing these documents.** The sample's own code comment
> originally claimed the compiler would catch it. It does not, and the comment has been corrected.

### 7.1 What was observed

The compiler documents `SYSLIB1006: Multiple logging methods cannot use the same event ID` **[R7]**.
With generator `11.0.15.3018` (the `Microsoft.Extensions.Logging.Abstractions 11.0.0` package) it does
**not** fire:

```csharp
public static partial class L
{
    [LoggerMessage(EventId = 5, Level = LogLevel.Information, Message = "first")]
    public static partial void A(ILogger logger);

    [LoggerMessage(EventId = 5, Level = LogLevel.Warning, Message = "second")]
    public static partial void B(ILogger logger);

    [LoggerMessage(EventId = 5, EventName = "X", Level = LogLevel.Warning, Message = "third {V}")]
    public static partial void C(ILogger logger, int v);
}
```

Result: `Build succeeded. 0 Warning(s) 0 Error(s)`. The generated file contains three separate
`EventId(5, ...)` values. **Observed** the same with two *different classes* sharing an id. (The
documentation page says ids must be unique "within the scope of each assembly" while the diagnostic
index says "within a class" **[R7][R6]**, so the intended scope is itself ambiguous.)

### 7.2 What each safety net covers

| Mistake | Compiler | `LogEventCatalog` | Audit report |
| --- | :---: | :---: | :---: |
| Two **constants** with the same number | No | **Yes**, throws at startup | n/a |
| Two **methods** using the **same constant** | No | **No** | Shows two rows with the same id and different names |
| Two **methods** using the same literal number | No | No | Same as above |
| Two methods in one class with the same event **name** | Yes, `SYSLIB1025` **[R10]** | No | n/a |
| Two methods in different classes with the same event name | No | No | Visible as two ids with one name |

### 7.3 Consequences

Two different events become indistinguishable to anything keyed on the id: one alert fires for both, a
dashboard merges their counts, a sampling rule thins both. Because it compiles and runs without
complaint, it is found in production, not in review.

### 7.4 The fix: verify the contract at test or start time

`LoggerMessageAttribute` is retained in metadata, so it can be read by reflection. **Observed:** a
method annotated with the attribute reports its `EventId`, `EventName` and `Level` at run time. That
makes a precise check possible. This version was compiled and run against a scratch project containing
deliberate duplicates, and reported both:

```csharp
public static class LogContractCheck
{
    private const BindingFlags AllMethods =
        BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    public static IReadOnlyList<string> FindDuplicates(Assembly assembly)
    {
        var annotated = assembly.GetTypes()
            .SelectMany(type => type.GetMethods(AllMethods))
            .Select(method => (Method: method, Attribute: method.GetCustomAttribute<LoggerMessageAttribute>()))
            .Where(item => item.Attribute is not null)
            .Select(item => (item.Method, Attribute: item.Attribute!))
            .ToList();

        IEnumerable<string> duplicateIds = annotated
            .GroupBy(item => item.Attribute.EventId)
            .Where(group => group.Count() > 1)
            .Select(group => $"EventId {group.Key} is used by {string.Join(", ", group.Select(Describe))}");

        IEnumerable<string> duplicateNames = annotated
            .Where(item => !string.IsNullOrEmpty(item.Attribute.EventName))
            .GroupBy(item => item.Attribute.EventName!)
            .Where(group => group.Count() > 1)
            .Select(group => $"EventName '{group.Key}' is used by {string.Join(", ", group.Select(Describe))}");

        return [.. duplicateIds, .. duplicateNames];

        static string Describe((MethodInfo Method, LoggerMessageAttribute Attribute) item) =>
            $"{item.Method.DeclaringType!.Name}.{item.Method.Name}";
    }
}
```

Output against the scratch project (`4001` used by two classes, `Approved` used as a name twice):

```text
EventId 4001 is used by PaymentLog.Approved, ShippingLog.Dispatched
EventName 'Approved' is used by PaymentLog.Approved, ShippingLog.Approved
```

**Recommendation.** Put this in a unit test that fails the build when the list is non-empty, and
extend it to assert that every `EventId` equals a value declared in `LogEvents`. The TUnit version of
exactly this check, using `HasDistinctItems()`, is in
[10 - section 5](10-testing-log-output.md#5-test-3-the-registry-contract); **Observed:** it names the
duplicated value when it fails. It is not part of this repository yet, which makes it
[Exercise 3](#10-exercises).

---

## 8. Governance rules

**Recommendation.** These rules keep a registry trustworthy over years and teams.

1. **An id means one thing, forever.** Never reuse an id for a different event, even after the original
   is deleted.
2. **Never renumber.** Backends, alerts and runbooks hold the old number.
3. **Retire, do not delete.** When an event is no longer emitted, keep its constant with a comment
   (`// retired 2027-03: replaced by 4010`) so the number cannot be reassigned by accident.
4. **Add at the end of a block.** Take the next free number in the range; resist tidying.
5. **Change the registry, the log class and the catalog doc in one pull request.** Reviewers see the whole contract.
6. **A rename is a contract change** when names are derived with `nameof` (section 4.3).
7. **One range owner.** Each block has a named owning team recorded in the registry header.
8. **Document intent.** Prefer an event per *situation worth distinguishing*, not one per code line.
9. **Test the contract.** Fail the build on duplicate ids or names (section 7.4) and on removal of a
   registered id without a retirement note.

---

## 9. Adding a new event

Worked example: record that a refund was requested, as the tenth payment event.

**Step 1 - claim the id** in [LogEvents.cs](../src/OrderFlow/Diagnostics/LogEvents.cs), at the end of the `Payment` block:

```csharp
public const int IdempotencyKeyIssued = 4008;
public const int RefundRequested = 4009;
```

**Step 2 - declare the message** in [PaymentLog.cs](../src/OrderFlow/Diagnostics/PaymentLog.cs):

```csharp
[LoggerMessage(
    EventId = LogEvents.Payment.RefundRequested,
    EventName = nameof(RefundRequested),
    Level = LogLevel.Information,
    Message = "Refund of {Amount:F2} {Currency} requested for order {OrderId}: {Reason}")]
public static partial void RefundRequested(
    this ILogger logger, decimal amount, string currency, string orderId, string reason);
```

**Step 3 - build.** Expect `0 Warning(s)`. Any mismatch between the template and parameters stops here.

**Step 4 - call it** where the refund is requested:

```csharp
logger.RefundRequested(order.Total, order.Currency, order.OrderId, "customer-request");
```

**Step 5 - run and observe.** The startup records now say `tracking 58 registered event ids` and the
catalog check reports `58 ids`; the audit report lists `4009 RefundRequested` when it fires, or shows
it as `(not emitted)` if nothing triggers it in the batch.

**Step 6 - update the catalog doc** [reference/event-catalog.md](reference/event-catalog.md).

---

## 10. Exercises

> **Exercise 1 - add an event.** Follow section 9 for `RefundRequested`. Trigger it from the declined-payment
> path in `OrderProcessor`, and confirm it appears in the audit report.

> **Exercise 2 - test the catalog.** Temporarily set `PaymentDeclined = 4003` in `LogEvents.cs` (the same
> value as `PaymentApproved`) and start the application. **Observed** result: the build succeeds, the
> first two startup records (`1000`, `1001`) appear, and then the process fails with a
> `TypeInitializationException` whose inner exception reads
> `Duplicate event id 4003 declared as Payment.PaymentApproved and Payment.PaymentDeclined.` It is
> recorded as `1009 UnhandledExceptionObserved` (`terminating=True`) before the process ends. Restore the value.

> **Exercise 3 - close the gap.** Create a TUnit test project ([10 - section 2](10-testing-log-output.md#2-setting-up))
> and add the registry contract test ([10 - section 5](10-testing-log-output.md#5-test-3-the-registry-contract))
> over the `OrderFlow` assembly. Then, in a scratch branch, make two methods share a constant and watch the
> test fail while the compiler stays silent.

> **Exercise 4 - observe the audit symptom.** Give two methods in different log classes the same
> constant, run the application and find the two rows with the same id in the audit report.

> **Exercise 5 - the `nameof` trade-off.** Rename `PaymentLog.RetryScheduled` to `RetryPlanned` using your
> IDE's rename refactoring. Run the audit report and note which column changed, then undo the rename.
> If you have the TUnit suite from [module 10](10-testing-log-output.md), which tests fail, and which stay
> green? (Only a test that asserts the name as a literal fails; see
> [10 - section 3.1](10-testing-log-output.md#31-why-the-name-is-a-string-literal).)

Next: [05 - Architecture and walkthrough](05-architecture-and-walkthrough.md)
