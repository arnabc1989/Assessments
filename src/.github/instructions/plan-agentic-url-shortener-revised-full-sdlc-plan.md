# 🎯 Agentic URL Shortener — Revised Full SDLC Plan (Aligned to Assignment .md)

## Requirement Document Mapping

| .md Section | What It Demands | Gap in Current Code |
|---|---|---|
| §4.1 Requirement Understanding | Interpret intent, resolve ambiguity, normalize to engineering spec | `AgentOrchestrator` accepts raw string, no normalization |
| §4.2 Task Decomposition | Actionable tasks with dependencies & sequencing | Linear `foreach`, no DAG |
| §4.3 Codebase Reasoning | Identify impacted modules, show architectural understanding | No brownfield impact analysis |
| §4.4 Workflow Orchestration (Critical) | DAG, entry/exit gates, parallel+sync, cross-stage context/lineage, human approval, retry/fallback/rollback/safe-stop, policy guardrails, audit tracing, reliability metrics, dynamic re-plan | All missing — only linear stub chain |
| §4.5 Engineering Output | Production code, API/schema, unit+integration tests, docs | Stubs only; one E2E test |
| §4.6 Validation & Risk | Risks, trade-offs, failure scenarios, safety guardrails | None documented or enforced |
| §4.7 Controlled Autonomy | Agents execute under boundaries; humans approve high-impact | No approval mechanism |
| §4.8 Engineering Summary | Plan/rationale, artifacts, risks, assumptions, limitations | Missing |
| §5 Deliverables | Prototype, architecture overview, 3 scenarios, setup, testing approach | Missing scenarios + docs |
| §6 Evaluation | Orchestration effectiveness, design quality, decomposition depth, risk rigor | Orchestration is main gap |

## Three Scenarios (§5 Deliverable Requirement)

### Scenario A — Greenfield: Core URL Shortener API
Demonstrates building from scratch: `POST /api/shorten`, `GET /{alias}`, `GET /api/stats/{alias}`.
Agent pipeline: Requirements → Architecture → Implement → Test → Document → Release.
*Orchestration proof*: sequential stages with entry/exit gates, confidence thresholds, human gate before release.

### Scenario B — Brownfield: Analytics & Reliability Enhancements
Demonstrates codebase reasoning on existing `ShortUrlsController` + `UrlService`.
Adds: `ClickEvent` model, `AnalyticsService`, `GET /api/analytics/{alias}`, rate-limiting middleware, `/healthz`.
*Orchestration proof*: impact analysis stage, parallel Implement+Test paths, rollback if tests fail.

### Scenario C — Ambiguous: "Make it reliable"
Demonstrates ambiguity resolution: agent asks clarifying questions, generates options (caching vs circuit-breaker vs retry policies), records decision lineage, requires human approval to select approach, then implements selected path.
*Orchestration proof*: dynamic re-plan after human choice, policy guardrail blocks unsafe cache TTL values.

## Architecture of the Orchestration Engine

```
[POST /api/agent/run  ←  PowerShell Script]
            │
    AgentOrchestrator.RunAsync(requirement, scenario)
            │
    RequirementsTask ──► [entry gate: non-empty]
            │  emits: RequirementsSpec.json → PipelineContext
    ArchitectureTask ──► [entry gate: spec exists] [exit gate: confidence > 0.85]
            │  emits: ArchitectureDecision.json → PipelineContext
            │  ◄── PolicyGuardrail (security/compliance check)
    ┌────── parallel group ──────────────────────────────────┐
    ImplementTask           TestTask           DocumentTask
    [rollback: undo files]  [rollback: reset]  [rollback: delete]
    └────────────────────── sync barrier ───────────────────┘
            │  all must succeed or rollback all
    ◄── HumanApprovalGate (writes approvals/{runId}/request.json, polls approved.json)
    ReleaseReadinessTask ──► [exit gate: checklist complete]
            │  emits: release-checklist.json
    ValidateTask ──► HTTP smoke tests → pass/fail
            │
    AuditLogger ──► agent_runs/{runId}/audit.jsonl  (every event)
    ReliabilityMetrics ──► agent_runs/{runId}/metrics.json
    RunManifest ──► agent_runs/{runId}/manifest.json  (final)
```

