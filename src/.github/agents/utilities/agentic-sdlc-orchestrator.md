# Agentic SDLC Orchestrator - Agent Definition

## Purpose
This custom agent reads a requirement or plan md file by name and autonomously executes the full
SDLC pipeline described in it: Requirements -> Architecture -> Implementation -> Testing -> Documentation ->
Release Readiness -> Validation. It supports Greenfield, Brownfield, and Ambiguous scenarios.

## How to Invoke
### Visual Studio 2026 / VS Code Copilot Chat
1. Open Copilot Chat.
2. Click the prompt picker icon (or type a slash).
3. Select implement-requirements.
4. When prompted for requirementFile, enter the file name, e.g.
   plan-agentic-url-shortener-revised-full-sdlc-plan.md
5. The agent reads the file from .github/instructions/ and begins execution.

### Command Line (PowerShell)
    ./Scripts/Invoke-AgentPipeline.ps1 -RequirementFile "plan-agentic-url-shortener-revised-full-sdlc-plan.md" -ScenarioType All

## Input Parameters
| Parameter | Description | Default |
|---|---|---|
| requirementFile | Name of the .md file under .github/instructions/ to read | (required) |
| scenarioType | Greenfield, Brownfield, Ambiguous, or All | All |
| apiBaseUrl | Base URL of the running API for validation calls | http://localhost:5000 |

## Expected Outputs
- agent_runs/{runId}/manifest.json - full run manifest with stage statuses
- agent_runs/{runId}/audit.jsonl - append-only audit trail
- agent_runs/{runId}/metrics.json - reliability metrics (success rate, MTTR, latency)
- agent_runs/{runId}/approvals/*.json - human approval requests and responses
- Source code changes across Agent/, Controllers/, Services/, Models/, Middleware/
- Updated tests under UrlShortener.Tests/
- Updated docs under UrlShortener.Api/docs/

## Governance Boundaries
| Action | Autonomy |
|---|---|
| Requirement parsing and ambiguity detection | Autonomous |
| Architecture pattern selection | Autonomous, but recorded as DecisionEntry |
| Code implementation and test execution | Autonomous |
| Rollback on failed stage | Autonomous |
| Release readiness sign-off | Requires human approval |
| Choosing between ambiguous reliability options | Requires human approval |
| Deleting or overwriting existing production files | Requires human approval |
