# 09 - Enterprise Guidelines

[Documentation home](README.md) · Previous: [08 Observability and audit](08-observability-and-audit.md) · Next: [10 Testing log output](10-testing-log-output.md)

Source-generated logging is a mechanism. This module turns it into a practice a team can adopt:
standards, message design, performance, security, reliability, operations, library versus
application rules, a migration playbook, anti-patterns and a review checklist.

**How to read the "basis" column.** Each guideline is tagged with where it comes from:
**Doc** = stated by a public source in [13 References](13-references.md); **Observed** = verified in this
repository; **Rec** = engineering judgement you should adapt to your organisation.

---

## Table of contents

1. [Standards and governance](#1-standards-and-governance)
2. [Message design](#2-message-design)
3. [Performance](#3-performance)
4. [Security and privacy](#4-security-and-privacy)
5. [Reliability](#5-reliability)
6. [Operations](#6-operations)
7. [Libraries versus applications](#7-libraries-versus-applications)
8. [Migration playbook](#8-migration-playbook)
9. [Anti-patterns](#9-anti-patterns)
10. [Review checklist](#10-review-checklist)
11. [Exercises](#11-exercises)

---

## 1. Standards and governance

### 1.1 A team standard

| Decision | Recommended standard | Basis |
| --- | --- | --- |
| Method shape | Pick **one** (static extension is the least ceremony) and use it everywhere. This sample uses four only for teaching | Rec |
| Organisation | One log class per component, named `<Component>Log`, kept in a dedicated folder | Rec |
| Event ids | A registry of `const int`, one nested class per subsystem, ranges allocated centrally ([04](04-event-ids-and-naming.md)) | Rec |
| Event names | `EventName = nameof(Method)`, with documented exceptions | Rec, **Observed** here |
| Placeholders | PascalCase, one name per concept across the codebase | Doc **[R2]** |
| Levels | Fixed in the attribute unless the same fact genuinely varies in severity ([03 - section 5](03-loggermessage-reference.md#5-log-levels-fixed-and-dynamic)) | Rec |
| Ownership | The registry file has named owners; changes need their review | Rec |

### 1.2 Enforce, do not hope

A convention that is not checked by the build decays. Three mechanisms, all verified for this document:

**a) Make the generator's diagnostics errors.** This project does it for everything with
`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. To be selective:

```xml
<WarningsAsErrors>$(WarningsAsErrors);SYSLIB1002;SYSLIB1013;SYSLIB1015;SYSLIB1025</WarningsAsErrors>
```

**Observed:** promoting `SYSLIB1015` this way turned an unreferenced-argument warning into
`error SYSLIB1015: Argument 'orderId' is not referenced from the logging message`.

**b) Forbid direct `LogXxx(...)` calls and non-constant templates.** Two analyzer rules cover this:

| Rule | Detects | Default |
| --- | --- | --- |
| `CA1848` Use the LoggerMessage delegates | Calls to `LogInformation`, `LogDebug` and friends **[R23]** | Off in .NET 10 and 11 |
| `CA2254` Template should be a static expression | String interpolation or concatenation in a template **[R24]** | Suggestion |

Raise them to errors in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.CA1848.severity = error
dotnet_diagnostic.CA2254.severity = error
```

**Observed:** with those lines, a direct `logger.LogInformation("Direct call {Name}", name)` fails the
build with `CA1848`, and `logger.LogWarning($"Interpolated {name}")` fails with both `CA1848` and
`CA2254`. **Observed:** this repository contains **zero** direct `LogXxx` calls, and builds with `0 Error(s)`
and `0 Warning(s)` with both rules at error severity. The documentation says not to suppress
`CA1848` **[R23]**.

**c) Test the contract.** The compiler does not catch a reused event id
([04 - section 7](04-event-ids-and-naming.md#7-known-limitation-duplicate-use-of-one-event-id)); a unit
test does ([10](10-testing-log-output.md)).

---

## 2. Message design

| Guideline | Why | Basis |
| --- | --- | --- |
| **One event per situation worth distinguishing**, not one per code line | Alerts and dashboards need a small, meaningful vocabulary | Rec |
| **A template is an identity; keep it constant** | A template that varies cannot be grouped; `{OriginalFormat}` becomes useless | Doc **[R24]** |
| **Never interpolate into a template** | Loses the link between placeholder names and values and can hurt performance | Doc **[R4][R24]** |
| **Log outcomes and decisions, not narration** | `PaymentApproved` is useful; "entering method" is noise | Rec |
| **Pair start and end events** | Lets you derive durations and detect hangs (`AuthorizationStarted` / `AuthorizationAttemptCompleted`) | Rec |
| **Exactly one summary per unit of work** | One place to count outcomes (`6003 OrderOutcomeRecorded`) | Rec, **Observed** |
| **Include the identifiers someone needs to act** | A warning with no order id cannot be investigated | Rec |
| **Put units in property names** | `ElapsedMs`, `SizeBytes` | Rec |
| **Write for the on-call engineer at 03:00** | State what happened and what it affects, not an internal code path | Rec |

**Good and weak, side by side.**

| Weak | Better |
| --- | --- |
| `"Error processing"` | `"Payment declined for order {OrderId}: code {DeclineCode}, reason {Reason}, retryable {IsRetryable}"` |
| `"Done"` | `"Order {OrderId} completed: status {Status}, total {Total:F2} {Currency}, tracking {TrackingNumber}, {ElapsedMs} ms"` |
| `$"Order {id} failed"` | A template with `{OrderId}`; the id is a property, not part of the text |

**Levels in practice.** Use the guidance in [03 - section 5.4](03-loggermessage-reference.md#54-level-guidance).
Two rules of thumb: if nobody would act on a `Warning`, it is probably `Information` or `Debug`; if
something is an `Error`, someone should be able to tell what was lost.

---

## 3. Performance

| Technique | Effect | Basis | In this repo |
| --- | --- | --- | --- |
| Source generation instead of extension methods | No boxing; template parsed once, at definition | Doc **[R2]** | All 57 messages |
| The generated `IsEnabled` guard | A disabled level does no argument work | **Observed** ([01 - section 3](01-fundamentals.md#3-what-the-generator-emits)) | Automatic |
| Guard **expensive argument construction** yourself | The generated guard runs *after* your arguments have been evaluated | Rec | `OrderProcessor.CaptureSnapshot` checks `IsEnabled(Trace)` before building the snapshot |
| Put high-volume diagnostics at `Trace` | They are off in production | Rec | Per-field validation checks (`2002`, eight per order) |
| Do not format values you do not need | The audit provider never calls the formatter | **Observed** | [08 - section 2.1](08-observability-and-audit.md#21-the-provider) |
| Scopes sparingly | Each scope allocates | Rec | [06 - section 3.5](06-structured-logging-and-scopes.md#35-cost) |
| Sample or buffer | Reduces volume and cost | Doc **[R11][R12]** | Described in [07](07-configuration-filtering-sampling.md), not enabled |
| Leave `SkipEnabledCheck` off | The default guard is what keeps disabled levels free | Rec | Not used |

> **Warning - the argument evaluation trap.** `logger.Something(ExpensiveCall())` runs `ExpensiveCall()`
> every time, even when the level is disabled, because C# evaluates arguments before the call. The
> generator can remove the boxing and the template parsing; it cannot remove work *you* put in the
> argument list. Compute only cheap values inline, or guard the whole call with `IsEnabled`.

**Measure before optimising.** Microsoft's guidance links micro-benchmarks for the logging paths
**[R2]**. Use them, or your own, rather than guessing which log statements matter. This module
deliberately makes no performance numbers of its own.

---

## 4. Security and privacy

| Rule | Detail | Basis |
| --- | --- | --- |
| **Never log secrets** | Passwords, tokens, keys, connection strings | Rec |
| **Mask financial identifiers before they reach a logger** | `MaskedCard` is the only card representation that reaches `AuthorizationStarted` | **Observed** |
| **Do not log direct identifiers by default** | The customer email is never logged; **Observed:** zero matches for `example.com` in a full run | **Observed** |
| **Mind exception messages and `ToString()`** | They are the usual accidental leak | Rec |
| **Classify and redact when a value must be logged** | Classify the parameter, register a redactor per classification, enable redaction on the logging builder | Doc **[R1][R14]** |
| **Treat logs as sensitive data stores** | Access control, retention limits and deletion processes apply to them | Rec |
| **Guard against log forging** | User-controlled text containing newlines can imitate extra lines in a text sink. Structured sinks reduce the risk; sanitise at the boundary when you must emit plain text | Rec |
| **Do not rely on backend obfuscation alone** | A backend may mask patterns that look like card or SSN numbers, but you must still hash or mask other data yourself **[R18]** | Doc **[R18]** |

**Recommendation.** Prefer not logging a sensitive value. Redaction is the second choice, and the output
must be reviewed to confirm that nothing leaks. This project avoids sensitive data instead of
redacting it, and does **not** implement the redaction stack.

---

## 5. Reliability

| Guideline | Detail | Basis |
| --- | --- | --- |
| **Logging must not break the business flow** | A custom provider must never throw from `Log` | Rec |
| **Log at boundaries, once** | Log an exception where it is handled, not at every layer it crosses | Rec |
| **Make exit logging unconditional** | A disposable timer logs completion even when the work throws (`StageTimer`) | **Observed** |
| **Do not depend on scopes for error context** | Scopes end before `catch` blocks run; pass what an error record needs as arguments | **Observed** ([06 - section 3.4](06-structured-logging-and-scopes.md#34-a-trap-scopes-end-before-catch-blocks)) |
| **Carry a correlation identifier everywhere** | `TraceId` for tools, `CorrelationId` for people | **Observed** |
| **Flush before exit** | `RunAsync` disposes the providers before your shutdown logs can be written; `StartAsync` + `WaitForShutdownAsync` avoids it | **Observed** |
| **Validate configuration at startup** | `ValidateOnStart` turns a bad setting into an immediate, logged failure | **Observed** |
| **Hook the last-chance handlers** | `AppDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` are logged as `1009` and `1010` | **Observed** |
| **Failing safe on compensation** | A failed compensating action is its own critical event (`6005`) with both exceptions | **Observed** |

---

## 6. Operations

**Alerting.** Key alerts on `(EventId, Level)`, not on message text. `4007 CircuitBreakerOpened` at
`Critical` is a page; `4002 TransientGatewayFailure` at `Warning` is a rate to watch. Because `4001`
appears at several levels, an alert on the id alone would fire for routine retries.

**Dashboards.** Count by event id over time, split by category. A stable id gives a metric that survives
rewording.

**Runbooks.** Link a runbook to an event id. Put the id in the runbook title so it can be found by
searching a ticket.

**Volume budget.** Estimate records per request by multiplying the events per scenario by your
request rate. The [scenario table in 05](05-architecture-and-walkthrough.md#41-captured-event-sequences) shows
a realistic spread: a clean order is 38 records, a retried order 43, a rejected order 20, with `Trace`
and `Debug` accounting for most of them (160 of the 245 audit-counted records in one run were `Trace` or
`Debug`). Disable those in production and the volume falls accordingly.

**Environments.** Use the profiles in [07 - section 8](07-configuration-filtering-sampling.md#8-recommended-profiles).
Make level changes possible **without a redeploy**; that is what configuration is for.

**Change management.** Treat the registry as an API. Additions are cheap; renumbering, reusing and
renaming are not ([04 - section 8](04-event-ids-and-naming.md#8-governance-rules)).

**Smoke test the contract.** Run a fixed scenario set in CI and check the audit report
([08 - section 8](08-observability-and-audit.md#8-using-the-idea-in-practice)).

---

## 7. Libraries versus applications

| Concern | Application | Library |
| --- | --- | --- |
| Configures providers | Yes, in `Program.cs` | **Never**; accept an `ILogger` or `ILogger<T>` and let the host decide |
| Event id range | Owns its registry | Reserve a range that cannot collide with consumers' ranges, and document it |
| Public contract | Ids are an internal operational contract | Ids and names are part of the public API; changing them is a breaking change |
| Default noise | Tuned per environment | Be conservative; avoid `Information` on hot paths and let consumers raise the level |
| Dependencies | Free to use the full stack | Depend only on `Microsoft.Extensions.Logging.Abstractions` |

**Recommendation.** For a shared library, publish a short "logging contract" page listing each id, name,
level and meaning, and version it with the package.

---

## 8. Migration playbook

Moving an existing codebase from `LogInformation(...)` calls to generated methods.

1. **Baseline.** Count the calls: search for `\.Log(Trace|Debug|Information|Warning|Error|Critical)\(`.
   Record the number; it is your progress metric.
2. **Group by component.** One log class per component. Start with the hottest or most alert-relevant.
3. **Allocate ids.** Create the registry and a range per component ([04](04-event-ids-and-naming.md)).
4. **Convert one component.** For each call, write the attribute (level, id, name, template), a method
   with typed parameters, and replace the call. Keep the **template text** unchanged where alerts or
   dashboards match on it.
5. **Build with the generator diagnostics as errors.** Fix every mismatch the compiler finds; expect
   several, because the old calls were never checked.
6. **Verify behaviour.** Compare a run before and after with the audit report or a log diff.
7. **Enable `CA1848` at warning** for the migrated project, then at error when the count reaches zero.
8. **Repeat per component, then lock it in** with the build rules from section 1.2.

**Example transformation.**

```csharp
// Before
logger.LogWarning("Insufficient stock for sku {Sku} on order {OrderId}: requested {Requested}, available {Available}",
    sku, orderId, requested, available);

// After: the call site
_log.InsufficientStock(sku, orderId, requested, available, shortfall);

// After: the definition, in InventoryLog
[LoggerMessage(
    EventId = LogEvents.Inventory.InsufficientStock,
    EventName = nameof(InsufficientStock),
    Level = LogLevel.Warning,
    Message = "Insufficient stock for sku {Sku} on order {OrderId}: requested {Requested}, available {Available}, short {Shortfall}")]
public partial void InsufficientStock(string sku, string orderId, int requested, int available, int shortfall);
```

> **Note** - The "after" template gained a `{Shortfall}` placeholder. When you convert, you will often
> notice information that was missing from the original message.

---

## 9. Anti-patterns

| Anti-pattern | Problem | Instead |
| --- | --- | --- |
| String interpolation in a log call or template | Loses structure and grouping; may allocate | A constant template with placeholders |
| One event id reused for different meanings | Alerts and dashboards silently merge them | Unique ids; test for duplicates |
| Putting the id or code in the message text | Redundant and drifts from the real id | Use `EventId`; query by field |
| Log, then rethrow, at every layer | The same failure is logged many times | Log once, where it is handled |
| Logging whole objects | Unpredictable output, size and leaks | Log the few scalar fields you need |
| Everything at `Information`, or everything at `Error` | Levels stop meaning anything | Apply the level guidance |
| Inconsistent property names (`OrderId`, `orderID`, `Id`) | Queries miss records | One name per concept |
| Logging inside tight loops above `Trace` | Volume and cost explode | `Trace`, or log a summary |
| Using logs as a database or event bus | Logs are sampled, dropped and delayed | Persist business events properly |
| Swallowing an exception after logging it | Hides failures from callers | Log and either handle or rethrow deliberately |
| Relying on scopes for essential error context | Scopes end before `catch` | Pass it as an argument |
| Changing a template to "improve" it without telling anyone | Breaks alerts keyed on the text | Prefer alerts on id; if text changes, version it |
| Adding a sampler or filter in code that operations cannot change | Incidents need a redeploy | Keep rules in configuration |

---

## 10. Review checklist

Copy this into a pull request template. A log change is ready when every box is ticked.

**Definition**
- [ ] The event is in the registry, with the next free id in the owning range
- [ ] No existing id is reused, renumbered or repurposed; retired ids are kept with a note
- [ ] `EventName` is set (`nameof(Method)`), and unique
- [ ] The level is justified; a dynamic level is used only where the same fact varies in severity
- [ ] The template is constant, uses PascalCase placeholders, and every placeholder has an argument
- [ ] Units are in property names; numbers are numbers
- [ ] The first `Exception` parameter is the record's exception and is **not** in the template

**Call site**
- [ ] The call uses the generated method; there is no direct `LogXxx(...)` call
- [ ] No expensive argument is computed unless the level is enabled
- [ ] The event is logged once, at the layer that handles the condition
- [ ] Information needed by an error record is an argument, not only a scope

**Safety**
- [ ] No secrets, tokens or direct identifiers are logged; sensitive values are masked or redacted
- [ ] Exception messages and `ToString()` results have been reviewed for leaks

**Operations**
- [ ] The scenario that triggers the event exists in the test or smoke suite
- [ ] Any alert or dashboard is keyed on the id (and level), not on text
- [ ] The event catalog document is updated in the same change
- [ ] The expected volume at production levels is acceptable

---

## 11. Exercises

> **Exercise 1 - review this sample.** Walk the checklist in section 10 against this repository. Where does
> it deviate? (Expect: four method shapes where a standard would pick one; log facades constructed by hand
> instead of through DI; a duplicate-id test missing; a generic wrapper that is no longer needed on the
> 11.0.0 generator.)

> **Exercise 2 - raise the bar.** Add the `CA1848` and `CA2254` lines from section 1.2 to
> `.editorconfig`. **Observed** on a copy of this project: it still builds with 0 warnings and 0
> errors. Then add a direct `logger.LogInformation("test")` and confirm that it now fails.

> **Exercise 3 - write a migration.** Take the 5-line snippet from section 8 and convert two more
> invented calls: one with an exception and one whose level depends on a value.

> **Exercise 4 - pick an alert.** Using the [event catalog](reference/event-catalog.md), write alert
> rules (id plus level plus condition) for the three events you would page on and the three you would only
> dashboard. Justify each.

> **Exercise 5 - estimate volume.** For 1,000 orders per hour with the mix of scenarios in the batch,
> estimate records per hour at `Trace`, at `Information` and at `Warning`. Use the counts from
> [05 - section 4.1](05-architecture-and-walkthrough.md#41-captured-event-sequences) and the levels in the
> catalog.

Next: [10 - Testing log output](10-testing-log-output.md)
