# 10 - Testing Log Output

[Documentation home](README.md) · Previous: [09 Enterprise guidelines](09-enterprise-guidelines.md) · Next: [11 Azure Functions and New Relic](11-azure-functions-and-new-relic.md)

When alerts, dashboards and runbooks key on event ids, your log output is an **interface**, and
interfaces get tests. This module shows how to assert on event id, name, level and message with
`FakeLogger`, how to test a whole service, how to pin the events your alerts depend on, and how to write
the registry contract test that closes the compiler gap documented in
[04](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id).

**All examples use [TUnit](https://tunit.dev).** TUnit is a source-generated test framework built on
Microsoft.Testing.Platform, with awaited, fluent assertions and `[Arguments]` for data-driven tests
**[R27][R28]**. This tutorial uses it exclusively.

> **Status of this repository.** The sample project has **no test project**. Every test in this module
> was written, compiled and run against a copy of the sample in a scratch solution: **17 tests, all
> passing**. Three of them were then shown to **fail** when the contract was deliberately broken (a shared
> event id, a renamed method). Adding a test project to the repository is [Exercise 1](#8-exercises).

---

## Table of contents

1. [What to test](#1-what-to-test)
2. [Setting up](#2-setting-up)
3. [Test 1: a single log method](#3-test-1-a-single-log-method)
4. [Test 2: a service's logging behaviour](#4-test-2-a-services-logging-behaviour)
5. [Test 3: the registry contract](#5-test-3-the-registry-contract)
6. [Testing with dependency injection](#6-testing-with-dependency-injection)
7. [What not to test](#7-what-not-to-test)
8. [Exercises](#8-exercises)

---

## 1. What to test

| Layer | Question | Assert on |
| --- | --- | --- |
| A log method | Does it write the event it claims to? | `Id.Id`, `Id.Name`, `Level`, `Message` or state |
| A service | Does it log the right events for a scenario? | Which ids appear, in what number, at what level |
| The registry | Is the contract internally consistent? | Unique ids and names; every annotated id is registered |
| The alert-bearing events | Will a rename or edit silently break an alert? | The exact `(id, name, level)` of each, as literals |
| The pipeline | Can the app emit what operations expect? | The audit report ([08](08-observability-and-audit.md)) in a smoke test |

Test the **contract** (id, name, level, key state) rather than prose. Message wording should be free to
improve; see [section 7](#7-what-not-to-test).

---

## 2. Setting up

Microsoft ships a fake logger for tests in the `Microsoft.Extensions.Diagnostics.Testing` package. It
captures everything logged to it and lets you inspect it, and is intended for unit tests **[R13]**.

### 2.1 The test project

A TUnit test project is an **executable** that references the `TUnit` package, which contains the test
framework, the assertion library and the test runner **[R27]**. This is the project file that was
verified:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="TUnit" Version="1.*" />
    <PackageReference Include="Microsoft.Extensions.Diagnostics.Testing" Version="10.*" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/OrderFlow/OrderFlow.csproj" />
  </ItemGroup>
</Project>
```

Save it as `tests/OrderFlow.Tests/OrderFlow.Tests.csproj`. The documented route to a starting project is
`dotnet new install TUnit.Templates` followed by `dotnet new TUnit` **[R27]**; template short names are
case-sensitive.

> **Note - why this layout avoids the root-project glob trap.** A project's default `**/*.cs` glob matches
> every `.cs` file at or below the project file's own directory. Here the application project lives in
> `src/OrderFlow/` and the tests live in the sibling `tests/` folder, so the app's glob never reaches the
> test files and no exclusion is needed. **If you instead keep the application project at the repository
> root** (so `tests/` sits *inside* its directory), that same glob compiles the test files into the
> application: **Observed** in an earlier root-level layout, building then failed with **33 errors**
> (`The type or namespace name 'Test' could not be found`). The one-line fix in that case is
> `<Compile Remove="tests/**" />` in the application project — but the `src`/`tests` split used here is the
> simpler cure and the reason this project needs no such exclusion.

**Versions resolved during verification:** `TUnit` 1.87.12, `Microsoft.Testing.Platform.MSBuild` 2.5.3,
`Microsoft.Extensions.Diagnostics.Testing` 10.11.1, on SDK 11.0.100.

The `TUnit` package adds global `using` directives for its own namespaces, so test files need no `using
TUnit...` lines **[R27]**. An executable test project may reference the sample's `Exe` project directly;
**Observed** to build and run.

### 2.2 Opt in to the Microsoft.Testing.Platform mode of `dotnet test`

TUnit is built entirely on Microsoft.Testing.Platform and does not support VSTest. On the .NET 10 SDK and
later, `dotnet test` therefore needs a `global.json` at or above the test project **[R27]**:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

**Observed:** without that file, `dotnet test` fails at build with this message:

```text
error : Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK
and later. If you use dotnet test, you should opt-in to the new dotnet test experience.
For more information, see https://aka.ms/dotnet-test-mtp-error
```

### 2.3 Running the tests

```bash
dotnet test
```

Because the test project is an executable, you can also run it directly:

```bash
dotnet run --project tests/OrderFlow.Tests
```

**Observed** result of a passing run:

```text
Test run summary: Passed!
  total: 17
  failed: 0
  succeeded: 17
  skipped: 0
```

Selecting tests uses a **tree-node filter** whose path is `/Assembly/Namespace/Class/Test`
**(Observed)**:

```bash
dotnet run --project tests/OrderFlow.Tests -- --treenode-filter "/*/*/ScenarioTests/*"
```

| Filter | Tests selected |
| --- | ---: |
| `/*/*/ScenarioTests/*` | 8 (seven data rows and one more test) |
| `/*/*/ScenarioTests/Order_EndsWithTheExpectedOutcomeAndSeverity` | 7 (the data rows of one method) |

> **Warning** - Everything after `--` goes to the **test application**, not to `dotnet`. **Observed:**
> `dotnet run --nologo` handed `--nologo` to TUnit, which printed its option help instead of running
> tests. Put `dotnet` options before the `--`.

A failing run ends with a non-zero process exit code (**Observed:** `2`, with the line "At least one test
failed"), which is what a CI step needs. A `dotnet run` of the test project also printed a Microsoft Testing
Platform telemetry notice; it names the environment variables `TESTINGPLATFORM_TELEMETRY_OPTOUT` and
`DOTNET_CLI_TELEMETRY_OPTOUT` for opting out.

### 2.4 TUnit habits used in this module

| Habit | Detail |
| --- | --- |
| `[Test]` on a `public async Task` | No attribute is needed on the class **[R27]** |
| **Assertions are awaited** | `await Assert.That(actual).IsEqualTo(expected)`: every assertion returns a `Task` **[R27]**. **Observed:** forgetting `await` is a **build error**, `TUnitAssertions0002: Assert statements must be awaited - all TUnit assertions return Task` |
| `Assert.Multiple()` | Groups assertions so every failure is reported, not just the first ([section 3](#3-test-1-a-single-log-method)) |
| `[Arguments(...)]` | One method, many data rows: each row is a separate test ([section 4.1](#41-data-driven-scenarios-with-arguments)) |
| Parallel by default | TUnit runs tests in parallel by default **[R28]**. Every test here builds its own `FakeLogger`, so none shares state |
| Namespace caveat | The runner's entry point is generated in the project's **root namespace**, which can hide a class of the same name from a `using` at the top of the file; the documented fix is to put the `using` inside the namespace **[R27]**. It did not occur here because the sample's types live in sub-namespaces |

### 2.5 The pieces from `FakeLogger` you will use

| Type | Role | Evidence |
| --- | --- | --- |
| `FakeLogger` / `FakeLogger<T>` | An `ILogger` that records instead of writing | **[R13]**; both used below |
| `FakeLogCollector` | Where records accumulate: `LatestRecord`, `GetSnapshot()`, `Count` | **Observed** |
| `FakeLogRecord` | One captured record: `Id` (an `EventId`), `Level`, `Message`, `StructuredState`, `Exception` | **Observed** |
| `AddFakeLogging(...)` / `GetFakeLogCollector()` | The same, through dependency injection | **[R13]**; used in [section 6](#6-testing-with-dependency-injection) |

The record carries more (for example the scopes); see **[R13]** for the full surface.

---

## 3. Test 1: a single log method

The smallest useful test: call one generated method and check the event it produced.

```csharp
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using OrderFlow.Diagnostics;

namespace OrderFlow.Tests;

public sealed class LoggingContractTests
{
    [Test]
    public async Task ValidationSucceeded_WritesEvent2005AtInformation()
    {
        // Arrange
        FakeLogger logger = new();
        IntakeLog log = new(logger);

        // Act
        log.ValidationSucceeded("ORD-1");

        // Assert
        FakeLogRecord record = logger.Collector.LatestRecord;
        using (Assert.Multiple())
        {
            await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.ValidationSucceeded);
            await Assert.That(record.Id.Name).IsEqualTo("ValidationSucceeded");
            await Assert.That(record.Level).IsEqualTo(LogLevel.Information);
            await Assert.That(record.Message).IsEqualTo("Order ORD-1 passed validation");
        }
    }
}
```

This works because the log class is just a facade over an `ILogger`: handing it a `FakeLogger` captures
everything it writes. `Assert.Multiple()` makes a failing run report **all** the mismatched fields at once
instead of stopping at the first.

### 3.1 Why the name is a string literal

The name assertion uses `"ValidationSucceeded"`, **not** `nameof(IntakeLog.ValidationSucceeded)`. This is
deliberate and was checked. The event name is derived with `nameof` in the attribute
([04 - section 4.3](04-event-ids-and-naming.md#43-the-trade-off-of-nameof)), so if the test also used
`nameof`, an IDE rename would update **both** and nothing would fail. A literal pins the contract.
**Observed:** with the assertion written as `nameof(IntakeLog.ValidationSucceeded)` and the same rename
applied (declaration, attribute, callers and the test's own `nameof`), the build succeeded and all
17 tests still passed.

**Observed** with a simulated IDE rename (the method renamed to `ValidationPassed`, its `nameof` and all
call sites updated, the constant untouched): the project still compiled, and exactly one test failed:

```text
failed ValidationSucceeded_WritesEvent2005AtInformation (57ms)
  [Test Failure] AssertionException: Expected to be equal to "ValidationSucceeded"
but received "ValidationPassed"
at Assert.That(record.Id.Name).IsEqualTo("ValidationSucceeded")
```

Test run summary: `total: 12, failed: 1, succeeded: 11` (the suite had 12 tests at that point).

**Observed** (and expected): the registry uniqueness test in [section 5](#5-test-3-the-registry-contract) stays
green under a rename, because renamed ids and names are still unique. Only a literal assertion detects
a rename.

**Observed** from the structured state of such a record: it contains the placeholders **and** the
original template, for example `OrderId=ORD-1` and `{OriginalFormat}=...`. **Do not assert on the order
of the state entries**: in a two-placeholder method the order matched neither the parameter nor the template
order.

---

## 4. Test 2: a service's logging behaviour

To test what a service logs for a scenario, give it a `FakeLogger<T>`. `FakeLogger<T>` sets the category
to the type name, exactly like the injected `ILogger<T>` in production.

```csharp
[Test]
public async Task Validator_RejectsInvalidOrder_WithFiveIssuesThenARejection()
{
    // Arrange
    FakeLogger<OrderValidator> logger = new();
    OrderValidator validator = new(logger, Options.Create(new OrderFlowOptions()));
    Order invalid = SampleOrders.All.Single(order => order.OrderId == "ORD-1002");

    // Act
    ValidationResult result = validator.Validate(invalid);

    // Assert
    await Assert.That(result.IsValid).IsFalse();

    IReadOnlyList<FakeLogRecord> records = logger.Collector.GetSnapshot();
    await Assert.That(records.Count(r => r.Id.Id == LogEvents.Intake.ValidationIssueFound)).IsEqualTo(5);

    FakeLogRecord rejection = await Assert.That(records.Where(r => r.Id.Id == LogEvents.Intake.OrderRejected)).HasSingleItem();
    await Assert.That(rejection.Level).IsEqualTo(LogLevel.Warning);
    await Assert.That(rejection.Id.Name).IsEqualTo("OrderRejectedByValidation");
    await Assert.That(records).DoesNotContain(r => r.Id.Id == LogEvents.Intake.ValidationSucceeded);
}
```

(Needs `using Microsoft.Extensions.Options;` and the `OrderFlow.Infrastructure`, `OrderFlow.Models` and
`OrderFlow.Services` namespaces.)

Two TUnit features carry this test **[R28]**:

- `HasSingleItem()` asserts that a collection has exactly one item **and returns it**, so you can keep
  asserting on that record.
- `DoesNotContain(predicate)` asserts that no item matches.

It states the *behaviour* in terms of the contract: five issues, then one rejection at `Warning`, and no
success event. The scenario data comes from the same `SampleOrders` the application uses, so the documented
sequence in [05 - section 4.1](05-architecture-and-walkthrough.md#41-captured-event-sequences) and the test agree.

### 4.1 Data-driven scenarios with `[Arguments]`

The sample's seven orders are a scenario table, which is exactly what `[Arguments]` is for. Each row below
becomes its own test, with its own result. This test runs the **whole pipeline** for one order and asserts
the terminal status and the severity of the single `6003 OrderOutcomeRecorded` record
([05 - section 3.4](05-architecture-and-walkthrough.md#34-terminal-outcome-and-severity)):

```csharp
public sealed class ScenarioTests
{
    [Test]
    [Arguments("ORD-1001", OrderStatus.Completed, LogLevel.Information)]
    [Arguments("ORD-1002", OrderStatus.Rejected, LogLevel.Warning)]
    [Arguments("ORD-1003", OrderStatus.Backordered, LogLevel.Warning)]
    [Arguments("ORD-1004", OrderStatus.Completed, LogLevel.Information)]
    [Arguments("ORD-1005", OrderStatus.PaymentDeclined, LogLevel.Error)]
    [Arguments("ORD-1006", OrderStatus.Failed, LogLevel.Critical)]
    [Arguments("ORD-1007", OrderStatus.Failed, LogLevel.Critical)]
    public async Task Order_EndsWithTheExpectedOutcomeAndSeverity(
        string orderId, OrderStatus expectedStatus, LogLevel expectedLevel)
    {
        // Arrange
        IOptions<OrderFlowOptions> options = Options.Create(new OrderFlowOptions());
        FakeLogger<OrderProcessor> logger = new();
        OrderProcessor processor = new(
            logger,
            new OrderValidator(new FakeLogger<OrderValidator>(), options),
            new InventoryService(new FakeLogger<InventoryService>(), new JitterSource(options)),
            new PaymentGateway(new FakeLogger<PaymentGateway>(), options, new JitterSource(options)),
            new ShippingService(new FakeLogger<ShippingService>(), new JitterSource(options)));
        Order order = SampleOrders.All.Single(o => o.OrderId == orderId);

        // Act
        OrderOutcome outcome = await processor.ProcessAsync(order, "BATCH-TEST", CancellationToken.None);

        // Assert
        await Assert.That(outcome.Status).IsEqualTo(expectedStatus);

        FakeLogRecord summary = await Assert
            .That(logger.Collector.GetSnapshot().Where(r => r.Id.Id == LogEvents.Pipeline.OrderOutcomeRecorded))
            .HasSingleItem();
        await Assert.That(summary.Level).IsEqualTo(expectedLevel);
    }
}
```

**Observed:** all seven rows pass. The test also pins down the dynamic-level behaviour of `6003`
([03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)): one event id, four
severities, each tied to a terminal status.

### 4.2 Testing an alert-bearing event: `4007`

For the event your team would page on, assert the id, the level and the exception together:

```csharp
[Test]
public async Task GatewayDown_OpensTheCircuit_AndLogsEvent4007AtCritical()
{
    // Arrange
    IOptions<OrderFlowOptions> options = Options.Create(new OrderFlowOptions());
    FakeLogger<PaymentGateway> logger = new();
    PaymentGateway gateway = new(logger, options, new JitterSource(options));
    Order order = SampleOrders.All.Single(o => o.OrderId == "ORD-1007");

    // Act
    PaymentResult result = await gateway.AuthorizeAsync(order, CancellationToken.None);

    // Assert
    await Assert.That(result.IsApproved).IsFalse();

    FakeLogRecord record = await Assert
        .That(logger.Collector.GetSnapshot().Where(r => r.Id.Id == LogEvents.Payment.CircuitBreakerOpened))
        .HasSingleItem();
    await Assert.That(record.Level).IsEqualTo(LogLevel.Critical);
    await Assert.That(record.Exception).IsTypeOf<TimeoutException>();
}
```

`IsTypeOf<T>()` asserts the runtime type of the captured exception. **Observed:** passes.

---

## 5. Test 3: the registry contract

This is the test that closes the gap found in [04 - section 7](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id):
the compiler does not stop two methods sharing an event id, so a test must. It uses reflection to read
`LoggerMessageAttribute`, which is retained in metadata.

```csharp
[Test]
public async Task EveryLoggerMessage_HasAUniqueRegisteredEventIdAndName()
{
    // Arrange
    const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic |
                             BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    var annotated = typeof(LogEvents).Assembly.GetTypes()
        .SelectMany(type => type.GetMethods(all))
        .Select(method => (Method: method, Attribute: method.GetCustomAttribute<LoggerMessageAttribute>()))
        .Where(item => item.Attribute is not null)
        .Select(item => (item.Method, Attribute: item.Attribute!))
        .ToList();

    // Assert
    await Assert.That(annotated).Count().IsEqualTo(LogEventCatalog.Count);
    await Assert.That(annotated.Select(item => item.Attribute.EventId).ToList()).HasDistinctItems();
    await Assert.That(annotated.Select(item => item.Attribute.EventName).ToList()).HasDistinctItems();
    await Assert.That(annotated).All(item => LogEventCatalog.Find(item.Attribute.EventId) is not null);
}
```

The four assertions mean:

| Assertion | Catches |
| --- | --- |
| `Count().IsEqualTo(LogEventCatalog.Count)` | A registered id with no method, or a method with no registered id |
| `HasDistinctItems()` over the ids | Two methods sharing an id (the compiler gap) |
| `HasDistinctItems()` over the names | Two methods sharing a name, including **across classes** (the compiler checks only within a class: `SYSLIB1025` **[R10]**) |
| `All(item => ... is not null)` | A literal or constant that is not in the registry |

**Observed against this repository:** the test passes (57 methods, 57 ids, 57 names).

### 5.1 Proof that it can fail

A test that cannot fail proves nothing. In the scratch copy, one method was changed to reference the same
constant as another (`RetryScheduled` given `EventId = LogEvents.Payment.PaymentApproved`):

| Step | Result |
| --- | --- |
| Compile | **Succeeds**, `0 Warning(s)`: the gap from [04](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id) |
| `dotnet test` | `total: 12, failed: 1, succeeded: 11`; process exit code `2` (the suite had 12 tests when this mutation was run; the pinned-event rows of section 5.2 were added afterwards) |

and TUnit's failure message names the offending value:

```text
failed EveryLoggerMessage_HasAUniqueRegisteredEventIdAndName (68ms)
  [Test Failure] AssertionException: Expected to have distinct items
but duplicate item found at index 39: 4003
at Assert.That(annotated.Select(item => item.Attribute.EventId).ToList()).HasDistinctItems()
```

`4003` is `PaymentApproved`, the id that was duplicated. (The index depends on reflection order and is not
meaningful by itself; the value is.) The change was then reverted and all tests passed again.

> **Note** - If you follow the governance rule of keeping **retired** constants in the registry
> ([04 - section 8](04-event-ids-and-naming.md#8-governance-rules)), the first assertion
> (`Count().IsEqualTo(LogEventCatalog.Count)`) will fail, because a retired constant has no method. Replace
> it with an explicit allow-list of retired ids.

### 5.2 Pinning the events your alerts depend on

Uniqueness does not catch a **rename** ([section 3.1](#31-why-the-name-is-a-string-literal)). For the events
that operations rely on, pin the exact `(id, name, level)` with literals. This is a natural `[Arguments]`
test:

```csharp
public sealed class PinnedEventTests
{
    [Test]
    [Arguments(2004, "OrderRejectedByValidation", LogLevel.Warning)]
    [Arguments(4004, "PaymentDeclinedByIssuer", LogLevel.Error)]
    [Arguments(4007, "CircuitBreakerOpened", LogLevel.Critical)]
    [Arguments(6005, "CompensationFailed", LogLevel.Error)]
    [Arguments(6006, "UnexpectedPipelineError", LogLevel.Critical)]
    public async Task AlertBearingEvents_KeepTheirIdNameAndLevel(int eventId, string eventName, LogLevel level)
    {
        // Arrange
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic |
                                 BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        LoggerMessageAttribute attribute = typeof(LogEvents).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(all))
            .Select(method => method.GetCustomAttribute<LoggerMessageAttribute>())
            .Where(candidate => candidate is not null && candidate.EventId == eventId)
            .Single()!;

        // Assert: literals on purpose, so that renaming a method fails here
        await Assert.That(attribute.EventName).IsEqualTo(eventName);
        await Assert.That(attribute.Level).IsEqualTo(level);
    }
}
```

**Observed:** passes. Then `PaymentLog.CircuitBreakerOpened` was renamed to `CircuitOpened` (as an IDE rename
would, updating `nameof` and the caller). The project compiled with `0 Error(s)`, the other 16 tests passed, and
exactly **one data row** failed, identified by its arguments:

```text
failed AlertBearingEvents_KeepTheirIdNameAndLevel(4007, CircuitBreakerOpened, Critical) (44ms)
  [Test Failure] AssertionException: Expected to be equal to "CircuitBreakerOpened"
but received "CircuitOpened"
at Assert.That(attribute.EventName).IsEqualTo(eventName)
```

The failing row's name carries the id, name and level, so the failure tells an engineer which alert is
affected without opening the test. **Recommendation:** keep this list short and limited to events with
an alert, a dashboard or a runbook; every entry is a deliberate promise.

---

## 6. Testing with dependency injection

When the code under test resolves its loggers from a container, register the fake provider and read the
collector back from the service provider:

```csharp
[Test]
public async Task FakeLogging_CollectsRecordsFromTheContainerLogger()
{
    // Arrange
    ServiceCollection services = new();
    services.AddLogging(builder => builder.AddFakeLogging(options => options.FilteredLevels.Add(LogLevel.Information)));
    using ServiceProvider provider = services.BuildServiceProvider();

    ILogger<DiTests> logger = provider.GetRequiredService<ILogger<DiTests>>();

    // Act
    new IntakeLog(logger).ValidationSucceeded("ORD-9");
    logger.LogDebug("filtered out");

    // Assert
    FakeLogCollector collector = provider.GetFakeLogCollector();
    FakeLogRecord record = await Assert.That(collector.GetSnapshot()).HasSingleItem();
    await Assert.That(record.Id.Id).IsEqualTo(LogEvents.Intake.ValidationSucceeded);
}
```

**Observed:** passes. `FilteredLevels` restricted capture to the listed level, so the `Debug` record was
not collected. (Needs `using Microsoft.Extensions.DependencyInjection;`, and the snippet assumes it lives
in a class named `DiTests`.)

---

## 7. What not to test

| Avoid | Why | Do instead |
| --- | --- | --- |
| Asserting the whole message text everywhere | Wording should be free to improve; every edit would break tests | Assert id, name, level and key state; assert text only where it is itself a contract |
| Asserting a name with `nameof(...)` | An IDE rename updates the test with the code, so it can never fail ([section 3.1](#31-why-the-name-is-a-string-literal)) | Use a string literal for names you want to protect |
| Asserting the order of state entries | **Observed** to differ from parameter and template order | Look up by key |
| Testing the framework | You are not testing `ILogger` or the generator | Test your definitions and your behaviour |
| One giant test of the full run | Hard to diagnose | Small tests per method and scenario; use `[Arguments]` for tables; use the audit smoke test ([08 - section 8](08-observability-and-audit.md#8-using-the-idea-in-practice)) for the whole |
| Depending on timing or on interleaving of threads | `1003` and `1004` can appear in either order ([02 - section 7](02-getting-started.md#7-reproducibility-and-exit-codes)) | Assert on sets or counts |
| Sharing mutable state between tests | TUnit runs tests in parallel by default **[R28]** | Build a fresh `FakeLogger` per test, as above |

---

## 8. Exercises

> **Exercise 1 - add the test project.** Create `tests/OrderFlow.Tests` with the project file in section 2.1
> (because the application project lives in `src/OrderFlow/`, no `<Compile Remove>` is needed; see the note
> in section 2.1), put the `global.json` from section 2.2 at the repository root, add the project to
> `OrderFlow.slnx` (`dotnet sln add`), and port the tests above. Run `dotnet test` and confirm that the
> tests pass.

> **Exercise 2 - mutate and watch.** Give two methods the same event id constant and run the tests.
> Confirm that the compiler is silent and that `HasDistinctItems()` names the duplicated value.

> **Exercise 3 - pin your own alert.** Add a row to `PinnedEventTests` for an event your team would page
> on. Rename its method and watch only that row fail.

> **Exercise 4 - the `nameof` trap.** Change the name assertion in Test 1 from `"ValidationSucceeded"` to
> `nameof(IntakeLog.ValidationSucceeded)`, then rename the method with your IDE's refactoring. Confirm the
> test still passes. Why is that a problem? Change it back.

> **Exercise 5 - data-driven validation.** `ORD-1002` produces five issue codes: `QTY_INVALID`,
> `PRICE_INVALID`, `EMAIL_INVALID`, `CURRENCY_INVALID` and `ADDRESS_INCOMPLETE`. Write an `[Arguments]` test
> that asserts each code appears exactly once among the `2003` records' `Code` state.

> **Exercise 6 - retired ids.** Add a retired constant to the registry with a comment and update the
> registry test with an allow-list so that it still passes.

Next: [11 - Azure Functions and New Relic](11-azure-functions-and-new-relic.md)
