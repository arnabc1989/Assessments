# Normalized Engineering Specification — Interview Assignment: Agentic URL Shortener

**Source document**: `.github/instructions/agentic-ai-urlshortner.md`
**Produced by**: Assignment Interpreter Agent
**Do not implement from this file directly** — resolve the Ambiguities section below (human decision required), then feed this specification into the `implement-requirements` prompt.

---

## 1. Restated Objective

Build and demonstrate a working URL shortener prototype whose SDLC (requirements → architecture → implementation → testing → documentation → release → validation) is executed by an agentic orchestration layer rather than manual step-by-step engineering. The system must show that an AI agent can interpret a raw requirement, decompose it into dependency-ordered tasks, reason about impacted code in an existing codebase, and execute the resulting work under human-governed controlled autonomy — producing production-quality code, tests, and documentation while tracking reliability and risk throughout. The exercise is evaluated as much on the **orchestration mechanism** itself as on the URL shortener feature set it produces. *(Source: §1 Objective)*

## 2. Scope Table

| In-Scope | Out-of-Scope |
|---|---|
| Greenfield: net-new URL shortener core APIs (§3) | Any feature not traceable to §3/§4 of the source doc |
| Brownfield: enhancements/refactors/bug fixes to the existing service (§3) | Multi-tenant, multi-region, or distributed deployment concerns (not mentioned) |
| Test and documentation improvements (§3) | Authentication/authorization (Swagger scaffolding exists but no requirement mandates enforcing it) |
| Well-defined AND ambiguous requirements (§3) | Specific analytics metrics beyond "analytics" as a category (§2) — see Ambiguity A3 |
| Agentic orchestration layer: DAG, gates, parallelism, human approval, retry/rollback/safe-stop, policy guardrails, audit trail, reliability metrics, dynamic re-plan (§4.4) | A specific persistence technology mandate — SQLite is an existing implementation choice, not a stated requirement |
| Engineering output: production code, API/schema defs, unit+integration tests, docs (§4.5) | CI/CD pipeline integration (not mentioned) |
| Validation and risk control artifacts (§4.6) | Specific reliability SLA numbers — see Ambiguity A1 |
| Controlled autonomy with human approval gates (§4.7) | UI/frontend (assignment is API/service-level only) |
| Final Engineering Summary document (§4.8) | |
| Three demonstrable scenarios: greenfield, brownfield, ambiguous (§5) | |
| Setup instructions, testing approach, limitations/trade-offs (§5) | |

## 3. Ambiguities Found

### A1 — "Reliability features" (§2, §3) — RESOLVED
The assignment says "analytics, and reliability features" and "brownfield scenarios... enhancements" without defining what reliability means quantitatively.
Candidate interpretations considered:
1. Rate limiting + health checks — protect the service from overload and expose operational health (`/healthz`).
2. Retry/circuit-breaker on outbound calls — rejected, not applicable since the service has no outbound dependencies today.
3. Caching layer to reduce DB load and improve redirect latency.
4. Combination of 1 + 3.

**Decision: Option 4 — rate limiting + health checks + caching, together.**
**Rationale**: Standard engineering practice for "reliability" on a stateless REST API is defense-in-depth across the request lifecycle: (a) rate limiting protects against abuse/overload at the edge, (b) a `/healthz` endpoint gives operators/orchestrators a readiness/liveness signal, and (c) an in-memory cache on the hot redirect path reduces database contention and latency (directly mitigating Risk R5). Option 2 (circuit breaker) is explicitly rejected because it protects against unreliable *outbound* dependencies, and this service has none — adding it would be speculative complexity with no measurable benefit, violating YAGNI. This combination doubles as the deliberately ambiguous "make it reliable" scenario required by §5: the agent still demonstrates its ambiguity-resolution reasoning at runtime, even though the target combination is fixed here as the accepted engineering answer.

### A2 — "Analytics" scope (§2) — RESOLVED
No specific metrics are named.
Candidate interpretations considered:
1. Click count only (already exists via `Clicks` field on `ShortUrl`) — insufficient, provides no new engineering signal.
2. Clicks aggregated by day/time window.
3. Clicks + referrer + peak-hour breakdown.
4. Option 3 plus per-alias dashboards/exports.

