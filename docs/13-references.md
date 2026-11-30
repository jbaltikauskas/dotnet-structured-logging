# 13 - References

[Documentation home](README.md) · Previous: [12 Troubleshooting and FAQ](12-troubleshooting-and-faq.md)

Every `[R#]` marker in these documents points to an entry here. Pages were reviewed on **2026-11-22**.
Vendor documentation changes; where a version, default or limit matters, check the live page.

---

## Table of contents

1. [How to read this list](#1-how-to-read-this-list)
2. [Microsoft: logging and the generator](#2-microsoft-logging-and-the-generator)
3. [Microsoft: compiler diagnostics and analyzers](#3-microsoft-compiler-diagnostics-and-analyzers)
4. [Microsoft: volume control, testing and compliance](#4-microsoft-volume-control-testing-and-compliance)
5. [Microsoft: Azure Functions](#5-microsoft-azure-functions)
6. [New Relic](#6-new-relic)
7. [OpenTelemetry](#7-opentelemetry)
8. [Other](#8-other)
9. [Index: which documents cite which reference](#9-index-which-documents-cite-which-reference)
10. [Further reading](#10-further-reading)

---

## 1. How to read this list

- **Reviewed** means the page was read for this tutorial and the cited statements were checked against it.
- **Linked, not reviewed** means a page that a reviewed source points to and that these documents mention
  but did not independently verify.
- Statements marked **Observed** in the documents do not come from here; they come from running or
  compiling code ([README - section 4](README.md#4-conventions-used-in-these-documents)).
- Quotation is avoided deliberately. The documents paraphrase and link.

---

## 2. Microsoft: logging and the generator

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R1** | Compile-time logging source generation | <https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/source-generation> | Method shapes; dynamic level; special parameters; case-insensitive template matching; parameter-order independence; method constraints; arbitrary argument count; redaction integration. **Reviewed** |
| **R2** | High-performance logging in .NET | <https://learn.microsoft.com/en-us/dotnet/core/extensions/high-performance-logging> | Costs of extension methods (boxing, per-call template parsing); the source-generated approach as the recommendation for new code; `LoggerMessage.Define` as the legacy approach and for .NET Framework/.NET Core 3.1; Pascal-case placeholders; event names used by structured stores such as Serilog; log-level guard. **Reviewed** |
| **R3** | `LoggerMessageAttribute` class | <https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.logging.loggermessageattribute> | Constructors and properties (`EventId`, `EventName`, `Level`, `Message`, `SkipEnabledCheck`); the list of constraints on an annotated method, including that it can be generic. **Reviewed** (package version 11.0.0) |
| **R4** | Logging in C# and .NET | <https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/overview> | `Logging` configuration; level values; provider-specific overrides; provider aliases; the four-step filter-rule algorithm; environment-variable `__` syntax; filter functions; scopes; message templates. **Reviewed** |
| **R5** | Logging providers in .NET | <https://learn.microsoft.com/en-us/dotnet/core/extensions/logging/providers> | The provider model; the default providers the generic host adds; `ClearProviders`. **Reviewed** |

---

## 3. Microsoft: compiler diagnostics and analyzers

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R6** | Source-generator diagnostics (`SYSLIB1001`-`SYSLIB1999`) | <https://learn.microsoft.com/en-us/dotnet/fundamentals/syslib-diagnostics/source-generator-overview> | The index of logging diagnostics and their meanings; suppression with `#pragma` or `NoWarn`. **Reviewed** |
| **R7** | SYSLIB1006: Multiple logging methods cannot use the same event ID | <https://learn.microsoft.com/dotnet/fundamentals/syslib-diagnostics/syslib1006> | The documented diagnostic for duplicate ids (**Observed** not to fire with generator 11.0.15.3018) |
| **R8** | SYSLIB1013: Don't include exception parameters as templates | <https://learn.microsoft.com/dotnet/fundamentals/syslib-diagnostics/syslib1013> | The first exception is passed implicitly. **Reviewed** |
| **R9** | SYSLIB1015: Argument is not referenced from the logging message | <https://learn.microsoft.com/dotnet/fundamentals/syslib-diagnostics/syslib1015> | A parameter with no matching template. **Reviewed** |
| **R10** | SYSLIB1025: Multiple logging methods should not use the same event name within a class | <https://learn.microsoft.com/dotnet/fundamentals/syslib-diagnostics/syslib1025> | Event-name uniqueness within a class. **Reviewed** |
| **R23** | CA1848: Use the LoggerMessage delegates | <https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1848> | The analyzer that flags direct `LogXxx` calls; off by default in .NET 10 and 11; do not suppress. **Reviewed** |
| **R24** | CA2254: Template should be a static expression | <https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2254> | Interpolated or concatenated templates; a suggestion by default. **Reviewed** |

---

## 4. Microsoft: volume control, testing and compliance

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R11** | Log sampling in .NET | <https://learn.microsoft.com/en-us/dotnet/core/extensions/log-sampling> | Sampling strategies; rules by category, level and **event id**; the rule-selection algorithm; one sampler at a time; runtime reload; per-level guidance; the `Microsoft.Extensions.Telemetry` package. **Reviewed** |
| **R12** | Log buffering in .NET | <https://learn.microsoft.com/dotnet/core/extensions/logging/log-buffering> | Global and per-request buffering, packages, configuration shape, best practices. **Reviewed** (search excerpts and API reference) |
| **R13** | `FakeLogger` (and `FakeLogger<T>`, `FakeLogCollector`, `AddFakeLogging`) | <https://learn.microsoft.com/dotnet/api/microsoft.extensions.logging.testing.fakelogger> | A logger for unit tests that captures everything logged. **Reviewed** (package `Microsoft.Extensions.Diagnostics.Testing`) |
| **R14** | Data redaction in .NET | <https://learn.microsoft.com/en-us/dotnet/core/extensions/data-redaction> | Redactors and data classification used with generated log methods. **Linked from R1, not reviewed** |
| **R27** | Unit testing C# with TUnit and .NET | <https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-csharp-with-tunit> | TUnit project shape (executable, `TUnit` package), the Microsoft.Testing.Platform-only requirement and the `global.json` opt-in for `dotnet test`, `[Test]` and awaited `Assert.That`, `[Arguments]`, the global usings, the root-namespace caveat, the project templates. **Reviewed** |

---

## 5. Microsoft: Azure Functions

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R15** | Guide for running C# Azure Functions in the isolated worker model | <https://learn.microsoft.com/en-us/azure/azure-functions/dotnet-isolated-process-guide> | Separate host and worker log configuration; logger injection and categories; the Linux limitation for dotted categories; `FunctionsApplication.CreateBuilder` loading `appsettings.json`; the OpenTelemetry integration and `telemetryMode`. **Reviewed** (search excerpts) |
| **R16** | How to configure monitoring for Azure Functions | <https://learn.microsoft.com/azure/azure-functions/configure-monitoring> | The default `worker -> host -> Application Insights` path versus the direct path; which configuration controls which. **Reviewed** (search excerpts) |
| **R25** | Develop legacy C# class library functions: Logging | <https://learn.microsoft.com/azure/azure-functions/functions-dotnet-class-library#logging> | `Console.Write` output is not captured by Application Insights (legacy class-library model). **Reviewed** (search excerpt) |

---

## 6. New Relic

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R17** | Compatibility and requirements for instrumenting Azure functions | <https://docs.newrelic.com/docs/serverless-function-monitoring/azure-function-monitoring/compatibility-requirement-azure-monitoring/> | Agent versions per .NET version; isolated and in-process support; hosting plans; Kudu, role and key requirements; triggers; distributed-tracing scope. It links to the Linux, Windows and container instrumentation guides. **Reviewed** |
| **R18** | .NET agent logs in context | <https://docs.newrelic.com/docs/logs/logs-context/net-configure-logs-context-all/> | `Microsoft.Extensions.Logging` support and versions; forwarding on by default from 9.8.0; context data off by default (from 10.4.0) and its environment variables, prefix, serialisation and filters; the 10,000 logs/minute default; double-billing warning; the linking-token scope; default obfuscation. **Reviewed** |

---

## 7. OpenTelemetry

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R19** | opentelemetry-dotnet: export `LogRecord.EventId` as attributes (change #4925, with a documentation correction in #5251) | <https://github.com/open-telemetry/opentelemetry-dotnet/issues/4925> | The attributes `logrecord.event.id` and `logrecord.event.name`; the opt-in variable `OTEL_DOTNET_EXPERIMENTAL_OTLP_EMIT_EVENT_LOG_ATTRIBUTES`. **Reviewed** (search excerpts) |
| **R20** | opentelemetry-dotnet: export the `ILogger` event name as the log record's `EventName` (change #6306) | <https://github.com/open-telemetry/opentelemetry-dotnet/issues/6306> | A change describing the event name exported by default while the id still needs the flag. **Reviewed** (search excerpt); confirm against the exporter version you use |
| **R26** | OpenTelemetry.Exporter.OpenTelemetryProtocol (package readme) | <https://www.nuget.org/packages/OpenTelemetry.Exporter.OpenTelemetryProtocol/> | `ILogger` scopes can be exported as attributes when `IncludeScopes` is enabled. **Reviewed** (search excerpt) |

---

## 8. Other

| Ref | Title | URL | Supports |
| --- | --- | --- | --- |
| **R21** | Message Templates | <https://messagetemplates.org> | The message-template syntax that structured logging builds on. **Linked from R1, not reviewed** |
| **R22** | .NET capitalization conventions | <https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/capitalization-conventions> | The Pascal-casing convention recommended for placeholder names. **Linked from R2, not reviewed** |
| **R28** | TUnit documentation and project (assertions, collections, package description) | <https://tunit.dev/docs/assertions/collections/>, <https://tunit.dev/docs/assertions/getting-started/>, <https://github.com/thomhurst/TUnit> | The `Assert.That(...)` pattern; collection assertions (`Count()`, `HasSingleItem`, `Contains`, `DoesNotContain`, `All`, `HasDistinctItems`); source-generated tests that run in parallel by default. **Reviewed** (the collections page in full; the others as search excerpts) |
| **R29** | Configuring C# debugging (Visual Studio Code) | <https://code.visualstudio.com/docs/csharp/debugger-settings> | `launch.json`, `launchSettings.json` and C# Dev Kit behaviour; the `coreclr` options (`program`, `args`, `env`, `cwd`, `console`, `preLaunchTask`, `launchSettingsProfile`) and their restrictions; why `internalConsole` is unsuitable for programs that control the console. **Reviewed** |

---

## 9. Index: which documents cite which reference

| Reference | Cited in |
| --- | --- |
| R1 | 01, 02, 03, 06, 09 |
| R2 | 01, 03, 04, 06, 09, 12 |
| R3 | 03 |
| R4 | 02, 06, 07, 08, 09, 11 |
| R5 | 08 |
| R6 | 01, 02, 03, 04 |
| R7 | 03, 04 |
| R8 | 03 |
| R9 | 03 |
| R10 | 04, 10 |
| R11 | 04, 07, 09 |
| R12 | 07, 09 |
| R13 | 10 |
| R14 | 06, 09 |
| R15 | 11 |
| R16 | 11 |
| R17 | 11 |
| R18 | 09, 11 |
| R19 | 04, 11 |
| R20 | 04, 11 |
| R21 | 01 |
| R22 | 03 |
| R23 | 09 |
| R24 | 09 |
| R25 | 11 |
| R26 | 11 |
| R27 | 10 |
| R28 | 10 |
| R29 | 02 |

---

## 10. Further reading

Pages that are outside the evidence base of this tutorial but are natural next steps:

- The OpenTelemetry documentation for .NET logging, if you intend to export through OTLP.
- Your logging backend's own documentation on how it represents `EventId`, `EventName` and scopes. This
  is the single most important thing to verify before building alerts
  ([11 - section 5.3](11-azure-functions-and-new-relic.md#53-what-about-eventid)).
- The `dotnet/runtime` and `dotnet/extensions` repositories, where the logging abstractions, the
  generator and the telemetry libraries are developed, for behaviour that changes between versions.