## Existing Code — Gaps to Fix

| File | Current State | Change Required |
|---|---|---|
| `AgentOrchestrator.cs` | linear foreach | Replace with DAG pipeline |
| `RunManifest.cs` | RunId + TaskResults only | Add: stage status, decision log, re-plan history, metrics snapshot |
| `TaskResult.cs` | Success + Confidence | Add: StageName, Artifacts, RetryCount, RollbackPerformed |
| `ImplementTask.cs` | writes .txt stub | Real: verify build + EF migration |
| `TestTask.cs` | writes .txt stub | Real: invoke `dotnet test`, parse results |
| `ValidateTask.cs` | writes .txt stub | Real: HTTP smoke tests via HttpClient |
| `ScaffoldTask.cs` | unknown stub | Map to RequirementsTask or remove |
| `ShortUrlsController.cs` | no click event logging | Add async ClickEvent log on redirect |
| `AppDbContext.cs` | UrlEntries only | Add ClickEvents DbSet |

## New Files by Concern

### Agent Core (`Agent/`)
- `PipelineContext.cs` — thread-safe shared state: requirement text, parsed spec, decision log (`List<DecisionEntry>`), artifact dictionary `string→string`, re-plan history, stage execution history
- `StageNode.cs` — name, `string[] Dependencies`, `Func<PipelineContext,bool> EntryGate`, `Func<TaskResult,bool> ExitGate`, `RetryPolicy` (max attempts, back-off), `Func<CancellationToken,Task> RollbackAction`, `bool RequiresHumanApproval`, `bool IsParallel`
- `DependencyGraph.cs` — `AddStage(StageNode)`, `Validate()` (cycle detection via DFS), `GetExecutionGroups()` (topological sort into sequential/parallel batches)
- `AgentPipeline.cs` — drives graph execution: resolves groups, dispatches parallel via `Task.WhenAll`, applies retry loop with exponential back-off, maintains rollback stack (LIFO), triggers safe-stop on unrecoverable failure, calls `AgentOrchestrator.ReplanAsync()` when upstream outputs invalidate downstream
- `HumanApprovalGate.cs` — writes `agent_runs/{runId}/approvals/{stage}-request.json`, polls for `{stage}-approved.json` with 60 s configurable timeout, auto-rejects on timeout (logged as decision)
- `PolicyGuardrail.cs` — `Evaluate(PipelineContext, StageNode)`: URL safety check (no localhost/internal IP targets), PII scan (no SSN/email in requirement), change-control rule (brownfield releases require approval flag)
- `AuditLogger.cs` — `LogEvent(runId, eventType, stage, detail)` appends to `audit.jsonl`; events: StageStarted, StageCompleted, StageFailed, RetryAttempt, RollbackExecuted, ApprovalRequested, ApprovalReceived, PolicyBlocked, RePlanTriggered
- `ReliabilityMetrics.cs` — per-stage: attempt count, success/fail, retry count, rollback count; aggregate: overall success rate %, MTTR (avg recovery time), E2E latency; serialized to `metrics.json`
- `DecisionEntry.cs` — stage, timestamp, decision text, rationale, chosen option (for ambiguous scenario)

### Agent Tasks (`Agent/Tasks/`)
- `RequirementsTask.cs` — parses requirement string, identifies ambiguous phrases (keyword list), emits `RequirementsSpec.json` with: intent, ambiguities[], normalized tasks[], scenario type (greenfield/brownfield/ambiguous)
- `ArchitectureTask.cs` — reads spec from context, selects pattern (REST+SQLite for greenfield, enhancement plan for brownfield, options list for ambiguous), emits `ArchitectureDecision.json` with rationale and impacted modules
- `ImplementTask.cs` — runs `dotnet build` via `Process`, checks exit code, emits `implementation-summary.json`; rollback: reverts any staged file changes
- `TestTask.cs` — runs `dotnet test --logger trx` via `Process`, parses TRX for pass/fail/count, emits `test-results.json`; stage fails if any test fails → triggers rollback
- `DocumentTask.cs` — reads context artifacts, generates `ARCHITECTURE.md` and scenario-specific `SCENARIO-{type}.md`, emits paths as artifacts
- `ReleaseReadinessTask.cs` — checks: tests passed, docs generated, approval received, policy cleared; emits `release-checklist.json` with each criterion status
- `ValidateTask.cs` — `HttpClient` smoke tests: POST shorten, GET redirect (302), GET stats, GET analytics; asserts expected HTTP codes; emits `e2e-validation.json`

