# 12 - Troubleshooting and FAQ

[Documentation home](README.md) · Previous: [11 Azure Functions and New Relic](11-azure-functions-and-new-relic.md) · Next: [13 References](13-references.md)

A lookup for problems you are likely to meet. Most entries are **problems that actually occurred**
while building this sample and writing these documents, with the cause and the fix that were verified.

---

## Table of contents

1. [Build-time problems](#1-build-time-problems)
2. [Run-time problems](#2-run-time-problems)
3. [Output and configuration puzzles](#3-output-and-configuration-puzzles)
4. [Event id and audit puzzles](#4-event-id-and-audit-puzzles)
5. [Test problems (TUnit)](#5-test-problems-tunit)
6. [Frequently asked questions](#6-frequently-asked-questions)

---

## 1. Build-time problems

| Symptom | Cause | Fix |
| --- | --- | --- |
| `error SYSLIB1011: Logging methods cannot be generic` | Building against `Microsoft.Extensions.Logging.Abstractions 10.0.0`, whose generator rejects generic log methods. **Observed** on 2026-11-21 | Upgrade to `11.0.0`, where a generic log method compiles (**Observed**, 2026-11-22); or keep a non-generic generated method behind a generic wrapper, as `PipelineLog` does ([03 - section 7](03-loggermessage-reference.md#7-generic-log-methods)) |
| `error SYSLIB1014: Template 'X' is not provided as argument to the logging method`, plus `CS0103` and `SYSLIB1015` | A placeholder has no parameter of that name (usually a typo) | Make the placeholder and the parameter names match; the follow-on errors disappear |
| `warning SYSLIB1015: Argument 'x' is not referenced from the logging message` | A parameter has no placeholder | Add `{X}` to the template or delete the parameter |
| `warning SYSLIB1013` / `SYSLIB1002` | The first `Exception` (or the `LogLevel`) is also used as a placeholder | Remove the placeholder; the generator passes them implicitly |
| `warning SYSLIB1025: Multiple logging methods are using event name ...` | Two methods in one class share an `EventName` | Give each a unique name |
| `error SYSLIB1001` / `SYSLIB1007` / `SYSLIB1008`, often with `CS8795` | Name starts with `_` / not `void` / static method without an `ILogger` | Fix the signature; the `CS8795` ("must have an implementation part") is a consequence |
| Every warning fails the build | The project sets `TreatWarningsAsErrors` | Intentional ([05 - D6](05-architecture-and-walkthrough.md#7-design-decisions)). Fix the diagnostic instead of suppressing it |
| `CS0759` or duplicate-definition errors after emitting generated files | `CompilerGeneratedFilesOutputPath` pointed inside the source tree, so the emitted `.g.cs` files are compiled a second time | Emit under `obj/`: `<CompilerGeneratedFilesOutputPath>obj/generated</CompilerGeneratedFilesOutputPath>`, which is what `src/OrderFlow/OrderFlow.csproj` sets; **Observed** safe across repeated builds |
| `CS0182: An attribute argument must be a constant expression` on `EventId = ...` | The id is a `static readonly` field or a non-constant | Use `const int` (or an `(int)` enum cast); see [04 - section 2](04-event-ids-and-naming.md#2-the-registry) |
| Two methods share an event id and **nothing** complains | Generator `11.0.15.3018` does not emit `SYSLIB1006` (**Observed**) | Add the registry contract test ([10 - section 5](10-testing-log-output.md#5-test-3-the-registry-contract)) |

---

## 2. Run-time problems

| Symptom | Cause | Fix |
| --- | --- | --- |
| `ObjectDisposedException: Cannot access a disposed object` when logging after shutdown | `host.RunAsync()` disposes the host, and with it the logging providers, in a `finally` block, before your shutdown logs and the audit report | Use `await host.StartAsync()` then `await host.WaitForShutdownAsync()` and let a `using` declaration dispose the host afterwards ([05 - section 5](05-architecture-and-walkthrough.md#5-application-lifecycle)) |
| Process dies at startup with `TypeInitializationException` for `LogEventCatalog` and `Duplicate event id N declared as ...` | Two constants in `LogEvents` have the same value | Give one of them a new, unused number ([04 - section 5](04-event-ids-and-naming.md#5-the-catalog-check)); the failure is also logged as `1009` |
| `OptionsValidationException` at startup | An `OrderFlow` setting is out of range (`BatchSize`, `MaxPaymentAttempts`, ...) | Fix the value; `ValidateOnStart` fails fast by design |
| The trace scope (`SpanId`/`TraceId`/`ParentId`) is missing from every record | No `ActivityListener` is registered, so `StartActivity` produced nothing (**Observed**: the build is fine and nothing warns) | Keep `Telemetry.RegisterListener()` first in `Program.cs` ([06 - section 4](06-structured-logging-and-scopes.md#4-trace-correlation-with-activity)) |
| An error record has no `Stage` scope | Scopes end as the exception unwinds, before the `catch` block runs (**Observed**) | Pass anything an error record needs as an argument ([06 - section 3.4](06-structured-logging-and-scopes.md#34-a-trap-scopes-end-before-catch-blocks)) |
| Startup shows `env Production` and `appsettings.Development.json` is ignored | The default environment is `Production` | Set `DOTNET_ENVIRONMENT=Development` ([02 - section 4](02-getting-started.md#4-command-line-options)) |

---

## 3. Output and configuration puzzles

| Symptom | Cause | Fix |
| --- | --- | --- |
| `Trace` records are missing from the console although `OrderFlow` is `Trace` in the general `Logging:LogLevel` section | The console provider has its **own** section; a provider's section replaces the general one for that provider. In an early run the console's own `OrderFlow` rule was `Debug` (**Observed**) | Put the rule in `Logging:Console:LogLevel` ([07 - section 3](07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied)) |
| A change to `Logging:LogLevel:...` has no effect on the console | Same cause. **Observed:** 5 lines before and after `--Logging:LogLevel:Microsoft.Hosting.Lifetime=Error` | Change `Logging:Console:LogLevel` instead |
| `--level Warning` did nothing | An early version of the alias targeted the general `Default` key (**Observed:** 117 records at every level) | Fixed: it now targets `Logging:Console:LogLevel:OrderFlow` ([02 - section 4](02-getting-started.md#4-command-line-options)) |
| The audit report is not printed | It is written at `Information` through the console provider, so `--level Warning` hides it (**Observed:** 0 audit lines at `Warning`, 2 at `Information`) | Raise the console level, or add `Logging:Console:LogLevel:OrderFlow.Audit=Information`; verified to restore it |
| Environment-variable override does not work | Wrong separator, or on Linux the category contains periods | Use `__` between segments ([07 - section 1](07-configuration-filtering-sampling.md#1-configuration-sources)); for dotted categories use `appsettings.json` ([11 - section 2.2](11-azure-functions-and-new-relic.md#22-getting-a-logger)) |
| The JSON console shows no event name | The console formatter writes `EventId` (the number) only (**Observed**) | Read the name from a provider that carries it, or from the audit report ([04 - section 6](04-event-ids-and-naming.md#6-how-ids-surface-in-sinks)) |
| `Amount` is `119.97` in JSON but the template says `{Amount:F2}` | Format specifiers shape the **message** only; the state keeps the original typed value | Expected ([03 - section 4.2](03-loggermessage-reference.md#42-format-specifiers-and-alignment)) |
| State keys are `"OrderId"` while the parameter is `orderId` | With this generator version the key follows the **template** spelling; older documentation samples show parameter casing | Use PascalCase placeholders and do not depend on parameter-name casing ([03 - section 4.1](03-loggermessage-reference.md#41-placeholders)) |
| Float output looks odd (`2.831930E-002`) | The `{Seconds:E}` specifier is scientific notation, with `InvariantGlobalization` on | Expected; use `F3` for plain decimals |
| `1003 ApplicationReady` appears after `1004 BatchStarting` | The two are written from different threads | Expected; do not assert on their relative order |

---

## 4. Event id and audit puzzles

| Symptom | Cause | Fix |
| --- | --- | --- |
| `9006 EventIdCatalogMismatch` warning | An `OrderFlow*` category emitted an id that is not in `LogEvents` | Register the id, or remove the stray call. Framework ids (`Starting`, `Started`, ...) are excluded by design |
| Framework ids `0` to `4` appear in the audit table with no subsystem | The sink counts every record, including the host's | Expected; they account for the difference between 49 and 54 distinct ids ([08 - section 5](08-observability-and-audit.md#5-reconciling-the-numbers)) |
| Audit ids `9001`-`9004` and `9006` show `(not counted)` | The sink ignores `OrderFlow.Audit*` categories so the report cannot count itself | Expected |
| Two rows with the same id and different names | Two methods share an id | Resolve the clash; see [04 - section 7](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id) |
| A declared id shows `(not emitted)` | No scenario reaches it, or it is dead code | If it is a fault handler (`1008`-`1010`), expected; otherwise add a scenario or retire it |
| A scripted catalog misses or adds a file | On Windows, `*Log.cs` also matches `LogEventCatalog.cs` (file-name matching is case-insensitive: `...alog.cs`) | Filter on file contents (`[LoggerMessage(`), not just the name |

---

## 5. Test problems (TUnit)

The test examples in [module 10](10-testing-log-output.md) use TUnit. These are the problems that were met
while building and verifying them.

| Symptom | Cause | Fix |
| --- | --- | --- |
| `dotnet test` fails at build: `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later` | TUnit runs only on Microsoft.Testing.Platform; `dotnet test` must be opted in (**Observed**) | Add a `global.json` containing `"test": { "runner": "Microsoft.Testing.Platform" }` at or above the test project ([10 - section 2.2](10-testing-log-output.md#22-opt-in-to-the-microsofttestingplatform-mode-of-dotnet-test)) |
| `error TUnitAssertions0002: Assert statements must be awaited - all TUnit assertions return Task` | An `Assert.That(...)...` line is missing `await` (**Observed**; a `CS4014` warning accompanies it) | `await` every assertion; make the test `async Task` |
| `dotnet run` of the test project prints a long list of options instead of running tests | An option meant for `dotnet` (for example `--nologo`) was passed to the test application, which does not know it (**Observed**) | Put `dotnet` options before `--`, or omit them; everything after `--` goes to the test app |
| **33 build errors** in the *application* project after adding a test project, such as `The type or namespace name 'Test' could not be found` | The application project file sits at the repository **root** with `tests/` inside its directory, so its `**/*.cs` glob compiles the nested test files (**Observed** in an earlier root-level layout) | Keep the app under `src/OrderFlow/` and tests in a sibling `tests/` folder, as this repo does — the glob then never reaches the tests. If the app must stay at the root, add `<Compile Remove="tests/**" />` to its project file ([10 - section 2.1](10-testing-log-output.md#21-the-test-project)) |
| A test that asserts `nameof(Method)` still passes after the method is renamed | An IDE rename updates the test along with the code, so it can never fail (**Observed:** after such a rename all 17 tests still passed) | Assert the event name as a **string literal** ([10 - section 3.1](10-testing-log-output.md#31-why-the-name-is-a-string-literal)) |
| The uniqueness test stays green after a rename | Renamed ids and names are still unique (**Observed**) | Expected; pin the alert-bearing events with `[Arguments]` ([10 - section 5.2](10-testing-log-output.md#52-pinning-the-events-your-alerts-depend-on)) |
| A data row failed but you cannot tell which | Rows are separate tests identified by their arguments | Read the failing name: `AlertBearingEvents_KeepTheirIdNameAndLevel(4007, CircuitBreakerOpened, Critical)`; run one method's rows with `--treenode-filter` ([10 - section 2.3](10-testing-log-output.md#23-running-the-tests)) |
| A "Microsoft Testing Platform collects usage data" notice appears | Platform telemetry (**Observed** on `dotnet run`) | Set `TESTINGPLATFORM_TELEMETRY_OPTOUT` or `DOTNET_CLI_TELEMETRY_OPTOUT` to `1`, as the notice states |
| The summary said `Failed!` with `error: 2`, yet `failed: 0` and `succeeded: 12` | **Observed once**, on the first run after the data-driven tests were added. It did **not** recur in 14 further runs (eight repeated runs, a cold start after deleting `bin`, `obj` and `TestResults`, and four edit-build-test sequences). **The cause was not determined** | Read the whole output above the summary, not only the counts, and re-run. If it persists in your environment, treat it as a real problem and capture the full log |

---

## 6. Frequently asked questions

**Do I need a separate log class for every class that logs?**
No. Group by component or subsystem. This project has one per subsystem (`PaymentLog`, `InventoryLog`, ...),
used by one or more services.

**Can I mix generated methods with `logger.LogInformation(...)`?**
Technically yes. In practice the mixture erodes the event catalogue; enforce the generated style with
`CA1848` ([09 - section 1.2](09-enterprise-guidelines.md#12-enforce-do-not-hope)).

**Does the generated code work with Serilog, NLog or another provider?**
The generated methods write to an `ILogger`, and any provider that plugs into the .NET logging
abstractions receives the records. Microsoft's documentation notes that structured stores, with Serilog as
an example, can use the event name that accompanies the id **[R2]**.

**Can I use an enum for event ids?**
Yes. An `(int)` cast of an enum member is a constant expression and compiles (**Observed**); a
`static readonly` field does not ([04 - section 2](04-event-ids-and-naming.md#2-the-registry)).

**Should log classes be registered in dependency injection?**
Either works. This sample constructs the instance-style facades by hand in the owning service's
constructor, and uses extension methods that need no construction elsewhere. A standardised codebase
would pick one ([03 - section 2.4](03-loggermessage-reference.md#24-choosing-a-shape)).

**Which test framework do the examples use?**
TUnit, throughout ([module 10](10-testing-log-output.md)). The techniques themselves rest on `FakeLogger`
and reflection over `LoggerMessageAttribute`, not on the test framework.

**Is the end-of-run audit meant for production?**
No. It is a verification and teaching tool; production should count events as metrics
([08](08-observability-and-audit.md)).

**Why does the console show `[2004]` but never `OrderRejectedByValidation`?**
The simple console formatter prints the id, not the name ([02 - section 5.1](02-getting-started.md#51-the-anatomy-of-a-console-record)).

**Does logging slow my code down?**
A disabled level costs a level check; an enabled one avoids boxing and per-call template parsing
**[R2]**. Work that you do in the *arguments* is yours to guard
([09 - section 3](09-enterprise-guidelines.md#3-performance)). Measure rather than guess.

**What happens to my event ids if I rename a method?**
Because names are `nameof(Method)`, the **name** changes; the numeric id does not
([04 - section 4.3](04-event-ids-and-naming.md#43-the-trade-off-of-nameof)).

**How do I propose a new event?**
Follow [04 - section 9](04-event-ids-and-naming.md#9-adding-a-new-event) and the checklist in
[09 - section 10](09-enterprise-guidelines.md#10-review-checklist).

---

Next: [13 - References](13-references.md)
