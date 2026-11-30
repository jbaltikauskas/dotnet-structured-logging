# 03 - LoggerMessage Reference

[Documentation home](README.md) · Previous: [02 Getting started](02-getting-started.md) · Next: [04 Event IDs and naming](04-event-ids-and-naming.md)

A complete reference for `[LoggerMessage]`: every option, every method shape, the template language,
dynamic levels, exceptions, generics, and the compiler diagnostics you will meet. Each feature points
to the place in this repository that uses it.

---

## Table of contents

1. [The attribute](#1-the-attribute)
2. [Method shapes](#2-method-shapes)
3. [The three special parameters](#3-the-three-special-parameters)
4. [Message templates](#4-message-templates)
5. [Log levels: fixed and dynamic](#5-log-levels-fixed-and-dynamic)
6. [Exceptions](#6-exceptions)
7. [Generic log methods](#7-generic-log-methods)
8. [Compiler diagnostics](#8-compiler-diagnostics)
9. [Constraints at a glance](#9-constraints-at-a-glance)
10. [Quick reference](#10-quick-reference)
11. [Exercises](#11-exercises)

---

## 1. The attribute

`LoggerMessageAttribute` targets methods only **[R3]**. It lives in `Microsoft.Extensions.Logging`.

### 1.1 Properties

| Property | Type | Purpose | Notes |
| --- | --- | --- | --- |
| `EventId` | `int` | The numeric event id | Must be a compile-time constant. This project references constants from [LogEvents.cs](../src/OrderFlow/Diagnostics/LogEvents.cs) |
| `EventName` | `string` | The event name that accompanies the id | **Observed:** when omitted, the generator uses the method's name (the generated code contains `new EventId(5, nameof(A))`). This project sets `EventName = nameof(Method)` explicitly on every message so the name is a visible, deliberate part of the contract |
| `Level` | `LogLevel` | Severity | Omit it to choose the level per call (see [section 5](#5-log-levels-fixed-and-dynamic)) |
| `Message` | `string` | The message template | Optional. If omitted it is empty; parameters with no placeholder then raise SYSLIB1015 **[R1]** |
| `SkipEnabledCheck` | `bool` | Skip the generated `IsEnabled` check | **[R3]**. Not used in this repository. **Recommendation:** leave the check on; it is what makes a disabled level essentially free |

### 1.2 Constructors

The attribute can also be written positionally **[R3]**:

| Constructor | Equivalent named form |
| --- | --- |
| `LoggerMessage(int eventId, LogLevel level, string message)` | `EventId = ..., Level = ..., Message = ...` |
| `LoggerMessage(LogLevel level, string message)` | `Level = ..., Message = ...` |
| `LoggerMessage(LogLevel level)` | `Level = ...` |
| `LoggerMessage(string message)` | `Message = ...` |
| `LoggerMessage()` | all named |

**Recommendation.** Use the named form. It is longer but self-documenting, and it is the only way to set
`EventName` together with the other values. This repository uses it everywhere:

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

---

## 2. Method shapes

The generator supports four shapes. They differ only in **where the `ILogger` comes from**.

| # | Shape | `ILogger` comes from | Call site | Used in |
| --- | --- | --- | --- | --- |
| 1 | `static` extension | `this ILogger logger` parameter | `logger.AppStarting(...)` | [AppLog](../src/OrderFlow/Diagnostics/AppLog.cs), [PaymentLog](../src/OrderFlow/Diagnostics/PaymentLog.cs), [ShippingLog](../src/OrderFlow/Diagnostics/ShippingLog.cs), [PipelineLog](../src/OrderFlow/Diagnostics/PipelineLog.cs), [AuditLog](../src/OrderFlow/Diagnostics/AuditLog.cs) |
| 2 | `static` plain | `ILogger logger` parameter | `Log.Method(logger, ...)` | `PipelineLog.SnapshotCapturedCore` (private) |
| 3 | Instance + field | An `ILogger` **field** | `_log.OrderReceived(...)` | [IntakeLog](../src/OrderFlow/Diagnostics/IntakeLog.cs) |
| 4 | Instance + primary constructor | An `ILogger` **primary constructor parameter** (.NET 9+) | `_log.StockLookupStarted(...)` | [InventoryLog](../src/OrderFlow/Diagnostics/InventoryLog.cs) |

When both a field and a primary constructor parameter exist, the generated method uses the **field** **[R1]**.

### 2.1 Static extension (shape 1)

```csharp
public static partial class AppLog
{
    [LoggerMessage(
        EventId = LogEvents.Lifecycle.ApplicationReady,
        EventName = nameof(ApplicationReady),
        Level = LogLevel.Information,
        Message = "Application ready after {StartupMs} ms")]
    public static partial void ApplicationReady(this ILogger logger, long startupMs);
}
```

The most convenient shape: no state, no construction, and the call reads naturally on any `ILogger`.
A static method *must* receive the `ILogger` as a parameter **[R1]**.

### 2.2 Instance with a field (shape 3)

```csharp
public sealed partial class IntakeLog
{
    private readonly ILogger _logger;

    public IntakeLog(ILogger logger) => _logger = logger;

    [LoggerMessage(
        EventId = LogEvents.Intake.ValidationSucceeded,
        EventName = nameof(ValidationSucceeded),
        Level = LogLevel.Information,
        Message = "Order {OrderId} passed validation")]
    public partial void ValidationSucceeded(string orderId);
}
```

Call sites do not pass a logger at all. The owning service builds the facade once:

```csharp
// OrderValidator.cs
_log = new IntakeLog(logger);   // logger is the injected ILogger<OrderValidator>
```

### 2.3 Instance with a primary constructor (shape 4)

```csharp
public sealed partial class InventoryLog(ILogger logger)
{
    [LoggerMessage(
        EventId = LogEvents.Inventory.StockLookupStarted,
        EventName = nameof(StockLookupStarted),
        Level = LogLevel.Debug,
        Message = "Stock lookup started for order {OrderId} across {SkuCount} skus in warehouse {Warehouse}")]
    public partial void StockLookupStarted(string orderId, int skuCount, string warehouse);
}
```

The same as shape 3 without the field and constructor body. **[R1]** documents this shape for .NET 9
and later.

### 2.4 Choosing a shape

| If you want... | Prefer |
| --- | --- |
| The least ceremony and no objects to construct | Static extension (1) |
| Call sites that never mention a logger, and a class you can register in DI or mock | Instance (3 or 4) |
| One consistent convention across a codebase | Pick one and enforce it |

> **Note** - This repository deliberately uses all of them so that you can compare them side by side.
> A production codebase should standardise on one shape.

---

## 3. The three special parameters

The generator treats the **first** `ILogger`, the **first** `LogLevel` and the **first** `Exception` in
the parameter list specially. Any *later* parameter of those types is an ordinary template argument **[R1]**.

| Parameter | Special treatment | If you also put it in the template |
| --- | --- | --- |
| First `ILogger` | Used to write the record. Required for static methods | n/a |
| First `LogLevel` | Becomes the record's level (dynamic level) | `SYSLIB1002` warning **[R6]** |
| First `Exception` | Passed as the record's exception | `SYSLIB1013` warning **[R8]** |

**Order is free.** The placeholder names in the template, not their position, decide which argument
goes where **[R1]**, and the logger may be the last parameter. **Recommendation:** put `ILogger` first
and `Exception` second; it is the convention readers expect.

### 3.1 Two exceptions in one record

`PaymentLog.CircuitBreakerOpened` takes two exceptions. The first is the record's exception; the second
is an ordinary argument referenced by the template:

```csharp
[LoggerMessage(
    EventId = LogEvents.Payment.CircuitBreakerOpened,
    EventName = nameof(CircuitBreakerOpened),
    Level = LogLevel.Critical,
    Message = "Circuit breaker opened for gateway {Gateway} after {Failures} consecutive failures; order {OrderId} abandoned. Fallback gateway also failed: {FallbackError}")]
public static partial void CircuitBreakerOpened(
    this ILogger logger,
    Exception exception,       // the record's Exception
    string gateway,
    int failures,
    string orderId,
    Exception fallbackError);  // ordinary argument, referenced as {FallbackError}
```

**Observed** output of that record as JSON:

```json
{
  "EventId": 4007,
  "LogLevel": "Critical",
  "Category": "OrderFlow.Services.PaymentGateway",
  "Message": "Circuit breaker opened for gateway pay-primary after 3 consecutive failures; order ORD-1007 abandoned. Fallback gateway also failed: System.InvalidOperationException: Fallback gateway pay-fallback rejected the handover: no routing profile for USD.",
  "Exception": "System.TimeoutException: Gateway pay-primary failed 3 consecutive times for order ORD-1007.",
  "State": {
    "Gateway": "pay-primary",
    "Failures": 3,
    "OrderId": "ORD-1007",
    "FallbackError": "System.InvalidOperationException: Fallback gateway pay-fallback rejected the handover: no routing profile for USD.",
    "{OriginalFormat}": "Circuit breaker opened for gateway {Gateway} after {Failures} consecutive failures; order {OrderId} abandoned. Fallback gateway also failed: {FallbackError}"
  }
}
```

The primary failure is in `Exception`; the secondary one is a normal, queryable property in `State`.

---

## 4. Message templates

### 4.1 Placeholders

A placeholder is a name in braces. Each one must match a method parameter, and its name becomes a
property name in structured logs **[R2]**.

- **Name placeholders in PascalCase** (`{OrderId}`, not `{orderId}`). Microsoft recommends Pascal casing
  **[R2]** following its capitalization conventions **[R22]**.
- **Matching is case-insensitive.** `{OrderId}` binds to a parameter called `orderId` **[R1]**, which is why
  parameters can follow normal C# camelCase while templates use PascalCase. See
  [ShippingLog.cs](../src/OrderFlow/Diagnostics/ShippingLog.cs).
- **Templates are compile-time constants.** You cannot use string interpolation or concatenation in the
  attribute, which is exactly the point: the template is a stable identity for the message.

> **Note - key casing is version-dependent.** **Observed** with generator `11.0.15.3018`: the structured
> state keys use the **template's** spelling (`"OrderId"`) even though the parameter is `orderId`. The
> sample output in the documentation **[R1]** shows keys in the **parameter's** casing (`"city"`). Do not
> write queries that depend on the casing of the parameter names; use PascalCase placeholders and treat
> the keys as the template defines them.

### 4.2 Format specifiers and alignment

Standard .NET format specifiers work inside a placeholder: `{Name:format}`. Alignment is `{Name,width}`
(negative = left-aligned). This project uses each of the common ones:

| Template fragment | Where | Rendered text (observed) |
| --- | --- | --- |
| `{Total:F2}` | `IntakeLog.OrderReceived` | `119.97` |
| `{RiskScore:P1}` | `PaymentLog.AuthorizationStarted` | `4.1 %` |
| `{Seconds:E}` | `PaymentLog.GatewayLatencyProbe`, `AuditLog.TimingProbe` | `2.831930E-002` |
| `{ExpiresAt:O}` | `InventoryLog.ReservationCreated` | `2026-11-21T23:35:13.4310192+00:00` |
| `{RestockOn:yyyy-MM-dd}` | `InventoryLog.BackorderCreated` | a date such as `2026-12-04` |
| `{EstimatedDelivery:yyyy-MM-dd HH:mm}` | `ShippingLog.DeliveryEstimated` | `2026-11-23 23:05` |
| `{EmittedEventId,5}` `{EventName,-32}` | `AuditLog.AuditRow` | right-aligned id, left-aligned name in a table |

> **Warning** - A format specifier affects **only the rendered message**. The structured value stays
> the original typed value. In the JSON record for `PaymentApproved` above, `Amount` is the number
> `119.97` even though the template says `{Amount:F2}`. Do not rely on a format string to shape
> data you intend to query.

> **Note** - The project sets `InvariantGlobalization`, so formatting is culture-invariant and the
> output above is identical on every machine.

### 4.3 Omitting the message

`Message` is optional **[R1]**. With no message, parameters have no placeholder and the compiler warns
(`SYSLIB1015` **[R9]**); the values still reach structured providers but not the formatted text.

---

## 5. Log levels: fixed and dynamic

### 5.1 Fixed level

Most methods fix the level in the attribute (`Level = LogLevel.Information`). The cheapest and most
predictable option: the severity is part of the definition and visible in review.

### 5.2 Dynamic level

Omit `Level` and take a `LogLevel` parameter. The level is then the caller's decision at each call
**[R1]**:

```csharp
[LoggerMessage(
    EventId = LogEvents.Payment.AuthorizationAttemptCompleted,
    EventName = nameof(AuthorizationAttemptCompleted),
    Message = "Authorization attempt {Attempt}/{MaxAttempts} for order {OrderId} returned {Outcome} in {ElapsedMs} ms")]
public static partial void AuthorizationAttemptCompleted(
    this ILogger logger, LogLevel level, int attempt, int maxAttempts,
    string orderId, string outcome, long elapsedMs);
```

This project uses dynamic levels three times, each for a different reason:

| Event | Caller decision | Source |
| --- | --- | --- |
| `2007 HighValueOrderFlagged` | `Warning` above the threshold, `Error` above **twice** the threshold | `OrderValidator.FlagHighValue` |
| `4001 AuthorizationAttemptCompleted` | `Information` on attempt 1, `Warning` on retries | `PaymentGateway.HandleTransientFailure` |
| `6003 OrderOutcomeRecorded` | `Information`, `Warning`, `Error` or `Critical` according to the terminal order status | `OrderProcessor.Record` |

**Observed** in the audit report for one run, event `6003` appears at four severities
(`Information` 2, `Warning` 2, `Error` 1, `Critical` 2) while remaining a single id.

### 5.3 Trade-offs of a dynamic level

| Benefit | Cost |
| --- | --- |
| One event id and message for one concept | Alerts and filters keyed on the id must also consider the level |
| Severity can follow data (a threshold, a retry count) | The severity is no longer visible from the definition alone |
| Avoids inventing near-duplicate events | Uses the generated argument-struct path (see [01 - section 3.2](01-fundamentals.md#32-a-method-with-a-dynamic-level)) |

**Recommendation.** Use a fixed level by default; reach for a dynamic level only when the *same fact*
legitimately has different severity depending on data. If two situations are genuinely different
events, give them different ids.

### 5.4 Level guidance

| Level | Use for | In this project |
| --- | --- | --- |
| `Trace` | Very fine-grained diagnostics, normally off in production | Per-field validation checks, stock level lookups, gateway latency probes |
| `Debug` | Developer diagnostics | Stage entry/exit, routing and idempotency details |
| `Information` | Normal, significant business events | Order received, reservation created, payment approved, order completed |
| `Warning` | Abnormal but handled, or worth watching | Validation issues, insufficient stock, transient gateway failures |
| `Error` | An operation failed and was handled or abandoned | Payment declined, compensation failed, reservation release failed |
| `Critical` | The system or an invariant is in danger | Circuit breaker opened, unexpected pipeline error |

---

## 6. Exceptions

Put the exception in the **first `Exception` parameter** and leave it **out of the template**. The
generator passes it to the provider as the record's exception **[R1]**, and providers render it with
the stack trace.

```csharp
[LoggerMessage(
    EventId = LogEvents.Pipeline.UnexpectedPipelineError,
    EventName = nameof(UnexpectedPipelineError),
    Level = LogLevel.Critical,
    Message = "Unexpected error in stage {Stage} for order {OrderId}; pipeline integrity for batch {BatchId} is in doubt")]
public static partial void UnexpectedPipelineError(
    this ILogger logger, Exception exception, string stage, string orderId, string batchId);
```

Other examples: `TransientGatewayFailure`, `ReservationReleaseFailed`, `CompensationFailed` (two
exceptions), `UnhandledExceptionObserved`, `UnobservedTaskException`.

**Recommendations**

- Log an exception **once**, at the layer that decides what to do about it, not at every layer it
  passes through.
- Add context in the template (`{Stage}`, `{OrderId}`) rather than relying on the stack trace to
  identify the work item.
- Never include secrets or personal data in exception messages that you intend to log
  ([09 - section 4](09-enterprise-guidelines.md#4-security-and-privacy)).

---

## 7. Generic log methods

A log method may declare type parameters, but they cannot use the C# 13 `allows ref struct`
anti-constraint **[R1][R3]**.

**Observed history in this project.** This behaviour changed between package versions:

| Packages | Result | When observed |
| --- | --- | --- |
| `Microsoft.Extensions.Logging.Abstractions 10.0.0` | Build error `SYSLIB1011: Logging methods cannot be generic` | 2026-11-21, while first building this sample |
| `Microsoft.Extensions.Logging.Abstractions 11.0.0` | A generic log method compiles with no diagnostics | 2026-11-22, in an isolated project |

The diagnostic id `SYSLIB1011` now describes the `allows ref struct` restriction **[R6]**, so the same
id has meant different things in different versions.

The sample was written against the older behaviour, so [PipelineLog.cs](../src/OrderFlow/Diagnostics/PipelineLog.cs)
keeps a thin generic wrapper in front of a non-generic generated method:

```csharp
public static void SnapshotCaptured<TSnapshot>(
    this ILogger logger, string typeName, string orderId, TSnapshot snapshot)
{
    if (!logger.IsEnabled(LogLevel.Trace)) return;
    SnapshotCapturedCore(logger, typeName, orderId, snapshot is null ? "<null>" : snapshot);
}

[LoggerMessage(
    EventId = LogEvents.Pipeline.SnapshotCaptured,
    Level = LogLevel.Trace,
    EventName = "SnapshotCaptured",
    Message = "Snapshot of {TypeName} for order {OrderId}: {Snapshot}")]
private static partial void SnapshotCapturedCore(
    ILogger logger, string typeName, string orderId, object snapshot);
```

With 11.0.0 the generic method can be generated directly. **Observed** to compile cleanly:

```csharp
[LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "v {V}")]
public static partial void M<T>(ILogger logger, T v);
```

> **Exercise** - [Exercise 4](#11-exercises) asks you to simplify the wrapper.

---

## 8. Compiler diagnostics

The generator reports problems as `SYSLIB1xxx` diagnostics; ids `SYSLIB1001` to `SYSLIB1999` are
reserved for source-generator analyzers **[R6]**. Because this project builds with
`TreatWarningsAsErrors`, **every one of them fails the build**.

### 8.1 Diagnostics reproduced for this document

Each row was produced by compiling a deliberately invalid method against generator `11.0.15.3018`
(**Observed**, 2026-11-22). "Severity" is what the compiler reported without `TreatWarningsAsErrors`.

| Id | Severity | Trigger | Compiler message | Fix |
| --- | --- | --- | --- | --- |
| `SYSLIB1001` | error | Method name starts with `_` | `Logging method names cannot start with _` | Rename the method |
| `SYSLIB1002` | warning | The `LogLevel` parameter also appears as a placeholder | `Don't include a template for level in the logging message since it is implicitly taken care of` | Remove the placeholder |
| `SYSLIB1007` | error | Method returns something other than `void` | `Logging methods must return 'void'` | Return `void` |
| `SYSLIB1008` | error | Static method with no `ILogger` parameter | `One of the arguments to the static logging method 'M' must implement the Microsoft.Extensions.Logging.ILogger interface` | Add an `ILogger` parameter |
| `SYSLIB1013` | warning | The first `Exception` also appears as a placeholder | `Don't include a template for ex in the logging message since it is implicitly taken care of` | Remove the placeholder |
| `SYSLIB1014` | **error** | A placeholder has no matching parameter | `Template 'Nme' is not provided as argument to the logging method` | Fix the placeholder name or add the parameter |
| `SYSLIB1015` | warning | A parameter is not referenced by the template | `Argument 'orderId' is not referenced from the logging message` | Reference it in the template or remove it |
| `SYSLIB1025` | warning | Two methods in one class share an event **name** | `Multiple logging methods are using event name Same in class L` | Make names unique |

A single mistake can raise several diagnostics. Mismatching a placeholder (`{Nme}` against a parameter
`name`) produced three at once: `SYSLIB1014` (error), `SYSLIB1015` (warning, because `name` is now unused)
and a follow-on `CS0103`. Several "partial method" errors are accompanied by `CS8795` ("must have an
implementation part") because the generator declined to implement the invalid method. Fix the
`SYSLIB` diagnostic first; the `CS` errors usually disappear with it.

### 8.2 A diagnostic that did not fire

| Id | Documented | Observed |
| --- | --- | --- |
| `SYSLIB1006` | "Multiple logging methods cannot use the same event ID" **[R7]** | **No diagnostic** for three methods sharing `EventId = 5` in one class, nor for two classes sharing an id, with generator `11.0.15.3018` |

This is significant for governance, and is explored in
[04 - section 7](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id).

### 8.3 Documented but not reproduced here

| Id | Meaning **[R6]** |
| --- | --- |
| `SYSLIB1003` | Invalid logging method parameter name |
| `SYSLIB1004` | Logging class cannot be in a nested type |
| `SYSLIB1005` | A required type definition could not be found |
| `SYSLIB1009` / `SYSLIB1010` | Logging methods must be `static` / `partial` (listed in the index; the generator now supports instance methods, see [section 2](#2-method-shapes)) |
| `SYSLIB1011` | Logging methods cannot use the `allows ref struct` constraint |
| `SYSLIB1012` | Redundant qualifier in the logging message |
| `SYSLIB1016` | Logging methods cannot have a body |

> **Note** - The index **[R6]** can lag behind the generator; where it disagrees with observed behaviour
> (for example `SYSLIB1009`), trust what the compiler tells you for the version you build with.

### 8.4 Suppression

A diagnostic can be suppressed with `#pragma warning disable SYSLIB1xxx` or `<NoWarn>` **[R6]**.
**Recommendation:** do not. Every one of these diagnostics points at a log statement that will not behave
the way its author intended.

---

## 9. Constraints at a glance

From the attribute documentation **[R3]**, the annotated method:

- Must be `partial` and return `void`.
- Must take a `LogLevel` parameter if the attribute does not specify `Level`.
- Must have access to an `ILogger`: as a parameter (required if the method is `static`), or, for an
  instance method, through an `ILogger` field or primary constructor parameter.
- Must not have a name, or any parameter name, starting with an underscore.
- May be generic, but its type parameters cannot use `allows ref struct`.
- Must not use the `params`, `scoped` or `out` modifiers, or `ref struct` parameter types.

The class containing the method must be `partial`. The generator needs a modern compiler (C# 9 or
later) **[R1]**.

---

## 10. Quick reference

```csharp
// 1. Static extension, fixed level
[LoggerMessage(EventId = LogEvents.X.Y, EventName = nameof(Y), Level = LogLevel.Information,
    Message = "Order {OrderId} ...")]
public static partial void Y(this ILogger logger, string orderId);

// 2. Dynamic level - caller decides
[LoggerMessage(EventId = LogEvents.X.Z, EventName = nameof(Z), Message = "... {OrderId}")]
public static partial void Z(this ILogger logger, LogLevel level, string orderId);

// 3. Exception: first Exception is the record's exception, never a placeholder
[LoggerMessage(EventId = LogEvents.X.W, EventName = nameof(W), Level = LogLevel.Error,
    Message = "Failed for order {OrderId}")]
public static partial void W(this ILogger logger, Exception exception, string orderId);

// 4. Format specifiers: affect the text only, not the structured value
Message = "Total {Total:F2} expires {ExpiresAt:O} risk {Risk:P1}"

// 5. Instance shape (field or primary constructor) - no logger argument at call sites
public sealed partial class FooLog(ILogger logger)
{
    [LoggerMessage(EventId = ..., EventName = nameof(Bar), Level = LogLevel.Debug, Message = "...")]
    public partial void Bar();
}
```

---

## 11. Exercises

> **Exercise 1 - trigger SYSLIB1014.** In a scratch copy, change `{OrderId}` to `{OrderIdent}` in
> `StockLookupStarted`. Build and read the three diagnostics. Compare with section 8.1.

> **Exercise 2 - trigger SYSLIB1013.** Add `{Exception}` to the template of
> `UnexpectedPipelineError` and build. Then remove it and confirm the build is clean.

> **Exercise 3 - dynamic level.** Run the sample and find the records for `2007`. Change
> `HighValueThreshold` and predict which orders switch between `Warning` and `Error` before running.

> **Exercise 4 - simplify the wrapper.** Replace `SnapshotCaptured` and `SnapshotCapturedCore` in
> `PipelineLog` with one generic generated method (section 7). Build, run with the default config
> and confirm `6007` still appears seven times with the same text. What do you lose? (The `null`
> handling the wrapper provided.)

> **Exercise 5 - prove SYSLIB1006 is silent.** In a scratch copy, give two methods in `PaymentLog` the same
> `EventId` constant and build. Confirm there is no diagnostic, then run and look at the audit report.

Next: [04 - Event IDs and naming](04-event-ids-and-naming.md)