### URL Shortener Enhancements (`Models/`, `Data/`, `Services/`, `Middleware/`, `Controllers/`)
- `Models/ClickEvent.cs` — Id, Alias, Timestamp, Referrer, UserAgent, IpAddress
- `Data/AppDbContext.cs` — add `DbSet<ClickEvent> ClickEvents`; add EF `HasIndex` on Alias+Timestamp
- `Services/IAnalyticsService.cs` — `GetSummaryAsync(alias)`, `RecordClickAsync(ClickEvent)`
- `Services/AnalyticsService.cs` — aggregates clicks by day (last 30d), top 5 referrers, peak hour; uses EF with `GroupBy`
- `Controllers/AnalyticsController.cs` — `GET /api/analytics/{alias}` returns aggregated analytics DTO
- `Controllers/AgentController.cs` — `POST /api/agent/run` (triggers orchestrator, returns runId), `GET /api/agent/run/{runId}` (returns manifest JSON), `POST /api/agent/run/{runId}/approve` (writes approval file)
- `Middleware/RateLimitingMiddleware.cs` — sliding-window 100 req/60 s per IP using `IMemoryCache`; returns HTTP 429 with `Retry-After` header
- `Middleware/HealthCheckMiddleware.cs` — `GET /healthz` checks DB connectivity, returns `{ status, db, uptime }`
- Update `ShortUrlsController.RedirectTo` — fire-and-forget `IAnalyticsService.RecordClickAsync`
- Update `Program.cs` — register new services, middleware ordering, memory cache, health check route

