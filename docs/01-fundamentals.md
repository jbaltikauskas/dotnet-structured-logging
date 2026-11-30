# 01 - Fundamentals of Source-Generated Logging

[Documentation home](README.md) · Next: [02 Getting started](02-getting-started.md)

This module explains why .NET offers compile-time logging, what the generator actually produces, and
how it compares with the older approaches. By the end you should be able to read generated logging
code and explain each part of it.

---

## Table of contents

1. [The problem with classic logging calls](#1-the-problem-with-classic-logging-calls)
2. [The solution: generate the plumbing at compile time](#2-the-solution-generate-the-plumbing-at-compile-time)
3. [What the generator emits](#3-what-the-generator-emits)
4. [Comparing the three approaches](#4-comparing-the-three-approaches)
5. [Benefits beyond speed](#5-benefits-beyond-speed)
6. [When to use it and when not to](#6-when-to-use-it-and-when-not-to)
7. [Glossary](#7-glossary)
8. [Exercises](#8-exercises)
9. [Key takeaways](#9-key-takeaways)

---

## 1. The problem with classic logging calls

The familiar extension methods are convenient:

```csharp
logger.LogInformation("Reservation {ReservationId} created for order {OrderId}", reservationId, orderId);
```

They have costs that are invisible in a small application and significant in a hot path or a
high-volume service. Microsoft's guidance identifies three **[R2]**:

| Cost | What happens | Why it matters |
| --- | --- | --- |
| **Boxing** | Value-type arguments such as `int` or `DateTimeOffset` are converted to `object` | Allocations on every call, even when the message is later discarded |
| **Template parsing** | The message template (the named format string) is parsed every time a message is written | CPU spent re-discovering the same placeholders on every call |
| **Argument array** | The arguments travel in a `params object[]` | One more allocation per call |

A call is also **unvalidated**: nothing checks that `{OrderId}` matches an argument, that the same
event id is not used twice, or that an exception is not accidentally formatted into the text.

> **Note** - A manual `if (logger.IsEnabled(LogLevel.Debug))` guard avoids boxing and the argument
> array when the level is off **[R2]**, but you have to remember to write it at every call site.

---

## 2. The solution: generate the plumbing at compile time

With source generation you declare *what* to log and let the compiler write *how*:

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

Source: [InventoryLog.cs](../src/OrderFlow/Diagnostics/InventoryLog.cs)

You write a `partial` method with no body and decorate it with `[LoggerMessage]`. When the project
compiles, a source generator that ships with the logging abstractions package produces the
implementation. The call site is an ordinary strongly typed method call:

```csharp
_log.StockLookupStarted(order.OrderId, order.Lines.Count, warehouse);
```

**Observed:** in this repository the generator announces itself as `Microsoft.Extensions.Logging.Generators`
version `11.0.15.3018`, produced when compiling against `Microsoft.Extensions.Logging.Abstractions 11.0.0`.

---

## 3. What the generator emits

You can read the output yourself (see [Exercise 1](#8-exercises)). This is the real generated code for
`StockLookupStarted`, with the `global::` qualifiers and attributes removed for readability.

### 3.1 A method with a fixed level

```csharp
partial class InventoryLog
{
    private static readonly Action<ILogger, string, int, string, Exception?> __StockLookupStartedCallback =
        LoggerMessage.Define<string, int, string>(
            LogLevel.Debug,
            new EventId(3000, "StockLookupStarted"),
            "Stock lookup started for order {OrderId} across {SkuCount} skus in warehouse {Warehouse}",
            new LogDefineOptions() { SkipEnabledCheck = true });

    public partial void StockLookupStarted(string orderId, int skuCount, string warehouse)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            __StockLookupStartedCallback(logger, orderId, skuCount, warehouse, null);
        }
    }
}
```

Reading it from the top:

| Piece | Purpose |
| --- | --- |
| `static readonly Action<...>` | A delegate created **once**, when the type is first used. The template is parsed at that moment, not per call |
| `LoggerMessage.Define<string, int, string>` | The framework primitive that builds a cached, strongly typed delegate. The type arguments are why no boxing occurs |
| `new EventId(3000, "StockLookupStarted")` | The event id and name you declared in the attribute |
| `SkipEnabledCheck = true` | Tells `Define` not to repeat the level check, because the generated method does it itself |
| `if (logger.IsEnabled(...))` | The level guard you would otherwise write by hand |
| `logger` | Taken from the **primary constructor parameter**. A class with an `ILogger` field would use `_logger` instead |

### 3.2 A method with a dynamic level

When the attribute omits `Level` and the method takes a `LogLevel` parameter, the level is only known
at run time, so a fixed `Define` delegate cannot be used. The generator emits a small value-type
holder for the arguments instead:

```csharp
public partial void HighValueOrderFlagged(
    LogLevel level, string orderId, decimal total, string currency, decimal threshold)
{
    if (_logger.IsEnabled(level))
    {
        _logger.Log(
            level,
            new EventId(2007, "HighValueOrderFlagged"),
            new __HighValueOrderFlaggedStruct(orderId, total, currency, threshold),
            null,
            __HighValueOrderFlaggedStruct.Format);
    }
}
```

The holder is a `readonly struct` that implements `IReadOnlyList<KeyValuePair<string, object?>>`,
which is the shape structured logging providers enumerate to find your named properties.

### 3.3 More than six arguments

`LoggerMessage.Define` supports a maximum of six arguments **[R1]**, but the generator does not. In this
repository four methods use the generated struct path: three because they use a dynamic level
(`HighValueOrderFlagged`, `AuthorizationAttemptCompleted`, `OrderOutcomeRecorded`) and one because it
takes seven arguments (`BatchCompleted`). **Observed** by listing the `__*Struct` types in the
generated file.

### 3.4 Where the generated code lives

The generator output is compiled into your assembly but is not stored in your source tree. Section 6
of [02 Getting started](02-getting-started.md#6-inspecting-the-generated-code) shows how to write it to
disk.

---

## 4. Comparing the three approaches

| Aspect | Extension methods (`LogInformation`) | `LoggerMessage.Define` | `[LoggerMessage]` source generation |
| --- | --- | --- | --- |
| Boxing of value types | Yes **[R2]** | No **[R2]** | No **[R2]** |
| Template parsing | On every call **[R2]** | Once, when defined **[R2]** | Once, plus compile-time validation **[R1]** |
| Maximum arguments | Practically unlimited | Six **[R1]** | Arbitrary **[R1]** |
| Dynamic log level | Yes | Not on its own **[R1]** | Yes **[R1]** |
| Boilerplate you write | One line per call | A static field, a delegate and a wrapper method | One attribute and a method signature |
| Compile-time checking | None | None | `SYSLIB1xxx` diagnostics **[R6]** |
| Level guard (`IsEnabled`) | Manual | Built in unless skipped | Generated |
| Recommended by Microsoft for new code | No | Legacy, kept for compatibility **[R2]** | Yes **[R2]** |

> **Note** - For .NET Framework and .NET Core 3.1 applications Microsoft's guidance is to continue
> using `LoggerMessage.Define` **[R2]**.

---

## 5. Benefits beyond speed

1. **The compiler validates your logging.** Mismatched placeholders, forbidden parameter patterns and
   several structural mistakes become build diagnostics **[R6]**. This project builds with
   `TreatWarningsAsErrors`, so each one stops the build. See [03 - section 8](03-loggermessage-reference.md#8-compiler-diagnostics).
2. **Log statements become a reviewable catalogue.** All messages for a component live in one class
   (`PaymentLog`, `InventoryLog`, ...) instead of being scattered through business logic.
3. **Call sites stay readable.** `logger.PaymentApproved(orderId, code, amount, currency, true, 1)` hides
   the template, level and event id, which belong to the definition and not to the caller.
4. **Event ids and names become first-class.** They are declared once, next to the message, which makes
   them usable as stable identifiers for dashboards, alerts and sampling rules
   ([04 Event IDs](04-event-ids-and-naming.md)).
5. **Structured data is preserved.** The original values are passed as typed state; only the display
   string is built, and only if the level is enabled **[R1]**.
6. **Sensitive data can be classified.** The generated methods integrate with the compliance and
   redaction libraries **[R1]**, covered in [09 - section 4](09-enterprise-guidelines.md#4-security-and-privacy).

---

## 6. When to use it and when not to

**Use it for** application and library code that targets a supported runtime: service code, background
workers, middleware, anything on a hot path, and anything whose log messages operations will build
alerts on.

**Reasonable exceptions**

| Situation | Suggestion |
| --- | --- |
| One-off scripts, throwaway tooling | `logger.LogInformation(...)` is fine |
| Targets .NET Framework or .NET Core 3.1 | Stay with `LoggerMessage.Define` **[R2]** |
| The message text is genuinely dynamic and not a template | Reconsider the design: dynamic text defeats grouping and alerting. If unavoidable, pass the text as a single argument |

**Recommendation.** In a codebase that has adopted the generator, enforce it rather than relying on
habit. A code-review rule such as "no direct `LogXxx` extension calls in application code" keeps the
event catalogue complete.

---

## 7. Glossary

| Term | Definition |
| --- | --- |
| **Source generator** | A compiler component that adds source files to a compilation at build time |
| **Partial method** | A method declared in one place without a body and implemented in another; here the generator supplies the body |
| **Message template** | A format string with named placeholders, for example `{OrderId}`, following [Message Templates](https://messagetemplates.org) **[R21]** |
| **Placeholder** | A `{Name}` token in a template. Its name becomes a property name in structured logs |
| **Structured logging** | Emitting log records as named properties plus a message, so they can be queried by field instead of searched as text |
| **Event id** | The integer `EventId.Id` that identifies a *kind* of log event |
| **Event name** | The optional `EventId.Name` string that gives the id a stable, readable label |
| **Log level** | Severity: `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical` (and `None` to disable) |
| **Category** | The name of the logger, usually the full type name, used for filtering |
| **Provider** | An `ILoggerProvider` that writes records somewhere: console, file, a backend |
| **Scope** | Ambient context attached to every record written inside a `using` block |
| **Boxing** | Wrapping a value type in an `object`, which allocates on the heap |

---

## 8. Exercises

> **Exercise 1 - read the generated code.** From the repository root run `dotnet build`
> (`src/OrderFlow/OrderFlow.csproj` already sets `EmitCompilerGeneratedFiles` and `CompilerGeneratedFilesOutputPath`;
> see [02 - section 6](02-getting-started.md#6-inspecting-the-generated-code)). Open `src/OrderFlow/obj/generated/Microsoft.Extensions.Logging.Generators/Microsoft.Extensions.Logging.Generators.LoggerMessageGenerator/LoggerMessage.g.cs`
> and find `StockLookupStarted`. Confirm that the structure matches section 3.1.

> **Exercise 2 - find the struct path.** In the same file, search for `__BatchCompletedStruct`. Count the
> parameters of `BatchCompleted` in [AppLog.cs](../src/OrderFlow/Diagnostics/AppLog.cs) and explain why this method could not use
> `LoggerMessage.Define`.

> **Exercise 3 - predict the cost.** For `StockLookupStarted`, state what is allocated when the
> `Debug` level is *disabled*. (Answer: nothing is allocated for arguments, because the generated
> guard returns before the delegate is invoked.)

---

## 9. Key takeaways

- Source-generated logging moves template parsing and argument plumbing from run time to compile time.
- You declare an attribute and a body-less partial method; the compiler writes the rest, including the level guard.
- Fixed-level methods use cached `LoggerMessage.Define` delegates; dynamic-level and many-argument methods use a generated argument struct.
- The compiler now validates your log statements, which is as valuable as the performance gain.

Next: [02 - Getting started](02-getting-started.md)