**Decision: Option 3 — clicks by day, top referrers, and peak-hour breakdown.**
**Rationale**: This is the smallest scope that meaningfully demonstrates non-trivial data aggregation (EF Core `GroupBy`, time-bucketing) and produces a genuinely useful analytics endpoint, without the disproportionate effort of dashboards/exports (option 4) that a 2–3 day exercise cannot responsibly support end-to-end (build, test, document). Option 1 was rejected because it duplicates existing functionality and would not evidence "engineering output generation" as required by §4.5.

### A3 — "Working prototype (runnable end-to-end)" (§5) — RESOLVED
Unclear whether "end-to-end" includes the orchestration layer being triggerable via a real HTTP endpoint, or just runnable via unit tests/scripts.
Candidate interpretations considered:
1. Orchestration is exercised only through xUnit tests (no live endpoint).
2. Orchestration is exposed via `POST /api/agent/run` + polling endpoints, invoked by a PowerShell script.

**Decision: Option 2 — real HTTP endpoints (`POST /api/agent/run`, `GET /api/agent/run/{runId}`, `POST /api/agent/run/{runId}/approve`) invoked by a PowerShell launcher script.**
**Rationale**: §5 explicitly lists "Working prototype (runnable end-to-end)" as a distinct deliverable from tests, implying a live, demonstrable execution path a reviewer can trigger themselves — not just green checkmarks in a test runner. Unit tests remain necessary (§4.5) but are complementary, not a substitute, per standard test-pyramid practice (unit tests verify units in isolation; an end-to-end path verifies the system as integrated). Risk R3 (no auth on the endpoint) is accepted as a documented limitation for this prototype rather than a scope blocker, since adding authentication was never a stated requirement (see Scope Table, Out-of-Scope).

### A4 — Depth of "policy guardrails for security, compliance, and change control" (§4.4) — RESOLVED
No concrete policy list is given.
Candidate interpretations considered:
1. Minimal: block unsafe URLs (localhost/private IP) only.
2. Medium: unsafe URLs + PII scan of requirement text.
3. Full: unsafe URLs + PII scan + change-control rule requiring human approval for any brownfield change to a production endpoint.

**Decision: Option 3 — full guardrail set (URL safety + PII scan + change-control approval rule).**
**Rationale**: The source text names three distinct guardrail categories — security, compliance, and change control — as a single requirement (§4.4), not alternatives to choose between. Best engineering practice is to map each named category to one concrete, testable rule rather than partially satisfying the requirement: URL safety addresses security (prevents the shortener being used to mask/target internal infrastructure), PII scanning addresses compliance (prevents sensitive data from leaking into audit artifacts), and the change-control approval rule directly operationalizes "change control" for brownfield/production-impacting work. Each rule is intentionally lightweight (regex/allow-list based) to stay proportionate to a prototype timebox while still being demonstrable and testable (see `PolicyGuardrailTests.cs` in the implementation plan).

## 4. Decomposed Task List

| Id | Description | Dependencies | Scenario | Source Section |
|---|---|---|---|---|
| T1 | Define/confirm core URL shortener API contract (shorten, redirect, stats) | — | Greenfield | §2, §4.5 |
| T2 | Design agentic orchestration DAG (stages, gates, parallel groups) | T1 | Greenfield | §4.4 |
| T3 | Implement DAG engine: dependency graph, cycle detection, topological sort | T2 | Greenfield | §4.4 |
| T4 | Implement stateful pipeline context + decision lineage recording | T3 | Greenfield | §4.4 |
| T5 | Implement human approval checkpoint mechanism | T3 | Greenfield | §4.4, §4.7 |
| T6 | Implement bounded retry, fallback, rollback, and safe-stop controls | T3 | Greenfield | §4.4 |
| T7 | Implement policy guardrail engine (per A4: URL safety + PII scan + change-control approval rule) | T3 | Greenfield | §4.4 |
| T8 | Implement audit-grade logging (append-only trail per run) | T3 | Greenfield | §4.4 |
| T9 | Implement reliability metrics tracking (success rate, retry/rollback freq, MTTR, E2E latency) | T3 | Greenfield | §4.4 |
| T10 | Implement dynamic re-plan capability with bounded re-plan count | T4, T6 | Greenfield | §4.4 |
| T11 | Analyze existing `ShortUrlsController`/`UrlService`/`ShortUrl` model for brownfield impact | T1 | Brownfield | §4.3 |
| T12 | Implement analytics enhancement (per A2: clicks/day, top referrers, peak hour) | T11 | Brownfield | §2, §4.5 |
| T13 | Implement reliability enhancement (per A1: rate limiting + health checks + caching) | T11 | Ambiguous | §2, §4.7 |
| T14 | Write unit/integration tests for orchestration engine and new features | T3–T13 | Greenfield/Brownfield | §4.5 |
| T15 | Generate architecture, setup, and scenario documentation | T1–T13 | Greenfield/Brownfield | §5 |
| T16 | Produce risk/validation register and safety guardrail documentation | T7, T13 | All | §4.6 |
| T17 | Produce Final Engineering Summary (plan, rationale, artifacts, risks, assumptions, limitations) | T1–T16 | All | §4.8 |
| T18 | Demonstrate three end-to-end scenario runs (greenfield/brownfield/ambiguous) with decomposition + orchestration + validation evidence | T1–T17 | All | §5 |

