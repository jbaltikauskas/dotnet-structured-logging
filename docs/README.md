# OrderFlow Logging Tutorial - Documentation Hub

This documentation set accompanies the **OrderFlow** sample application, a hands-on tutorial for
**.NET compile-time (source-generated) logging** and the techniques that matter when you run it in an
enterprise: event id governance, structured logging, scopes and correlation, filtering and sampling,
observability tooling, testing and cloud hosting.

Everything here is anchored in real code. Each concept points to the file in this repository that
demonstrates it, and every output sample was captured from an actual run of the project.

[Back to the project README](../README.md)

---

## Table of contents

1. [Who this is for](#1-who-this-is-for)
2. [Learning path](#2-learning-path)
3. [Documentation map](#3-documentation-map)
4. [Conventions used in these documents](#4-conventions-used-in-these-documents)
5. [How accuracy is maintained](#5-how-accuracy-is-maintained)
6. [Suggested ways to use this material](#6-suggested-ways-to-use-this-material)

---

## 1. Who this is for

| Reader | Start with | Goal |
| --- | --- | --- |
| Developer new to structured logging | [01 Fundamentals](01-fundamentals.md) | Understand why `LogInformation(...)` is not enough at scale and how the generator fixes it |
| Developer who will write log methods daily | [03 LoggerMessage reference](03-loggermessage-reference.md) | Know every attribute option, method shape and compiler diagnostic |
| Tech lead or architect | [04 Event IDs](04-event-ids-and-naming.md) and [09 Enterprise guidelines](09-enterprise-guidelines.md) | Define conventions, governance and review checklists for a team |
| SRE or platform engineer | [07 Configuration](07-configuration-filtering-sampling.md), [08 Observability](08-observability-and-audit.md), [11 Azure Functions and New Relic](11-azure-functions-and-new-relic.md) | Control volume, cost and delivery to a backend |
| QA or test engineer | [10 Testing log output](10-testing-log-output.md) | Assert on log contracts as part of the test suite |

**Prerequisites.** Working knowledge of C#, dependency injection and the .NET Generic Host. You do not
need prior experience with source generators.

---

## 2. Learning path

The modules are ordered so that each builds on the previous one. Follow them in sequence the first
time; afterwards they work as a reference.

| # | Module | Level | You will learn | Hands-on in this repo |
| ---: | --- | --- | --- | --- |
| 01 | [Fundamentals](01-fundamentals.md) | Foundation | The cost of classic logging, what the generator emits, comparison with the alternatives | Inspect the generated code for a real log method |
| 02 | [Getting started](02-getting-started.md) | Foundation | Build, run, read the output, change behaviour from the command line | Run all seven order scenarios, switch to JSON output |
| 03 | [LoggerMessage reference](03-loggermessage-reference.md) | Intermediate | Attribute options, four method shapes, templates, format specifiers, dynamic levels, exceptions, generics, diagnostics | Trigger each compiler diagnostic on purpose |
| 04 | [Event IDs and naming](04-event-ids-and-naming.md) | Intermediate | A registry design, ranges, `EventName` conventions, governance, a known gap and its fix | Add a new event end to end |
| 05 | [Architecture and walkthrough](05-architecture-and-walkthrough.md) | Intermediate | How the sample is structured and what each scenario logs | Trace one order through the pipeline by event id |
| 06 | [Structured logging and scopes](06-structured-logging-and-scopes.md) | Intermediate | Structured state, scopes, trace correlation, exceptions, PII | Compare plain and JSON output of one record |
| 07 | [Configuration, filtering, sampling](07-configuration-filtering-sampling.md) | Advanced | Filter algorithm, provider overrides, sampling by event id, buffering | Predict, then verify, which records a rule removes |
| 08 | [Observability and audit](08-observability-and-audit.md) | Advanced | Writing a custom `ILoggerProvider`, an audit sink, reading the audit report | Reconcile the audit numbers against the catalog |
| 09 | [Enterprise guidelines](09-enterprise-guidelines.md) | Advanced | Standards, performance, security, operations, migration playbook, checklists | Review the sample against the checklist |
| 10 | [Testing log output](10-testing-log-output.md) | Advanced | Asserting on event id, level, exception and state with `FakeLogger` and **TUnit**; data-driven scenarios; pinning alert-bearing events | Write a test for a log method and watch a rename fail it |
| 11 | [Azure Functions and New Relic](11-azure-functions-and-new-relic.md) | Advanced | Hosting differences, how the logging pipeline reaches New Relic | Map CLI flags to app settings |
| 12 | [Troubleshooting and FAQ](12-troubleshooting-and-faq.md) | Reference | Real errors and their causes | Use as a lookup |
| 13 | [References](13-references.md) | Reference | Numbered sources cited throughout | Use as a lookup |

---

## 3. Documentation map

```text
docs/
├── README.md                              this hub
├── 01-fundamentals.md
├── 02-getting-started.md
├── 03-loggermessage-reference.md
├── 04-event-ids-and-naming.md
├── 05-architecture-and-walkthrough.md
├── 06-structured-logging-and-scopes.md
├── 07-configuration-filtering-sampling.md
├── 08-observability-and-audit.md
├── 09-enterprise-guidelines.md
├── 10-testing-log-output.md
├── 11-azure-functions-and-new-relic.md
├── 12-troubleshooting-and-faq.md
├── 13-references.md
└── reference/
    └── event-catalog.md                   all 57 events: id, name, level, method, template
```

---

## 4. Conventions used in these documents

**Source markers.** A statement can come from three kinds of evidence, and the documents say which:

| Marker | Meaning |
| --- | --- |
| **[R#]** | Documented by a public source listed in [13 References](13-references.md) |
| **Observed** | Verified by running or compiling code in this repository, or in an isolated experiment, on the dates and versions stated |
| **Recommendation** | Engineering judgement. Reasonable people and organisations differ; adapt it |

**Callouts.**

> **Note** - context that clarifies a behaviour.

> **Warning** - a trap that costs time or correctness if you miss it.

> **Exercise** - a short task you can complete in this repository to confirm your understanding.

**Paths and names.** File links are relative to the document. Class and method names are written in
`code font`. Event ids are written as plain numbers, for example `4004`.

**Test framework.** Every test example in these documents uses **TUnit** (`TUnit` 1.87.12 on
Microsoft.Testing.Platform). No other test framework is used or assumed.

**Versions.** Observations were made with the .NET SDK `11.0.100`, target framework `net10.0`,
`Microsoft.Extensions.*` packages `11.0.0` and logging generator version `11.0.15.3018`, on 2026-11-22.
Generator behaviour changes between package versions (see
[03 - section 7](03-loggermessage-reference.md#7-generic-log-methods)); where it matters, the version is
named.

---

## 5. How accuracy is maintained

- **Code samples** are excerpts of files in this repository, or of the generator's real output.
- **Output samples** (console text, JSON records, event sequences, audit numbers) were captured from
  runs of this application and parsed by script rather than retyped.
- **Compiler diagnostics** quoted in [03](03-loggermessage-reference.md) and
  [12](12-troubleshooting-and-faq.md) were produced by deliberately compiling invalid code.
- **The event catalog** in [reference/event-catalog.md](reference/event-catalog.md) was generated by
  parsing the source, not edited by hand.
- **Limitations are stated, not hidden.** For example, [04](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id)
  documents a duplicate-id gap discovered while writing these documents.

If code and documentation disagree, the code is right; please fix the document in the same change.

---

## 6. Suggested ways to use this material

- **Self-study (a few sessions).** Modules 01 to 04 and the exercises give a solid working foundation.
- **Team workshop.** Run the application together, then have each person add one event (module 04
  exercise), review the pull requests against the [checklist in module 09](09-enterprise-guidelines.md#10-review-checklist),
  and compare the audit report before and after.
- **Standards kickoff.** Copy the registry pattern, the naming convention and the checklist as the
  starting point for your own logging standard, then replace the sample domain with yours.
