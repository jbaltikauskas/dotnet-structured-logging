# 06 - Structured Logging and Scopes

[Documentation home](README.md) · Previous: [05 Architecture and walkthrough](05-architecture-and-walkthrough.md) · Next: [07 Configuration, filtering and sampling](07-configuration-filtering-sampling.md)

A log record is more than a line of text. This module explains the structured data each record carries,
how to design properties well, how scopes add ambient context, how trace correlation works, and how to
keep sensitive data out of logs.

---

## Table of contents

1. [Message versus state](#1-message-versus-state)
2. [Designing properties](#2-designing-properties)
3. [Scopes](#3-scopes)
4. [Trace correlation with Activity](#4-trace-correlation-with-activity)
5. [Exceptions](#5-exceptions)
6. [Personal data and secrets](#6-personal-data-and-secrets)
7. [Plain text versus JSON](#7-plain-text-versus-json)
8. [Exercises](#8-exercises)

---

## 1. Message versus state

Every generated log method hands the provider two things: a **formatted message** for people, and the
**original, typed arguments** as structured state. A structured provider keeps both.

This is a real record (`--formatter json`, `ORD-1002`, event `2003`):

```json
{
  "Timestamp": "2026-11-22T14:36:03.4352188+00:00",
  "EventId": 2003,
  "LogLevel": "Warning",
  "Category": "OrderFlow.Services.OrderValidator",
  "Message": "Validation issue QTY_INVALID on order ORD-1002, field Lines[SKU-HUB-2].Quantity: Quantity 0 must be greater than zero.",
  "State": {
    "Code": "QTY_INVALID",
    "OrderId": "ORD-1002",
    "Field": "Lines[SKU-HUB-2].Quantity",
    "Detail": "Quantity 0 must be greater than zero.",
    "{OriginalFormat}": "Validation issue {Code} on order {OrderId}, field {Field}: {Detail}"
  },
  "Scopes": [
    { "Message": "SpanId:7a26e8d57de71ec9, TraceId:e88167e996742f531d248fb4d715920a, ParentId:0000000000000000",
      "SpanId": "7a26e8d57de71ec9", "TraceId": "e88167e996742f531d248fb4d715920a", "ParentId": "0000000000000000" },
    { "Message": "BatchId=BATCH-20261122-143603, BatchSize=7",
      "BatchId": "BATCH-20261122-143603", "BatchSize": 7 },
    { "Message": "OrderId=ORD-1002, CustomerId=CUST-9001, CorrelationId=corr-ord-1002",
      "OrderId": "ORD-1002", "CustomerId": "CUST-9001", "CorrelationId": "corr-ord-1002" },
    { "Message": "Stage=validate, StageIndex=1", "Stage": "validate", "StageIndex": 1 }
  ]
}
```

| Element | What it is | Produced by |
| --- | --- | --- |
| `EventId`, `LogLevel`, `Category` | Identity of the record | The attribute, the call and the injected logger |
| `Message` | The rendered text | The template with the arguments applied |
| `State` | One entry per placeholder, with its **original type** | The generated argument holder |
| `{OriginalFormat}` | The unrendered template | The framework. It is the stable key for grouping all records of one kind |
| `Scopes` | Ambient context, outermost first | `BeginScope` calls and activity tracking |
| `Timestamp` | UTC time | The console formatter options in `Program.cs` |

**Why this matters.** With only the message you can search for the text `QTY_INVALID`. With the state you
can ask "count `2003` where `State.Code = 'QTY_INVALID'` grouped by `Scopes.OrderId`", and the answer does
not change when someone improves the wording of the message. Grouping by `{OriginalFormat}` gives you
every record of one kind, however its parameters vary.

---

## 2. Designing properties

Properties are the schema of your logs. They deserve the same care as a database schema.

| Guideline | Why | Example from this project |
| --- | --- | --- |
| **Use one name for one concept everywhere** | A query for `OrderId` should find every record about an order | `OrderId` appears in all intake, inventory, payment, shipping and pipeline events |
| **Use PascalCase placeholder names** | Recommended by Microsoft **[R2]**; also gives uniform keys in the output | `{OrderId}`, `{AuthorizationCode}` |
| **Keep numbers as numbers** | Typed values support range queries and aggregation | `Amount` is the JSON number `119.97`, not the string `"119.97"` |
| **Put the unit in the name** | A bare number is ambiguous | `ElapsedMs`, `SizeBytes`, `WeightKg`, `TtlSeconds`, `DistanceKm` |
| **Prefer scalars to objects** | A complex object is rendered with `ToString()` and serialised unpredictably | The trace snapshot (`6007`) passes a small struct; **Recommendation:** in production log the few scalar fields you need instead |
| **Mind cardinality** | A property with millions of distinct values is expensive to index in many backends | `OrderId` is fine to *log*; avoid using it as a *metric dimension* |
| **Do not rely on key casing** | Casing of keys is generator-version dependent | See [03 - section 4.1](03-loggermessage-reference.md#41-placeholders) |

> **Note** - A format specifier such as `{Amount:F2}` changes only the rendered message. The structured
> `Amount` stays a full-precision number
> ([03 - section 4.2](03-loggermessage-reference.md#42-format-specifiers-and-alignment)).

---

## 3. Scopes

A **scope** attaches context to every record written while it is active, without repeating the context
in every message **[R4]**. In code it is a `using` block around `ILogger.BeginScope`.

### 3.1 The helpers in this project

[LogScopes.cs](../src/OrderFlow/Diagnostics/LogScopes.cs) provides one extension method per context level:

```csharp
public static IDisposable? Order(this ILogger logger, string orderId, string customerId, string correlationId) =>
    logger.BeginScope(new StructuredScope(
        new KeyValuePair<string, object>("OrderId", orderId),
        new KeyValuePair<string, object>("CustomerId", customerId),
        new KeyValuePair<string, object>("CorrelationId", correlationId)));
```

Usage in `OrderProcessor`:

```csharp
using IDisposable? orderScope = logger.Order(order.OrderId, order.CustomerId, correlationId);
```

| Scope | Opened by | Keys | Lifetime |
| --- | --- | --- | --- |
| Trace | The activity (see section 4) | `SpanId`, `TraceId`, `ParentId` | One order |
| Batch | `OrderFlowWorker` | `BatchId`, `BatchSize` | The whole batch |
| Order | `OrderProcessor` | `OrderId`, `CustomerId`, `CorrelationId` | One order |
| Stage | `StageTimer` | `Stage`, `StageIndex` | One stage |
| Attempt | `PaymentGateway` | `Gateway`, `Attempt` | One authorization attempt |

Scopes nest. A record written during a payment attempt carries all five. **Observed**, the chain on the
`PaymentApproved` record of `ORD-1001`, exactly as the simple console prints it (one line, outermost first):

```text
=> SpanId:53152a636b0025f1, TraceId:01b2c3776ceeac439331cc875028a25a, ParentId:0000000000000000 => BatchId=BATCH-20261121-230513, BatchSize=7 => OrderId=ORD-1001, CustomerId=CUST-4417, CorrelationId=corr-ord-1001 => Stage=authorize, StageIndex=3 => Gateway=pay-primary, Attempt=1
```

### 3.2 Why `StructuredScope` exists

`BeginScope("...")` with a plain string gives providers nothing to enumerate. [StructuredScope.cs](../src/OrderFlow/Diagnostics/StructuredScope.cs)
is a small immutable class that does two jobs at once:

| It implements | So that | Observed in |
| --- | --- | --- |
| `IReadOnlyList<KeyValuePair<string, object>>` | The JSON console formatter (and any structured provider) expands each key into its own field | `"OrderId": "ORD-1002"` inside `Scopes` |
| `ToString()` returning `Key=Value, Key=Value` | Text formatters print something readable instead of a type name | `OrderId=ORD-1002, CustomerId=CUST-9001, ...` |

### 3.3 Scope or argument?

| Put it in a **scope** when | Put it in a **log argument** when |
| --- | --- |
| It applies to many records (an order id across 30 records) | It is specific to one record (the validation `Detail`) |
| It is known up front and stays fixed | It is computed at the call site |
| Callers should not have to remember to pass it | The record is meaningless without it |
| You want correlation across component boundaries | The consumer may only see this one record |

### 3.4 A trap: scopes end before `catch` blocks

A scope is released when its `using` block ends, and an exception unwinds `using` blocks **before** the
`catch` that handles it runs. **Observed:** the `6006 UnexpectedPipelineError` and `6005
CompensationFailed` records for `ORD-1006` carry the trace, batch and order scopes but **no `Stage`
scope**, because the stage timer disposed it as the exception propagated. That is why
`UnexpectedPipelineError` takes `{Stage}` as an explicit argument.

**Recommendation.** Anything an error record cannot do without belongs in its arguments, not only in an
ambient scope.

### 3.5 Cost

A scope allocates, and the work is wasted when no provider uses scopes. The console provider here has
`IncludeScopes = true`; the audit provider ignores them. **Recommendation:** open scopes for
identifiers shared by many records and keep their keys few and small.

---

## 4. Trace correlation with Activity

The first scope in every record is the **activity**: `TraceId`, `SpanId` and `ParentId`. Two parts of
the code make it appear:

1. **An `ActivityListener`** is registered at startup in [Telemetry.cs](../src/OrderFlow/Infrastructure/Telemetry.cs).
   `ActivitySource.StartActivity` yields a live activity only when something is listening, as noted in
   the source comment; `Program.cs` registers the listener before anything else runs.
2. **`ActivityTrackingOptions`** is set on the logging factory in [Program.cs](../src/OrderFlow/Program.cs):

   ```csharp
   const ActivityTrackingOptions activityTracking =
       ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId | ActivityTrackingOptions.ParentId;

   builder.Logging.Configure(loggerOptions => loggerOptions.ActivityTrackingOptions = activityTracking);
   ```

`OrderProcessor` starts one activity per order (`Telemetry.Source.StartActivity("process-order")`). Every
record written during that order therefore shares a `TraceId`, which is what lets a tracing or logging
backend join the order's logs to its trace.

**Observed formats:** `TraceId` is 32 hexadecimal characters, `SpanId` is 16, and `ParentId` is all
zeros because each order's activity is a root.

### 4.1 Two kinds of correlation

| Identifier | Audience | Source |
| --- | --- | --- |
| `TraceId` / `SpanId` | Tools: tracing UIs, log-to-trace links | Activity |
| `CorrelationId` (`corr-ord-1004`) | People: support tickets, customer calls | Business-level scope |

Use both. Tooling identifiers are reliable but opaque; a business identifier can be quoted in an email.

---

## 5. Exceptions

- The **first** `Exception` parameter is passed as the record's exception and appears in the
  `Exception` field; it is **not** part of `State` and must not be a placeholder
  ([03 - section 6](03-loggermessage-reference.md#6-exceptions)).
- A **second** exception is an ordinary argument and appears in `State`. `4007 CircuitBreakerOpened` and
  `6005 CompensationFailed` use this; the full JSON of `4007` is in
  [03 - section 3.1](03-loggermessage-reference.md#31-two-exceptions-in-one-record).
- Exceptions rendered into a template (as `{FallbackError}` is) become a string produced by
  `Exception.ToString()`, including the stack trace if one exists. Be aware of its size.

---

## 6. Personal data and secrets

Logs are copied to backends, retained for months, searched by many people and sometimes shared with
vendors. Treat everything written to a log as potentially public inside the company.

| Never log | What this project does |
| --- | --- |
| Passwords, tokens, API keys, connection strings | None are handled |
| Full card numbers | `Order.MaskedCard` holds a pre-masked value (`****-****-****-4242`); only that reaches `AuthorizationStarted` |
| Email addresses and other direct identifiers | `CustomerEmail` is validated but **never logged**. The `EMAIL_INVALID` issue logs a fixed description, not the address |
| Raw request or response bodies | Not logged |

> **Warning** - Exception messages and `ToString()` of domain objects are the usual way data leaks into
> logs by accident. Review what a type prints before passing it as an argument.

### 6.1 Classification and redaction

For data that must be logged but must not appear in clear text, .NET provides a compliance stack. Per
the logging documentation **[R1]** you classify the sensitive argument with an attribute on the log
method's parameter, register a *redactor* for each classification in dependency injection, and enable
redaction on the logging builder; the logged value is then erased, masked or hashed according to the
redactor. Data classification and redaction are described in **[R14]**. This project does **not**
implement redaction; it avoids logging the data instead, which is the safer default.

**Recommendation.** Prefer not logging sensitive values. Use redaction where the value is genuinely
needed for diagnosis, and review the output to confirm nothing leaks.

---

## 7. Plain text versus JSON

The same event, `2003`, in both formats. Plain text is for a person at a terminal; JSON is for a
pipeline.

**Plain text (simple console):**

```text
warn: OrderFlow.Services.OrderValidator[2003]
      => SpanId:7a26e8d57de71ec9, TraceId:e88167e996742f531d248fb4d715920a, ParentId:0000000000000000 => BatchId=BATCH-20261122-143603, BatchSize=7 => OrderId=ORD-1002, CustomerId=CUST-9001, CorrelationId=corr-ord-1002 => Stage=validate, StageIndex=1
      Validation issue QTY_INVALID on order ORD-1002, field Lines[SKU-HUB-2].Quantity: Quantity 0 must be greater than zero.
```

**JSON console:** the record in section 1.

| | Plain text | JSON |
| --- | --- | --- |
| Best for | Local development | Log shippers and backends |
| Typed fields | No | Yes |
| Event **name** | Not shown | Not shown by the console formatter |
| Scopes | Concatenated into one line | Array of objects |
| Selected by | `OrderFlow:Formatter = simple` | `OrderFlow:Formatter = json` |

> **Note** - The structured data exists in both cases; only the *presentation* differs. Backends that
> consume the `ILogger` pipeline directly do not need JSON on the console at all. See
> [11](11-azure-functions-and-new-relic.md).

---

## 8. Exercises

> **Exercise 1 - read a record.** Run `dotnet run --project src/OrderFlow -- --formatter json`. Pick any `3003` record and
> identify its `State` keys, its `{OriginalFormat}` and its four scopes.

> **Exercise 2 - add a property.** Add `{Warehouse}` to the template of `InsufficientStock` and a
> matching `warehouse` parameter, update the call in `InventoryService`, and confirm the new key appears in
> `State`. Which diagnostic would you see if you added the placeholder but forgot the parameter?
> (`SYSLIB1014`, an error.)

> **Exercise 3 - scope or argument?** `PaymentGateway` opens an `Attempt` scope but also passes `{Attempt}`
> to `AuthorizationAttemptCompleted`. Explain why both exist. (The scope tags *other* records during the
> attempt, such as the latency probe; the argument keeps the completion record self-contained.)

> **Exercise 4 - break correlation.** In a scratch copy, comment out `Telemetry.RegisterListener()` in
> `Program.cs` and run with `--formatter json`. **Observed** result: the build still succeeds, and the
> scopes of every record lose the leading `SpanId`/`TraceId`/`ParentId` entry entirely (an `2000`
> record then starts with the `BatchId` scope). Nothing warns you, which is why correlation should be
> covered by a test or a startup check.

> **Exercise 5 - leak check.** Search the whole JSON run output for `example.com`. **Observed:** zero
> matches, because no template references the customer email. Add the email to a log template and
> repeat. What would a reviewer say?

Next: [07 - Configuration, filtering and sampling](07-configuration-filtering-sampling.md)
