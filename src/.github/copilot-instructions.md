# GitHub Copilot Workspace Instructions - Agentic URL Shortener

## Project Overview
This is a production-grade .NET 8 URL Shortener API with an embedded Agentic SDLC Orchestration Layer.
The project demonstrates end-to-end SDLC automation using an agentic execution model across three scenarios:
- Greenfield - build the core URL shortener API from scratch
- Brownfield - add analytics, rate limiting, and reliability enhancements to the existing service
- Ambiguous - interpret make it reliable, resolve ambiguity, present options, require human approval, then implement

## Solution Structure
- UrlShortener.Api/ Main API project (.NET 8 Web API)
  - Agent/ Agentic orchestration engine
    - Tasks/ SDLC stage task implementations
    - AgentOrchestrator.cs Top-level orchestrator (DAG-driven)
    - AgentPipeline.cs Parallel execution engine with retry/rollback
    - DependencyGraph.cs DAG builder, cycle detection, topological sort
    - StageNode.cs DAG node: gates, retry policy, rollback
    - PipelineContext.cs Shared cross-stage state and decision lineage
    - HumanApprovalGate.cs File-based approval checkpoint
    - PolicyGuardrail.cs Security/compliance/change-control rules
    - AuditLogger.cs Append-only JSONL audit trail
    - ReliabilityMetrics.cs Success rate, MTTR, E2E latency tracking
    - RunManifest.cs Per-run execution manifest
    - TaskResult.cs Stage result with retry/rollback metadata
  - Controllers/ REST API controllers
  - Services/ Business logic (UrlService, AnalyticsService)
  - Data/ EF Core DbContext and migrations
  - Models/ Domain models (UrlEntry, ClickEvent)
  - DTOs/ Request/response DTOs
  - Middleware/ Rate limiting, health check middleware
  - docs/ Architecture, setup, engineering summary docs
  - Scripts/ PowerShell automation scripts
  - .github/ Copilot agent, prompts, instructions
    - copilot-instructions.md THIS FILE, always-on workspace context
    - instructions/ Scoped instruction files
    - agents/utilities/ Agent definition files
    - prompts/ Reusable parameterized prompt files
- UrlShortener.Tests/ xUnit test project

## Tech Stack
- Runtime: .NET 8
- Web Framework: ASP.NET Core 8 Web API
- ORM: Entity Framework Core 8 (SQLite)
- Testing: xUnit 2.4, Moq 4.18, EF InMemory, Microsoft.AspNetCore.Mvc.Testing
- API Docs: Swashbuckle / Swagger (OpenAPI 3)
- Caching: Microsoft.Extensions.Caching.Memory
- Serialization: System.Text.Json
- Scripting: PowerShell 7+

## Coding Standards (enforce in all generated code)
- Nullable enabled - all nullability must be annotated
- ImplicitUsings enabled - no redundant using statements for BCL types
- All public types and members must have XML doc comments
- All async methods must be async Task / async Task of T - never Task.Result or .Wait()
- Use ILogger of T for logging - no Console.WriteLine in production code
- CancellationToken must be threaded through all async call chains
- No hardcoded connection strings, secrets, or credentials - use IConfiguration
- All controller actions must have Produces, Consumes, and response code XML tags
- File I/O must use async variants (File.WriteAllTextAsync, File.ReadAllTextAsync)

## Agent Governance Constraints
- The master plan is at: .github/instructions/plan-agentic-url-shortener-revised-full-sdlc-plan.md
- Every orchestration run MUST emit artifacts to agent_runs/{runId}/
- No stage may be skipped - all plan steps must be traceable to an artifact
- Human approval is required before ReleaseReadinessTask executes
- Maximum 2 dynamic re-plans per run - 3rd failure triggers safe-stop
- All agent decisions must be recorded as DecisionEntry objects in PipelineContext
- Policy guardrails run before every stage - a blocked stage must be audit-logged

## Key API Endpoints
- POST /api/shorten - Create a short URL
- GET /{alias} - Redirect to original URL (logs ClickEvent)
- GET /api/stats/{alias} - Click count and expiry stats
- GET /api/analytics/{alias} - Aggregated analytics (clicks/day, referrers, peak hour)
- GET /healthz - Health check (DB connectivity and uptime)
- POST /api/agent/run - Trigger agentic SDLC pipeline
- GET /api/agent/run/{runId} - Get run manifest/status
- POST /api/agent/run/{runId}/approve - Human approval for a stage gate

## Three Scenario DAG (summary)
- Greenfield:  Req -> Arch -> [Impl + Test + Doc in parallel] -> HumanApproval -> Release -> Validate
- Brownfield:  Req -> ImpactAnalysis -> Arch -> [Impl + Test + Doc in parallel] -> HumanApproval -> Release -> Validate
- Ambiguous:   Req -> AmbiguityResolution -> HumanChoice -> Arch -> [Impl + Test + Doc in parallel] -> HumanApproval -> Release -> Validate
