# 02 - Getting Started

[Documentation home](README.md) · Previous: [01 Fundamentals](01-fundamentals.md) · Next: [03 LoggerMessage reference](03-loggermessage-reference.md)

This module gets the sample running, teaches you to read its output, and shows how to change its
behaviour without editing code.

---

## Table of contents

1. [Prerequisites](#1-prerequisites)
2. [Get the code and build](#2-get-the-code-and-build)
3. [Run it](#3-run-it)
4. [Command-line options](#4-command-line-options)
5. [Reading the output](#5-reading-the-output)
6. [Inspecting the generated code](#6-inspecting-the-generated-code)
7. [Reproducibility and exit codes](#7-reproducibility-and-exit-codes)
8. [Project tour](#8-project-tour)
9. [Exercises](#9-exercises)

---

## 1. Prerequisites

| Requirement | Detail |
| --- | --- |
| .NET SDK | The project targets `net10.0`. **Observed:** it was built and run with SDK `11.0.100`. Other SDKs that can build `net10.0` should work, but only `11.0.100` was verified |
| Language version | `latest` (set in the project file). The generator needs C# 9 or later **[R1]**; the sample uses primary constructors, so C# 12 or later |
| Operating system | Developed on Windows 11. Nothing in the code is Windows-specific |
| Editor | Any. Visual Studio, Rider and VS Code all show generated members and diagnostics |

**Dependencies** (ten packages, all `Microsoft.Extensions.*` at version `11.0.0`, listed in
[OrderFlow.csproj](../src/OrderFlow/OrderFlow.csproj)): `Configuration`, `Configuration.Abstractions`,
`Configuration.Json`, `DependencyInjection`, `DependencyInjection.Abstractions`, `Hosting`, `Logging`,
`Logging.Abstractions`, `Logging.Console` and `Options.DataAnnotations`.

There is nothing extra to install for the generator. **Observed:** the `Microsoft.Extensions.Logging.Abstractions 11.0.0`
package contains the generator as an analyzer, at
`analyzers/dotnet/roslyn3.11/cs/Microsoft.Extensions.Logging.Generators.dll` (with localised resource
files), so referencing the package is enough. The attribute and the diagnostics are documented in **[R1][R6]**.

---

## 2. Get the code and build

From the repository root:

```bash
dotnet restore
```

```bash
dotnet build
```

The expected result is `0 Warning(s)` and `0 Error(s)`. The project sets `TreatWarningsAsErrors`,
which means any logging diagnostic (`SYSLIB1xxx`) fails the build. That is deliberate: it is how you
find out immediately that a log statement is malformed.

---

## 3. Run it

```bash
dotnet run --project src/OrderFlow
```

The application processes seven sample orders through four stages (validate, reserve, authorize,
dispatch), writes roughly 250 log records and prints an **event id audit report** before it exits with
code `0`. Seven orders produce seven different outcomes, so a single run exercises every level.

To see the same data as JSON:

```bash
dotnet run --project src/OrderFlow -- --formatter json
```

> **Note** - The `--` separates arguments for `dotnet` from arguments for your program.

---

## 4. Command-line options

The sample maps friendly aliases onto configuration keys, so any option can equally come from
`appsettings.json` or an environment variable (see
[07 Configuration](07-configuration-filtering-sampling.md)). The mapping is in
[Program.cs](../src/OrderFlow/Program.cs).

| Option | Configuration key | Default | Effect |
| --- | --- | --- | --- |
| `--formatter simple\|json` | `OrderFlow:Formatter` | `simple` | Console output format |
| `--batch N` | `OrderFlow:BatchSize` | `0` | Process the first `N` orders; `0` means all seven |
| `--seed N` | `OrderFlow:Seed` | `20261121` | Seed for simulated latency and routing distances |
| `--level L` | `Logging:Console:LogLevel:OrderFlow` | `Trace` | Minimum level for this application's categories on the console |
| `--delay MS` | `OrderFlow:DelayBetweenOrdersMs` | `40` | Pause between orders, only to make the output easier to follow |

`--level` accepts `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical` or `None`. It governs
only categories that start with `OrderFlow` on the console; the host's own `Microsoft.Hosting.Lifetime`
messages follow a different rule, and the audit provider keeps its own `Trace` rule so that it always
counts everything. **Observed** for a one-order run (`--batch 1`), the number of console records falls
as the level rises: `Trace` 117, `Debug` 104, `Information` 85, `Warning` 4 (all four are host lifetime
messages).

Any configuration key also works directly:

```bash
dotnet run --project src/OrderFlow -- --batch 3 --level Warning
```

```bash
dotnet run --project src/OrderFlow -- --batch 1 --level Warning --Logging:Console:LogLevel:Microsoft.Hosting.Lifetime=Warning
```

> **Warning** - Why `--level` does not target the general `Logging:LogLevel:Default` key: a provider's
> own section (`Logging:Console:LogLevel`) overrides the general one for that provider **[R4]**. In an
> earlier version of this sample the alias pointed at the general key and had no effect at all
> (117 records at every level). [07 - section 3](07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied)
> explains the rule.

The remaining `OrderFlow` options (`HighValueThreshold`, `MaxPaymentAttempts`, `EmitAuditReport`)
are set in [appsettings.json](../src/OrderFlow/appsettings.json).

> **Warning** - The default environment is `Production`, so `appsettings.Development.json` is **not**
> loaded unless you set `DOTNET_ENVIRONMENT=Development`. The startup record `1000 AppStarting` prints
> the environment name so you can confirm which one you are in.

### 4.1 Visual Studio launch profiles

In Visual Studio you do not type `dotnet run -- ...`. Arguments and environment variables come from a
**launch profile**. This repository ships [src/OrderFlow/Properties/launchSettings.json](../src/OrderFlow/Properties/launchSettings.json)
with eleven profiles, selectable in the toolbar's debug-target dropdown; press **F5** (debug) or **Ctrl+F5**
(run). The same profiles work from the command line:

```bash
dotnet run --project src/OrderFlow --launch-profile "OrderFlow (json)"
```

The profile editor is under the project's **Properties → Debug → General → Open debug launch profiles UI**.
Put only the arguments in **Command line arguments** (for example `--formatter json`), not `dotnet run --`.

**Observed** result of running each profile (one run each; "records" counts console records):

| Profile | What it sets | Observed |
| --- | --- | --- |
| `OrderFlow` | nothing | Production, plain text, 7 orders, 310 records |
| `OrderFlow (Development)` | `DOTNET_ENVIRONMENT=Development` | `env Development`, 314 records |
| `OrderFlow (json)` | `--formatter json` | JSON records |
| `OrderFlow (json, 1 order)` | `--formatter json --batch 1` | 1 order, `1 completed` |
| `OrderFlow (level Information)` | `--level Information` | 153 records |
| `OrderFlow (level Warning, audit visible)` | `--level Warning` plus `Logging:Console:LogLevel:OrderFlow.Audit=Information` | batch summary hidden, **audit report still printed** ([07 - section 4](07-configuration-filtering-sampling.md#4-this-projects-configuration-explained)) |
| `OrderFlow (fast, no delay)` | `--delay 0` | same outcomes, no pauses |
| `OrderFlow (no audit report)` | `--OrderFlow:EmitAuditReport=false` | 0 audit lines, 241 records |
| `OrderFlow (low threshold, 2 payment attempts)` | `HighValueThreshold=100`, `MaxPaymentAttempts=2` | `1 completed … 3 failed`: `ORD-1004`'s two timeouts now exhaust the two attempts |
| `OrderFlow (all options, command line)` | every option as an argument | 246 records |
| `OrderFlow (all options, environment variables)` | every option as an `OrderFlow__*` environment variable | **Identical** to the line above: 246 records, same summary |

The last two profiles prove that the command line and environment variables are interchangeable
([07 - section 1](07-configuration-filtering-sampling.md#1-configuration-sources)).

> **Warning - this file is ignored by `.gitignore`, but is already staged.** Line 49 of `.gitignore`
> lists `**/Properties/launchSettings.json`, yet **Observed:** the file was already in git's index, and
> ignore rules do not apply to files that are already staged. It will be committed unless you unstage it
> with `git rm --cached src/OrderFlow/Properties/launchSettings.json`. Neither choice was made for you.

### 4.2 VS Code launch configurations

Visual Studio Code can run the same scenarios in three ways. The first needs nothing extra; the other
two use the files in [.vscode/](../.vscode/).

| Way | How it works | Source |
| --- | --- | --- |
| **1. C# Dev Kit, automatic** | With no `launch.json`, or one whose active configuration has `"type": "dotnet"`, Dev Kit takes the arguments from `src/OrderFlow/Properties/launchSettings.json`, so the 11 profiles above are already usable | **[R29]** |
| **2. `launch.json`, explicit** | [launch.json](../.vscode/launch.json) holds 11 `coreclr` configurations, one per profile with the same names, as an `args` array plus an `env` block | **[R29]** |
| **3. `launch.json`, reusing a profile** | The twelfth configuration sets `launchSettingsProfile` to `OrderFlow (json)` and leaves `args` and `env` out, so the debugger reads them from `launchSettings.json`. Only `commandLineArgs`, `environmentVariables` and `applicationUrl` are honoured, and a non-empty `args` in `launch.json` would take precedence | **[R29]** (documented; not run here) |

Press **F5** and pick a configuration, or choose one in the **Run and Debug** view.

**What each configuration contains**

```json
{
  "name": "OrderFlow (json)",
  "type": "coreclr",
  "request": "launch",
  "preLaunchTask": "build",
  "program": "${workspaceFolder}/src/OrderFlow/bin/Debug/net10.0/OrderFlow.dll",
  "args": ["--formatter", "json"],
  "cwd": "${workspaceFolder}/src/OrderFlow",
  "console": "integratedTerminal",
  "stopAtEntry": false,
  "env": { "DOTNET_ENVIRONMENT": "Development" }
}
```

- **`console: integratedTerminal`.** The default `internalConsole` routes output through the Debug Console and
  is not suitable for programs that need full control of the console **[R29]**. This application's console
  formatter writes ANSI colour codes, so the integrated terminal is the right choice.
- **`preLaunchTask: build`** runs the `build` task in [tasks.json](../.vscode/tasks.json), which builds
  `src/OrderFlow/OrderFlow.csproj` explicitly (so the build does not depend on which directory you launch from).
- **`cwd: ${workspaceFolder}/src/OrderFlow`** is the project directory, which is where the debugger looks for
  `Properties/launchSettings.json` by default and where `dotnet run --project src/OrderFlow` runs **[R29]**.
- **`program` contains the target framework and assembly name** (`net10.0`, `OrderFlow.dll`). If you change
  `TargetFramework` or `AssemblyName` in the project file, update every `program` line.

**Observed** (the debugger itself cannot be run in this environment, so the check was done mechanically):

| Check | Result |
| --- | --- |
| `launch.json` and `tasks.json` parse as JSON with comments | 12 configurations, tasks `build` and `clean` |
| Each of the 11 explicit configurations equals its launch profile | Identical `args` and `env` for all 11 |
| The `build` task, run as an argument list exactly as defined | Exit code `0` |
| `program` exists after a build | `src/OrderFlow/bin/Debug/net10.0/OrderFlow.dll` |
| Each configuration run the way the debugger runs it (same `program`, `args`, `env`, `cwd`) compared with `dotnet run --launch-profile` | **All 11 identical**: same format, record count, audit lines, environment and batch summary, exit code `0` |

> **Warning - what git does with these files.** Line 332 of `.gitignore` lists `.vscode/launch.json`, so that
> file is **ignored and will not be committed** unless you force it (`git add -f .vscode/launch.json`).
> `tasks.json` and `extensions.json` are **not** ignored and show up as new files. A shared `launch.json`
> depends on `tasks.json`'s `build` task, so a teammate who receives only `tasks.json` gets no launch
> configurations. Neither choice was made for you.

[.vscode/extensions.json](../.vscode/extensions.json) recommends the C# Dev Kit and C# extensions.

---

## 5. Reading the output

### 5.1 The anatomy of a console record

A record written by the default simple console formatter looks like this (captured from a real run):

```text
23:07:16.509 info: OrderFlow.Services.OrderValidator[2000]
      => SpanId:f521c6aba2ac5c93, TraceId:d4d16f7f5a37eafcee10382eb5264700, ParentId:0000000000000000 => BatchId=BATCH-20261121-230716, BatchSize=7 => OrderId=ORD-1001, CustomerId=CUST-4417, CorrelationId=corr-ord-1001 => Stage=validate, StageIndex=1
      Order ORD-1001 received from customer CUST-4417: 2 lines, total 119.97 EUR, payment Card
```

| Part | Meaning | Where it comes from |
| --- | --- | --- |
| `23:07:16.509` | UTC timestamp | Console formatter options in [Program.cs](../src/OrderFlow/Program.cs) |
| `info` | Level | The `Level` in the attribute (or the dynamic level argument) |
| `OrderFlow.Services.OrderValidator` | **Category** | The type name of the `ILogger<T>` the class received |
| `[2000]` | **Event id** | `EventId` in the attribute |
| `=> SpanId:... => BatchId=... => OrderId=...` | **Scope chain**, outermost first | `Activity` tracking plus the scopes in [LogScopes.cs](../src/OrderFlow/Diagnostics/LogScopes.cs) |
| Last line | The formatted message | The `Message` template with the arguments applied |

> **Note** - The simple console formatter prints the event **id** but not the event **name**. Names
> appear in structured sinks, in the audit report and in the JSON of backends that carry them. See
> [04 - section 6](04-event-ids-and-naming.md#6-how-ids-surface-in-sinks).

### 5.2 The same record as JSON

```bash
dotnet run --project src/OrderFlow -- --formatter json --batch 1
```

```json
{
  "EventId": 4003,
  "LogLevel": "Information",
  "Category": "OrderFlow.Services.PaymentGateway",
  "Message": "Payment approved for order ORD-1001: auth AUTH-1001166, 119.97 EUR, captured True, attempts 1",
  "State": {
    "OrderId": "ORD-1001",
    "AuthorizationCode": "AUTH-1001166",
    "Amount": 119.97,
    "Currency": "EUR",
    "Captured": true,
    "Attempts": 1,
    "{OriginalFormat}": "Payment approved for order {OrderId}: auth {AuthorizationCode}, {Amount:F2} {Currency}, captured {Captured}, attempts {Attempts}"
  },
  "Scopes": [
    { "Message": "BatchId=BATCH-20261121-230725, BatchSize=1", "BatchId": "BATCH-20261121-230725", "BatchSize": 1 },
    { "Message": "OrderId=ORD-1001, CustomerId=CUST-4417, CorrelationId=corr-ord-1001", "OrderId": "ORD-1001" }
  ]
}
```

(Scopes abbreviated; the real record also carries the trace scope and the stage and attempt scopes.)

Notice what the template gave you: `Amount` is a real number, `Captured` is a real boolean, and the
original template is preserved as `{OriginalFormat}`. This is what makes the record queryable by field.
[06 Structured logging](06-structured-logging-and-scopes.md) explains each part.

### 5.3 The audit report

After the host stops, the application prints a table of every event id it saw. A real run ends with:

```text
Event id audit: 54 distinct ids, 245 records, 8 declared ids never emitted
...
Event id audit complete: 67 trace, 93 debug, 57 information, 19 warning, 5 error, 4 critical
```

[08 Observability and audit](08-observability-and-audit.md) explains how to read it and why those
numbers reconcile with the catalog.

---

## 6. Inspecting the generated code

This project asks the compiler to write the generator's output to disk on **every build**. Two MSBuild
properties in [OrderFlow.csproj](../src/OrderFlow/OrderFlow.csproj) do it:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>obj/generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

They are build properties, so they live in the project file and not in `launchSettings.json`, which can
only set runtime arguments and environment variables. A plain `dotnet build`, F5 in Visual Studio and CI
all produce the file. For a project that does not set them, pass them on the command line instead:

```bash
dotnet build -p:EmitCompilerGeneratedFiles=true -p:CompilerGeneratedFilesOutputPath=obj/generated
```

**Observed** here: two consecutive builds both finished with `0 Warning(s)` and `0 Error(s)`, and the
file was written at:

```text
src/OrderFlow/obj/generated/Microsoft.Extensions.Logging.Generators/
    Microsoft.Extensions.Logging.Generators.LoggerMessageGenerator/LoggerMessage.g.cs
```

> **Warning** - Write the output **under `obj/`**. If you choose a folder inside the source tree (for
> example `gen/`), the default compile globs pick those files up as ordinary sources on the next build
> and you get duplicate-definition errors (`CS0759` and friends). **Observed:** this happened in an
> experiment and `obj/generated` survived repeated builds without problems.

For this project the file is about 1,200 lines and defines all 57 methods. See
[01 - section 3](01-fundamentals.md#3-what-the-generator-emits) for how to read it.

---

## 7. Reproducibility and exit codes

- **Deterministic simulation.** Latency, routing distances and restock dates come from a seeded
  `Random` ([JitterSource.cs](../src/OrderFlow/Infrastructure/JitterSource.cs)), and each order's failure is injected
  by a `SimulationProfile` ([Order.cs](../src/OrderFlow/Models/Order.cs)). Two runs with the same seed take the same
  paths and emit the same event sequences. Timestamps, trace ids and durations naturally differ.
- **Exit code.** `0` after a normal run. Faults inside orders are *business outcomes*, not process
  failures; the batch summary reports them.
- **Ordering.** Records from a single order are ordered, but two records from different threads, such
  as `1003 ApplicationReady` and `1004 BatchStarting`, can interleave in either order.

---

## 8. Project tour

```text
src/OrderFlow/
├── Program.cs                      host, logging pipeline, DI, lifecycle hooks
├── appsettings.json                levels, per-provider overrides, OrderFlow settings
├── Diagnostics/                    everything about logging itself
│   ├── LogEvents.cs                the event id registry (constants)
│   ├── LogEventCatalog.cs          reflection over the registry, duplicate detection
│   ├── AppLog.cs  IntakeLog.cs  InventoryLog.cs
│   ├── PaymentLog.cs  ShippingLog.cs  PipelineLog.cs  AuditLog.cs    the [LoggerMessage] classes
│   ├── LogScopes.cs  StructuredScope.cs    scope helpers
│   └── LogEventAudit*.cs           custom provider, sink and reporter
├── Services/                       the business pipeline that emits the logs
├── Models/                         immutable records for orders and results
└── Infrastructure/                 options, deterministic jitter, ActivitySource
```

**Suggested reading order for the code:** `LogEvents.cs` → `InventoryLog.cs` → `OrderValidator.cs`
(a caller of an instance-style log class) → `PaymentLog.cs` → `PaymentGateway.cs` (static-style) →
`OrderProcessor.cs` (scopes and outcomes) → `Program.cs`. [05 Architecture](05-architecture-and-walkthrough.md)
walks through this in detail.

---

## 9. Exercises

> **Exercise 1 - follow one order.** Run `dotnet run --project src/OrderFlow -- --batch 1 --formatter json`. List the event ids
> in order for `ORD-1001`. Compare with the sequence in [05 - section 4](05-architecture-and-walkthrough.md#4-scenario-walkthrough).

> **Exercise 2 - change the volume.** Run `dotnet run --project src/OrderFlow -- --level Warning`. Which orders still produce
> output? Which event ids remain? (Compare with the levels in the
> [event catalog](reference/event-catalog.md).)

> **Exercise 3 - change a threshold.** Edit `HighValueThreshold` in `src/OrderFlow/appsettings.json` to `100` and
> run again. Which orders now log `2007 HighValueOrderFlagged`, and at what severity? (The severity is
> chosen by the caller; see [03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic).)

> **Exercise 4 - break the build on purpose.** Rename the placeholder `{OrderId}` to `{OrderIdent}` in
> the template of `StockLookupStarted` and build. Read the diagnostic, then restore it. The expected
> result is in [03 - section 8](03-loggermessage-reference.md#8-compiler-diagnostics).

Next: [03 - LoggerMessage reference](03-loggermessage-reference.md)
