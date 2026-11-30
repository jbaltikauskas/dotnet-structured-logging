# 11 - Azure Functions and New Relic

[Documentation home](README.md) · Previous: [10 Testing log output](10-testing-log-output.md) · Next: [12 Troubleshooting and FAQ](12-troubleshooting-and-faq.md)

How the logging approach in this tutorial behaves when the application is hosted as an **Azure
Function** and observed through **New Relic**. It answers a practical question: *"Can I run
`dotnet run -- --formatter json` in an Azure Function with New Relic logging?"*

> **Status of this module.** The sample application is a console app and was **never run on Azure
> Functions or New Relic**. This module is guidance assembled from the vendor documentation listed in
> [13 References](13-references.md); each statement is tagged with its source. Version numbers and
> defaults change, so confirm them against the linked pages before you deploy.

---

## Table of contents

1. [The short answer](#1-the-short-answer)
2. [How Azure Functions logging works](#2-how-azure-functions-logging-works)
3. [Mapping this application's configuration](#3-mapping-this-applications-configuration)
4. [New Relic: requirements](#4-new-relic-requirements)
5. [New Relic: what it forwards](#5-new-relic-what-it-forwards)
6. [The OpenTelemetry route](#6-the-opentelemetry-route)
7. [What carries over and what changes](#7-what-carries-over-and-what-changes)
8. [A deployment verification checklist](#8-a-deployment-verification-checklist)
9. [Decision summary](#9-decision-summary)

---

## 1. The short answer

| Part of the question | Answer |
| --- | --- |
| `dotnet run -- --formatter json` in a Function | **No.** A Function app's worker process is started by the Functions host, not by you, so there is no command line to put `--formatter json` on. Locally you use the Azure Functions tooling instead of `dotnet run`. The setting must move into configuration (section 3) |
| Is a JSON console formatter useful there? | **Not as the delivery path.** The delivery path is the `ILogger` pipeline, which the platform and the agent read directly (sections 2 and 5) |
| Do the generated log methods work in a Function? | **Yes, unchanged.** They write to an `ILogger`; the host decides where records go |
| Does New Relic support .NET Functions? | **Yes, in the isolated worker model**, with agent version requirements that depend on your .NET version (section 4) **[R17]** |
| Is `EventId` forwarded to New Relic? | **Check in your account.** The New Relic documentation reviewed for this module does not say how the id is represented (section 5.3) |

---

## 2. How Azure Functions logging works

### 2.1 Host and worker are configured separately

In the .NET **isolated worker** model your code runs in its own process, and logging has **two
independent layers** **[R15]**: the Functions host and the worker each have their own log-level
configuration. Settings in `host.json` do not change what the worker logs, and settings in your worker
code do not change what the host logs.

**Consequence for this tutorial.** Everything in [07 Configuration](07-configuration-filtering-sampling.md)
applies to the **worker**: filter rules in code or `appsettings.json`. `host.json` governs only the
host's own logs. If you need both layers quieter, change both.

### 2.2 Getting a logger

Inject `ILogger<T>` (or `ILoggerFactory`) into the function class. The category becomes the full type
name **[R15]**, so the category-prefix rules in [07 - section 3.1](07-configuration-filtering-sampling.md#31-category-prefixes)
still work.

> **Warning - Linux and dotted category names.** On Linux you **cannot use environment variables to
> override log levels for categories that contain periods**; configure them in code or in
> `appsettings.json` instead **[R15]**. Almost every category in this project contains periods
> (`OrderFlow.Services.PaymentGateway`).

### 2.3 Where the records go

| Path | Description | Source |
| --- | --- | --- |
| **Default** | `worker -> Functions host -> Application Insights`. Custom logs arrive under the **Worker** category and `host.json` controls them | **[R16]** |
| **Direct** | `worker -> Application Insights`, using the OpenTelemetry integration. The host then no longer emits your custom logs and `host.json` no longer controls them | **[R16]** |

The direct path is set up with two packages (`Microsoft.Azure.Functions.Worker.OpenTelemetry` and
`Azure.Monitor.OpenTelemetry.Exporter`) and a few lines in `Program.cs` **[R15]**:

```csharp
var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.Services.AddOpenTelemetry()
    .UseFunctionsWorkerDefaults()
    .UseAzureMonitorExporter();

builder.Build().Run();
```

with `"telemetryMode": "OpenTelemetry"` in `host.json` **[R15]**. `FunctionsApplication.CreateBuilder`
loads `appsettings.json` automatically; a plain `new HostBuilder()` does **not**, and you would have to add
the configuration files yourself **[R15]**.

> **Note** - Console output is not a reliable telemetry channel in a Function. For the legacy
> class-library model Microsoft states plainly that `Console.Write` output isn't captured by Application
> Insights **[R25]**. Use `ILogger`.

---

## 3. Mapping this application's configuration

The sample's command-line aliases ([02 - section 4](02-getting-started.md#4-command-line-options))
become **application settings** in Azure (which surface as environment variables), or entries in
`appsettings.json`. The double underscore stands for the `:` separator **[R4]**; this was verified locally
with environment variables ([07 - section 1](07-configuration-filtering-sampling.md#1-configuration-sources)).

| Local | Azure Functions equivalent | Notes |
| --- | --- | --- |
| `--formatter json` | `OrderFlow__Formatter = json` | Only meaningful if you keep a console provider; see section 1 |
| `--batch N` | `OrderFlow__BatchSize = N` | A Function is invoked per trigger, so a batch size usually disappears |
| `--seed N`, `--delay MS` | `OrderFlow__Seed`, `OrderFlow__DelayBetweenOrdersMs` | Demo-only settings |
| `--level Warning` | `Logging__LogLevel__OrderFlow = Warning` (general section) | The sample's alias targets the **console provider's own** section. A Functions worker may not have a console provider at all, so target the general section, unless you add a provider-specific section, which would then override it ([07 - section 3](07-configuration-filtering-sampling.md#3-how-filter-rules-are-applied)). The broad key `OrderFlow` has no period, so an environment variable works for it on Linux; rules for individual classes (`OrderFlow.Services.PaymentGateway`) must go in `appsettings.json` ([2.2](#22-getting-a-logger)) |
| `HighValueThreshold`, `MaxPaymentAttempts` | `OrderFlow__HighValueThreshold`, `OrderFlow__MaxPaymentAttempts` | Bound and validated by `OrderFlowOptions` as today |

The `AddCommandLine(...)` alias block in `Program.cs` has no purpose in a Function and is simply dropped.

---

## 4. New Relic: requirements

For .NET, New Relic's Azure Functions instrumentation has these requirements **[R17]**:

| Requirement | Detail |
| --- | --- |
| .NET agent version | `10.37.0` or above; **`10.46.0` or above for .NET 10**; `10.55.0` or above for .NET 11 |
| Worker model | **Isolated worker**: .NET 8, 9, 10 and 11. On Windows also .NET Framework 4.8 isolated, and the in-process model on .NET 8 (agent `10.39.0` or later) |
| Hosting plans | Consumption, Flex Consumption, Premium or Dedicated |
| Access | Permission to use the **Kudu** service for the app; a New Relic account with an admin or infrastructure-manager role; a user key |
| Triggers | **All trigger types** can be instrumented |
| Distributed tracing | In the isolated model, for **`HttpTrigger`**: the agent reads distributed trace headers from the inbound request. (Service Bus tracing is described for the in-process model only) |

New Relic publishes separate setup guides for Linux, Windows and containerised functions, linked from
**[R17]**.

> **Warning** - The matrix is version-gated. Running .NET 10 with an agent older than `10.46.0` is outside
> the documented support.

---

## 5. New Relic: what it forwards

### 5.1 The `ILogger` pipeline is read directly

The .NET agent instruments `Microsoft.Extensions.Logging`. Per the New Relic documentation **[R18]**:

| Fact | Detail |
| --- | --- |
| Supported framework | `Microsoft.Extensions.Logging` v3.0.0 or later; for .NET Core, agent `10.0.0` or later |
| In-agent forwarding | **Enabled by default** from agent `9.8.0` |
| What is added | `trace.id`, `span.id`, `hostname`, `entity.guid`, `entity.name` |
| Rate limit | Up to **10,000 logs per minute** by default (`maxSamplesStored`); beyond that, logs begin to be **sampled** |
| How MEL is hooked | The agent stores its linking token in a newly created **scope** |

This is why the generated methods need no New Relic-specific code, and why a JSON console formatter is
irrelevant: the agent reads the structured records from the logging pipeline.

### 5.2 Structured properties are opt-in

Your named properties (`OrderId`, `Attempt`, `Stage`...) are **log event context data**. From agent
`10.4.0` the agent can capture and forward them, but this sub-feature is **disabled by default** **[R18]**:

```text
NEW_RELIC_APPLICATION_LOGGING_FORWARDING_CONTEXT_DATA_ENABLED=true
```

(or `<contextData enabled="true" include="" exclude="" />` in the agent configuration file).

| Detail **[R18]** | |
| --- | --- |
| Attribute naming | Prefixed with `context.`, so `OrderId` becomes `context.OrderId` |
| Value conversion | The agent tries `Newtonsoft.Json.JsonConvert.SerializeObject`, then `.ToString()`, and as a last resort sends the type name |
| Filtering | `include` and `exclude` lists of attribute names; an empty `include` means "include everything" |

> **Warning** - Without this setting only the **formatted message** arrives. Your structured logging
> investment (typed properties, stable names) would then be visible only as text in the message.
> Enable it, and use `include`/`exclude` to keep sensitive or noisy keys out
> ([06 - section 6](06-structured-logging-and-scopes.md#6-personal-data-and-secrets)).

### 5.3 What about `EventId`?

The event id is what alerts should key on ([04](04-event-ids-and-naming.md)). The New Relic documentation
reviewed for this module describes message forwarding and *context data*, but **does not state how an
`ILogger` `EventId` is represented**. Do not assume.

**Recommendation.** Before building alerts, send a known record, such as `4007` from `ORD-1007`, and
look at the stored event in your account. Then confirm the id and the name are there as attributes you
can query. If they are not, add them explicitly as template placeholders so they travel as context data,
or use the OpenTelemetry route below, which has documented switches for the id.

### 5.4 Avoid double billing

If you already forward logs through another mechanism, **disable it** when you enable in-agent
forwarding; otherwise each record is sent twice and, depending on your account, billed twice **[R18]**.
Automatic forwarding is on by default, which can affect security, compliance, billing and performance;
New Relic documents how to disable it **[R18]**.

### 5.5 Obfuscation is not a privacy design

The backend obfuscates number patterns that look like card or social security numbers by default, but
New Relic states you may need to hash or mask additional information yourself **[R18]**. Keep
sensitive data out of logs in the first place ([09 - section 4](09-enterprise-guidelines.md#4-security-and-privacy)).

---

## 6. The OpenTelemetry route

An alternative is to export logs through OpenTelemetry (OTLP) from the worker, which keeps the
application vendor-neutral. It matters here because of event ids:

| Behaviour | Detail |
| --- | --- |
| `EventId.Id` | Exported as the attribute `logrecord.event.id` **only when** the environment variable `OTEL_DOTNET_EXPERIMENTAL_OTLP_EMIT_EVENT_LOG_ATTRIBUTES` is enabled **[R19]** |
| `EventId.Name` | A later change describes the name being exported as the log record's `EventName` by default **[R20]** |
| Scopes | The OTLP exporter can export `ILogger` scopes as attributes, if `IncludeScopes` is enabled on the OpenTelemetry logger options **[R26]** |

Behaviour varies with the exporter version, so verify it on the version you ship. If your alerts key on
the numeric id and you choose this route, **enable the environment variable or the id will not arrive as
an attribute**.

### 6.1 Not losing error records (Azure Monitor exporter)

The sample worker in `src/OrderFlow.Functions` sets these, in
[FunctionsTelemetry.cs](../src/OrderFlow.Functions/Diagnostics/FunctionsTelemetry.cs) and `Program.cs`:

| Risk | Cause | Setting |
| --- | --- | --- |
| Error and Critical records silently dropped under load | Since `Azure.Monitor.OpenTelemetry.Exporter` 1.6.0 traces are rate-limited to 5 per second by default, and trace-based log sampling (on by default) drops every log whose trace was not sampled. Every log inside an invocation carries the worker's invocation span | `EnableTraceBasedLogsSampler = false`: traces stay sampled, logs are always kept |
| The `message` column shows `Order {OrderId} rejected: {Reason}` | The exporter uses the exception message, then `FormattedMessage`, then the raw template | `IncludeFormattedMessage = true` on the OpenTelemetry logger options |
| A worker that fails to build or start leaves no trace | The telemetry pipeline does not exist yet, so nothing is exported | `Program.cs` catches, writes one `WorkerStartupFailed 9102` line with the build versions to **stderr** (the Functions host forwards worker stderr to its own logs), logs and flushes it if the host was built, then rethrows |

Already handled without extra code: exceptions thrown by a function are logged at Error by the worker
itself (with function name and invocation id in scope) and pass through `BuildInfoLogProcessor`, and
`EnableUserCodeException` is on by default with `FunctionsApplication.CreateBuilder`.

---

## 7. What carries over and what changes

| Component | In a Function | Why |
| --- | --- | --- |
| `LogEvents`, `LogEventCatalog` | Unchanged | Pure code |
| All `*Log.cs` classes | **Unchanged** | They write to an `ILogger` regardless of host |
| `LogScopes`, `StructuredScope` | Unchanged | Scopes are an `ILogger` feature; whether they reach the backend depends on the agent or exporter (section 5, section 6) |
| `OrderProcessor`, validator, inventory, payment, shipping | Unchanged | Business code |
| `OrderFlowOptions` and its binding | Unchanged | Same configuration system; values come from app settings |
| `Program.cs` | **Rewritten** | `FunctionsApplication.CreateBuilder`, `ConfigureFunctionsWebApplication`, and the OpenTelemetry or New Relic setup replace the console host |
| `OrderFlowWorker` (a `BackgroundService` that stops the app) | **Replaced** | A function method on a trigger calls `OrderProcessor.ProcessAsync` instead |
| `AddCommandLine` aliases | **Dropped** | No command line to attach them to |
| Console formatter selection | **Mostly irrelevant** | Delivery is through the logging pipeline, not stdout |
| `StartAsync`/`WaitForShutdownAsync` pattern | **Dropped** | The Functions host owns the lifecycle |
| `LogEventAuditReporter` | **Has no place to run** | There is no end of batch. See below |
| `ActivityListener` and `ActivityTrackingOptions` | **Verify** | The Functions and OpenTelemetry integrations may already provide activities; do not assume they cooperate with a second listener |

**The audit report.** The report summarises a *run*; a Function has no run, only invocations. Count
event ids as **metrics** instead, for example with a counter dimensioned by `EventId`, which has
bounded cardinality ([08 - section 8](08-observability-and-audit.md#8-using-the-idea-in-practice)).
The registry contract test ([10 - section 5](10-testing-log-output.md#5-test-3-the-registry-contract))
still applies unchanged and needs no host at all.

---

## 8. A deployment verification checklist

Check each of these in the running environment, because none was verified for this tutorial.

- [ ] The function app runs the **isolated worker** model, and the .NET version and agent version satisfy the matrix in section 4
- [ ] Log levels are set in the **worker** (code or `appsettings.json`), and `host.json` is set separately for the host
- [ ] On Linux, no level overrides rely on environment variables for categories with periods
- [ ] A test invocation produces a record for a known event id (for example `4007`)
- [ ] That record's **id** and **name** are present as queryable attributes
- [ ] Structured properties arrive (`context.OrderId`), meaning context data is enabled, and sensitive keys are excluded
- [ ] `trace.id` on the log matches the trace of the function invocation
- [ ] No second forwarder is active, so records are not duplicated
- [ ] Volume at your production levels stays below the forwarding rate limit
- [ ] An alert keyed on the id and level fires from a deliberately triggered event

---

## 9. Decision summary

| If you need... | Prefer |
| --- | --- |
| The simplest path to logs and traces in Azure | Application Insights with the isolated worker defaults **[R15][R16]** |
| Logs correlated with New Relic APM, minimum code | The New Relic .NET agent with in-agent forwarding and context data enabled **[R17][R18]** |
| Vendor neutrality and documented event-id switches | OpenTelemetry/OTLP **[R19][R20]** |
| To keep alert logic independent of the platform | Alert on event id and level, and verify how each platform represents them (section 5.3) |
| One codebase for console and Function hosting | Keep everything in `Diagnostics/` and `Services/` host-agnostic; replace only `Program.cs` and the worker |

Next: [12 - Troubleshooting and FAQ](12-troubleshooting-and-faq.md)