### PowerShell Script (`Scripts/`)
- `Scripts/Read-Instructions.ps1` — reads `agentic-ai-urlshortner.md` from path param (defaults to `.github\instructions\`), extracts text between `## 2. Scenario` and `## 3. Scope` as the requirement, POSTs to `POST /api/agent/run`, polls `GET /api/agent/run/{runId}` every 3 s until `CompletedAt` is set, prints color-coded stage summary (Green=pass, Red=fail, Yellow=pending), outputs manifest path

### Documentation (`docs/`)
- `docs/ARCHITECTURE.md` — ASCII component diagram, orchestration DAG diagram, control flow narrative, key design decisions with rationale
- `docs/SETUP.md` — prerequisites (.NET 8 SDK, SQLite), clone steps, `dotnet run`, Swagger URL, PowerShell script usage, env vars table
- `docs/ENGINEERING-SUMMARY.md` — §8 deliverable: plan/rationale, full artifact list, risks/trade-offs, assumptions, limitations, three scenario walkthroughs (what agent did, what human approved, what was validated)
- `docs/SCENARIOS.md` — detailed decomposition of each scenario with dependency graph, orchestration trace, validation outcomes

### Tests (`UrlShortener.Tests/`)
- `OrchestratorTests.cs` — unit: DAG cycle detection throws, parallel group resolution correct, retry increments metric, rollback called on fail, safe-stop on 3rd failure, gate blocks progress, re-plan triggers on context change
- `PolicyGuardrailTests.cs` — unit: localhost URL blocked, PII in requirement blocked, brownfield without approval blocked
- `AnalyticsServiceTests.cs` — unit: click aggregation by day, top referrer ranking (uses EF InMemory)
- `RateLimitingTests.cs` — integration: 101st request gets 429, Retry-After header present
- `HumanApprovalGateTests.cs` — unit: timeout auto-rejects, file presence approves
- Expand `ControllerE2ETests.cs` — add: analytics endpoint returns data, TTL expiry returns 404, rate limit hit returns 429, `/healthz` returns 200

## NuGet Packages to Add
- `UrlShortener.Api.csproj`: `Microsoft.Extensions.Caching.Memory` (rate limiter)
- `UrlShortener.Tests.csproj`: no new packages needed (Moq + InMemory + xUnit already present)

## Risk Register (§4.6)
| Risk | Mitigation |
|---|---|
| `dotnet test` in TestTask requires build artifacts | Run `dotnet build` first; fail fast with clear error |
| Human gate in prototype never approved | File-polling with configurable timeout + auto-reject path, fully audited |
| SQLite migration on ClickEvents schema change | `EnsureCreated` on startup; document migration step in SETUP.md |
| Re-plan loop could be infinite | Max 2 re-plans per run; 3rd triggers safe-stop |
| Rate limiter in-process only | Documented limitation; Redis alternative noted in ENGINEERING-SUMMARY.md |
| Parallel task failures leave partial state | Rollback stack (LIFO) ensures all parallel tasks rolled back atomically |

**Last Updated**: 2026-07-30 07:56:07

## 📝 Plan Steps
-  **Update `RunManifest.cs` — add `StageStatuses`, `DecisionLog`, `RePlanCount`, `MetricsSnapshot`, `ScenarioType` properties**
-  **Update `TaskResult.cs` — add `StageName`, `RetryCount`, `RollbackPerformed`, `ArtifactPaths` properties**
-  **Create `Agent/DecisionEntry.cs` — stage, timestamp, decisionText, rationale, chosenOption fields**
-  **Create `Agent/PipelineContext.cs` — thread-safe state bag: requirement, parsedSpec, decisions list, artifacts dictionary, stageHistory, rePlanHistory**
-  **Create `Agent/StageNode.cs` — name, dependencies array, entry/exit gate delegates, RetryPolicy record, rollback delegate, requiresHumanApproval flag, isParallel flag**
-  **Create `Agent/DependencyGraph.cs` — AddStage, Validate (DFS cycle detection), GetExecutionGroups (topological sort into sequential/parallel batches)**
-  **Create `Agent/AuditLogger.cs` — append-only JSONL writer with event types: StageStarted/Completed/Failed/Retried/RolledBack/ApprovalRequested/ApprovalReceived/PolicyBlocked/RePlanTriggered**
-  **Create `Agent/ReliabilityMetrics.cs` — per-stage counters, aggregate success rate %, MTTR calc, E2E latency, serialization to metrics.json**
-  **Create `Agent/HumanApprovalGate.cs` — write request JSON, poll for approved.json with configurable timeout, auto-reject + audit on timeout**
-  **Create `Agent/PolicyGuardrail.cs` — rule engine: URL safety (no localhost/private IP), PII scan, brownfield change-control enforcement**
-  **Create `Agent/AgentPipeline.cs` — graph-driven engine: resolve execution groups, parallel Task.WhenAll dispatch, retry loop with exponential back-off, LIFO rollback stack, safe-stop on critical failure, re-plan trigger**
-  **Refactor `Agent/AgentOrchestrator.cs` — replace linear Decompose with DependencyGraph construction (scenario-aware), delegate execution to AgentPipeline, implement ReplanAsync for dynamic re-planning**
-  **Upgrade `Agent/Tasks/RequirementsTask.cs` — parse requirement, detect ambiguities, classify scenario type, store RequirementsSpec.json in PipelineContext artifacts**
-  **Upgrade `Agent/Tasks/ArchitectureTask.cs` — read spec from context, select pattern per scenario type, emit ArchitectureDecision.json with rationale + impacted modules, record DecisionEntry**
-  **Upgrade `Agent/Tasks/ImplementTask.cs` — run `dotnet build` via Process, check exit code, emit implementation-summary.json; define rollback delegate**
-  **Upgrade `Agent/Tasks/TestTask.cs` — run `dotnet test --logger trx` via Process, parse TRX XML for pass/fail/count, emit test-results.json; fail stage (triggers rollback) if any test fails**
-  **Create `Agent/Tasks/DocumentTask.cs` — read context artifacts, generate ARCHITECTURE.md and scenario-specific SCENARIO-{type}.md, emit artifact paths**
-  **Create `Agent/Tasks/ReleaseReadinessTask.cs` — check all upstream criteria (tests passed, docs present, approval received, policy cleared), emit release-checklist.json**
-  **Upgrade `Agent/Tasks/ValidateTask.cs` — HttpClient smoke tests: POST shorten, GET redirect (assert 302), GET stats, GET analytics, emit e2e-validation.json with per-check status**
-  **Create `Models/ClickEvent.cs` — Id, Alias, Timestamp, Referrer, UserAgent, IpAddress**
-  **Update `Data/AppDbContext.cs` — add `DbSet<ClickEvent> ClickEvents` with HasIndex on Alias+Timestamp**
-  **Create `Services/IAnalyticsService.cs` + `Services/AnalyticsService.cs` — RecordClickAsync, GetSummaryAsync (clicks by day last 30d, top referrers, peak hour)**
-  **Create `Controllers/AnalyticsController.cs` — `GET /api/analytics/{alias}` with XML doc comments, returns aggregated DTO**
-  **Create `Controllers/AgentController.cs` — POST /api/agent/run, GET /api/agent/run/{runId}, POST /api/agent/run/{runId}/approve endpoints with XML doc comments**
-  **Update `Controllers/ShortUrlsController.cs` — inject IAnalyticsService, fire-and-forget RecordClickAsync in RedirectTo action**
-  **Create `Middleware/RateLimitingMiddleware.cs` — sliding-window 100 req/60 s per IP via IMemoryCache, HTTP 429 + Retry-After header**
-  **Create `Middleware/HealthCheckMiddleware.cs` — GET /healthz, checks DB connectivity via EF `CanConnectAsync`, returns JSON status**
-  **Update `Program.cs` — register IAnalyticsService, AddMemoryCache, RateLimitingMiddleware, health check route, AgentOrchestrator scoped (not singleton for state isolation)**
-  **Update `UrlShortener.Api.csproj` — add `Microsoft.Extensions.Caching.Memory` package reference**
-  **Create `Scripts/Read-Instructions.ps1` — read .md file, extract scenario requirement text, POST to /api/agent/run, poll /api/agent/run/{runId} every 3 s, print color-coded stage summary, output manifest path**
-  **Create `UrlShortener.Tests/OrchestratorTests.cs` — unit tests: DAG cycle detection, parallel group resolution, retry increments, rollback on failure, safe-stop on 3rd failure, gate blocks, re-plan triggers**
-  **Create `UrlShortener.Tests/PolicyGuardrailTests.cs` — unit tests: localhost blocked, PII blocked, brownfield without approval blocked**
-  **Create `UrlShortener.Tests/AnalyticsServiceTests.cs` — unit tests using EF InMemory: click aggregation by day, top referrer ranking, peak hour calc**
-  **Create `UrlShortener.Tests/RateLimitingTests.cs` — integration: 101st request returns 429, Retry-After header present**
-  **Create `UrlShortener.Tests/HumanApprovalGateTests.cs` — unit: timeout auto-rejects and audits, file presence triggers approval**
-  **Expand `UrlShortener.Tests/ControllerE2ETests.cs` — add analytics, TTL expiry 404, rate limit 429, /healthz 200 test cases**
-  **Create `docs/ARCHITECTURE.md` — ASCII component diagram, orchestration DAG, control flow, key design decisions with rationale**
-  **Create `docs/SETUP.md` — prerequisites, clone/run steps, Swagger URL, PowerShell script usage, environment variables table**
-  **Create `docs/SCENARIOS.md` — detailed walkthrough of all 3 scenarios: dependency graph, orchestration trace, human approval points, validation outcomes**
-  **Create `docs/ENGINEERING-SUMMARY.md` — §4.8 deliverable: plan/rationale, full artifact list, risks/trade-offs, assumptions, limitations, evaluation criteria self-assessment**