## 5. Impacted Modules (Brownfield Tasks)

| Task | Impacted Module | Nature of Impact |
|---|---|---|
| T11/T12 | `UrlShortener.Api/Models/ShortUrl.cs` | Existing `Clicks` int field is insufficient for time/referrer analytics — needs a companion `ClickEvent` model or event log |
| T11/T12 | `UrlShortener.Api/Data/AppDbContext.cs` | Needs new `DbSet` and schema change if analytics events are added |
| T11/T12 | `UrlShortener.Api/Controllers/ShortUrlsController.cs` | `RedirectTo` action currently only increments a counter — must be extended to emit an analytics event without adding latency to the redirect path |
| T11/T13 | `UrlShortener.Api/Services/UrlService.cs`, `IUrlService.cs` | May need new methods depending on chosen analytics/reliability interpretation |
| T11/T13 | `UrlShortener.Api/Program.cs` | New middleware (rate limiting/health checks) and DI registrations depend on Ambiguity A1 resolution |
| T2–T10 | `UrlShortener.Api/Agent/*` | The existing `AgentOrchestrator`, `IAgentTask`, `TaskResult`, `RunManifest`, and `Tasks/*` (`ScaffoldTask`, `ImplementTask`, `TestTask`, `ValidateTask`) implement only a linear stub chain — every §4.4 orchestration capability (DAG, gates, parallelism, retries, rollback, guardrails, audit, metrics, re-plan) is currently missing and must be added, not merely extended |

## 6. Risks and Open Questions

| # | Risk / Open Question | Type |
|---|---|---|
| R1 | ~~Ambiguities A1–A4 were unresolved~~ — **Resolved** in Section 3 above via engineering best-practice decisions; carried forward into T7/T12/T13 | Resolved |
| R2 | Existing `Agent/` folder is a thin stub (linear `foreach`, no gates/rollback/audit) — §4.4 is the assignment's stated "critical differentiator," so under-investing here directly harms the evaluation criteria in §6 of the source doc | Risk |
| R3 | No authentication exists on `/api/agent/run` (accepted per A3 decision) — must be documented as an explicit limitation in the Final Engineering Summary, not silently shipped | Accepted risk — document in T17 |
| R4 | "2–3 days" timebox (§2) may not be enough to build all of §4.4's orchestration capabilities with production polish — recommend explicitly noting trade-offs in the Final Engineering Summary (§4.8) rather than silently cutting scope | Trade-off |
| R5 | SQLite is single-writer; if a rate-limiter or analytics feature adds write contention on the redirect hot path, latency could regress | Risk |
| Q1 | Should the human approval gate be simulated (file-based polling) or require a real UI/chat interaction? | Open question — affects T5 design |
| Q2 | Should reliability metrics (T9) persist across runs for a trend view, or are per-run metrics sufficient? | Open question |

---

## Next Step

1. ~~A human must resolve Ambiguities A1–A4~~ — **Done.** All four ambiguities are resolved above with engineering-best-practice decisions and rationale (A1: rate limiting + health checks + caching; A2: clicks/day + top referrers + peak hour; A3: real HTTP endpoints + PowerShell launcher; A4: full guardrail set — URL safety + PII scan + change-control approval).
2. Feed this file into the `implement-requirements` prompt (`.github/prompts/implement-requirements.prompt.md`) to begin execution of tasks T1–T18 under full orchestration governance.
