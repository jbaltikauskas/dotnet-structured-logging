# 07 - Configuration, Filtering and Sampling

[Documentation home](README.md) · Previous: [06 Structured logging and scopes](06-structured-logging-and-scopes.md) · Next: [08 Observability and audit](08-observability-and-audit.md)

Logging at scale is a volume problem as much as a content problem. This module covers the controls
.NET gives you, in the order records meet them: **filtering** (decide whether a record reaches a
provider), **sampling** (keep only a fraction of what remains) and **buffering** (hold records and
decide later). It starts with the one rule that explains most confusing results.

---

## Table of contents

1. [Configuration sources](#1-configuration-sources)
2. [Levels](#2-levels)
3. [How filter rules are applied](#3-how-filter-rules-are-applied)
4. [This project's configuration, explained](#4-this-projects-configuration-explained)
5. [Filtering in code](#5-filtering-in-code)
6. [Sampling](#6-sampling)
7. [Buffering](#7-buffering)
8. [Recommended profiles](#8-recommended-profiles)
9. [Exercises](#9-exercises)

---

## 1. Configuration sources

Logging reads the `Logging` section of the host configuration **[R4]**. The generic host's defaults
load, in increasing order of precedence, `appsettings.json`, `appsettings.{Environment}.json`,
environment variables and the command line, so a deployment can change levels **without rebuilding**.
**Observed** here: an environment variable `Logging__Console__LogLevel__OrderFlow=Warning` reduces a
one-order run to 4 console records, and `OrderFlow__BatchSize=2` processes two orders.
Choosing *which providers exist* can only be done in code **[R4]**; this project does that in
[Program.cs](../src/OrderFlow/Program.cs).

| Source | Example | Note |
| --- | --- | --- |
| `appsettings.json` | `"Logging": { "LogLevel": { "Default": "Information" } }` | The baseline |
| Environment variable | `Logging__LogLevel__Microsoft=Information` | `__` stands for the `:` section separator **[R4]** |
| Command line | `--Logging:Console:LogLevel:OrderFlow=Warning` | Highest precedence |
| Command-line alias | `--level Warning` | This sample's `--level` maps to `Logging:Console:LogLevel:OrderFlow` |

**Application options** use the same mechanism. The `OrderFlow` section binds to
[OrderFlowOptions](../src/OrderFlow/Infrastructure/OrderFlowOptions.cs) and is validated on start with data
annotations, so a bad value stops startup instead of causing a later surprise:

```csharp
builder.Services.AddOptions<OrderFlowOptions>()
    .Bind(orderFlowSection)
    .ValidateDataAnnotations()
    .ValidateOnStart();
```

---

## 2. Levels

| Level | Value | Meaning |
| --- | ---: | --- |
| `Trace` | 0 | Most detailed |
| `Debug` | 1 | Developer diagnostics |
| `Information` | 2 | Normal significant events |
| `Warning` | 3 | Abnormal but handled |
| `Error` | 4 | An operation failed |
| `Critical` | 5 | Severe failure |
| `None` | 6 | Disables logging |

A configured level is a **minimum**: records at that level or higher pass. If no level is specified the
default is `Information` **[R4]**. Records below the minimum are not passed to the provider at all
**[R4]**, which is also why the generated `IsEnabled` guard makes them nearly free
([01 - section 3](01-fundamentals.md#3-what-the-generator-emits)).

---

## 3. How filter rules are applied

When a logger is created for a category, the logger factory selects **one rule per provider**. The
algorithm is **[R4]**:

1. Select all rules that match the **provider or its alias**. If none match, select all rules with an
   **empty provider** (the general `Logging:LogLevel` section).
2. From those, select the rules with the **longest matching category prefix**. If none match, select the
   rules that name no category (`Default`).
3. If several rules are still selected, take the **last** one.
4. If no rule is selected, use the minimum level.

The consequence that surprises almost everyone:

> **Warning - a provider's own section completely replaces the general section for that provider.**
> If `Logging:Console:LogLevel` has any rule, the general `Logging:LogLevel` rules are **not consulted** for
> the console at all, because step 1 found provider-specific rules and stopped.

**Observed in this project.** One order (`--batch 1`) counted by the number of console lines that
mention `Microsoft.Hosting.Lifetime`:

| Command | Lines | Interpretation |
| --- | ---: | --- |
| baseline | 5 | the host's four lifetime records plus one audit-table row naming the category |
| `--Logging:LogLevel:Microsoft.Hosting.Lifetime=Error` (general section) | 5 | **No effect** on the console |
| `--Logging:Console:LogLevel:Microsoft.Hosting.Lifetime=Error` (console section) | 1 | The four host records are hidden; the remaining match is the audit table |
| `--Logging:LogLevel:Default=Error` (general section) | 5 | **No effect** on the console |

This is exactly why the sample's first `--level` alias, which targeted the general `Default`, did nothing
([02 - section 4](02-getting-started.md#4-command-line-options)).

**Recommendation.** Decide per provider where its rules live. A provider that must differ (the console)
gets its own section; if it has one, put *all* of its rules there.

### 3.1 Category prefixes

A category rule applies to every category that **starts with** the rule's name **[R4]**:

| Rule key | Matches |
| --- | --- |
| `OrderFlow` | `OrderFlow.Services.PaymentGateway`, `OrderFlow.Bootstrap`, `OrderFlow.Audit.EventIds`, ... |
| `OrderFlow.Services.PaymentGateway` | only that class (the longest prefix wins over `OrderFlow`) |
| `Microsoft.Hosting.Lifetime` | the host's lifetime messages (more specific than `Microsoft`) |
| `Default` | everything with no more specific rule |

Categories are the type names of the `ILogger<T>` that each service receives
([05 - section 2](05-architecture-and-walkthrough.md#2-components)), so per-component control needs no code.

### 3.2 Provider aliases

Each provider can define an **alias** used in configuration instead of its type name. The built-in
aliases include `Console`, `Debug`, `EventSource` and `EventLog` **[R4]**. A custom provider declares its
own with an attribute; this project's audit provider is `[ProviderAlias("EventIdAudit")]`
([LogEventAuditProvider.cs](../src/OrderFlow/Diagnostics/LogEventAuditProvider.cs)), which is why `appsettings.json`
can contain a `Logging:EventIdAudit` section.

---

## 4. This project's configuration, explained

[appsettings.json](../src/OrderFlow/appsettings.json), `Logging` section:

```json
"Logging": {
  "LogLevel":    { "Default": "Information", "OrderFlow": "Trace", "Microsoft": "Warning", "Microsoft.Hosting.Lifetime": "Information" },
  "Console":     { "LogLevel": { "Default": "Information", "OrderFlow": "Trace" } },
  "EventIdAudit":{ "LogLevel": { "Default": "Trace" } }
}
```

Applying the algorithm in section 3 to each provider:

| Category | Console provider | `EventIdAudit` provider |
| --- | --- | --- |
| `OrderFlow.Services.PaymentGateway` | **Trace** (console rule `OrderFlow`) | **Trace** (`Default`) |
| `OrderFlow.Bootstrap` | **Trace** | **Trace** |
| `Microsoft.Hosting.Lifetime` | **Information** (console `Default`) | **Trace** |
| Any other `Microsoft.*` | **Information** (console `Default`) | **Trace** |

Two things follow:

1. The **general** section (`LogLevel`) is effectively unused by these two providers, because both have
   their own. Its `Microsoft: Warning` rule never applies to the console. It would apply to any provider
   added later that has no section of its own.
2. The audit provider sits at `Trace` on purpose: it must see everything the console hides, so its
   counts are complete even when you quiet the console.

> **Note** - The audit report itself is written through the console provider at `Information`. Setting
> `--level Warning` therefore hides the report from the console too (**Observed:** 0 audit lines at
> `Warning`, 2 at `Information`). The counting is unaffected; only the printing is filtered.

### 4.1 Environments

`appsettings.Development.json` overrides to `Debug`/`Trace` and is loaded only when
`DOTNET_ENVIRONMENT=Development` ([02 - section 4](02-getting-started.md#4-command-line-options)).

---

## 5. Filtering in code

Configuration is the preferred way to set rules **[R4]**, but code works too:

```csharp
builder.Logging.AddFilter("System", LogLevel.Debug);                       // all providers
builder.Logging.AddFilter<ConsoleLoggerProvider>("Microsoft", LogLevel.Trace);  // one provider
```

A **filter function** is called for every provider and category that no rule covers **[R4]**:

```csharp
builder.Logging.AddFilter((provider, category, logLevel) =>
    provider.Contains("ConsoleLoggerProvider") && category.Contains("Example") && logLevel >= LogLevel.Information);
```

This project uses configuration only. **Recommendation:** keep rules in configuration so operations can
change them without a release; use code for rules that are part of the application's design.

---

## 6. Sampling

Filtering is all-or-nothing per category and level. **Sampling** keeps a *fraction* of the records that
survive filtering, which reduces storage cost while keeping a statistically useful view **[R11]**.

> **Not enabled in this repository.** The examples below come from the documentation **[R11]** and are
> shown so you can apply them; they were not compiled or run here. Sampling needs the
> `Microsoft.Extensions.Telemetry` package.

### 6.1 Strategies

| Strategy | Behaviour |
| --- | --- |
| **Trace-based** | Emit a log only if the current activity is sampled, keeping logs consistent with traces |
| **Random probabilistic** | Keep each record with a configured probability, by category, level and **event id** |
| **Custom** | Derive from `LoggingSampler` and override `ShouldSample` |

Only **one** sampler is used at a time; if several are registered the last wins **[R11]**.

### 6.2 Sampling by event id

Because this project gives every message a stable id, a probabilistic rule can target one kind of
event. The documented configuration shape **[R11]**:

```json
{
  "RandomProbabilisticSampler": {
    "Rules": [
      { "EventId": 6000, "Probability": 0.10 },
      { "EventId": 6001, "Probability": 0.10 }
    ]
  }
}
```

registered with `builder.Logging.AddRandomProbabilisticSampler(builder.Configuration)`. That would keep
10 % of the stage entry and exit records (`6000`/`6001`) and 100 % of everything else.
Probability runs from `0` (none) to `1` (all) and values outside the range throw **[R11]**.

Rules are evaluated per record using an algorithm similar to filtering: rules whose level is at or above
the record's level, whose event id matches (or is unspecified), with the longest category prefix; if
several match the **last** wins; if none match, the record is emitted **[R11]**.

Rules can be changed in a running application through `IOptionsMonitor` when the configuration provider
supports reloads **[R11]**.

### 6.3 Which levels to sample

Guidance from the documentation **[R11]**:

| Level | Recommendation |
| --- | --- |
| `Trace`, `Debug` | Do not sample; normally disabled in production |
| `Information` | Apply sampling |
| `Warning` | Consider sampling |
| `Error`, `Critical` | Do not sample |

> **Warning - sampling by event id can break stories.** Keeping 10 % of `6000` and 10 % of `6001`
> independently gives you stage-entry records without matching exits. For records that only make sense
> as a set, prefer **trace-based** sampling, which keeps or drops a whole order together. **Recommendation.**

---

## 7. Buffering

Buffering holds records in memory and lets you decide later whether to emit them, for example to
write the detailed history only if an error occurs. It trades memory for storage cost **[R12]**.

- **Global buffering** needs `Microsoft.Extensions.Telemetry`: `builder.Logging.AddGlobalBuffer(LogLevel.Information)`
  buffers records at that level and below.
- **Per-request buffering** needs `Microsoft.AspNetCore.Diagnostics.Middleware` and isolates buffers by
  incoming request **[R12]**.
- Buffer sizes and auto-flush duration must be set to bound memory; flush explicitly on important events
  such as errors **[R12]**.

Like sampling, buffering is **not enabled here**. It is mentioned because the pattern
"buffer `Debug`/`Information`, flush on `Error`" is the standard answer to "we need detail only when
something breaks".

---

## 8. Recommended profiles

**Recommendation.** A starting point to adapt, not a rule.

| Environment | Application categories | Framework (`Microsoft.*`) | Notes |
| --- | --- | --- | --- |
| Local development | `Debug`, or `Trace` for the component under work | `Information` | Plain text console |
| Test / CI | `Information` | `Warning` | JSON, so failures can be parsed |
| Production | `Information`; selected components `Debug` on demand | `Warning` | Sample high-volume `Information` ids; never sample `Error`/`Critical` |
| Incident | Raise one component to `Debug`/`Trace` through configuration | unchanged | Needs level changes without redeploy; revert afterwards |

Remember that the filter decision is made **per provider**: raising the console to `Trace` does not
change what a backend provider receives.

---

## 9. Exercises

> **Exercise 1 - predict, then verify.** Without running anything, state the effective level for
> `OrderFlow.Services.InventoryService` on the console if you add
> `"OrderFlow.Services.InventoryService": "Warning"` to the **general** `Logging:LogLevel` section only.
> Then add it, run, and check. (Answer: unchanged at `Trace`, because the console has its own section.)

> **Exercise 2 - make it effective.** Move the rule into `Logging:Console:LogLevel`. Which event ids from
> `InventoryLog` remain visible? (Compare with the levels in the [event catalog](reference/event-catalog.md).)

> **Exercise 3 - environment variables.** Run with
> `Logging__Console__LogLevel__OrderFlow=Warning` set in the shell instead of a command-line argument and
> confirm the same result as `--level Warning`.

> **Exercise 4 - audit independence.** Run with `--level Warning` and confirm the audit report no longer
> appears on the console. Yet the counts it *would* have printed are still complete. Explain why (the
> audit provider has its own `Trace` rule, so it counts what the console hides). Then propose a way to
> print the report while keeping the console quiet (for example, give `OrderFlow.Audit` its own console
> rule at `Information`, which wins over `OrderFlow` by the longest-prefix rule).

> **Exercise 5 - design a sampling rule.** Using the [event catalog](reference/event-catalog.md), choose
> two `Information`-level ids that are high volume in production and one that must never be sampled.
> Write the rules and justify them.

Next: [08 - Observability and audit](08-observability-and-audit.md)
