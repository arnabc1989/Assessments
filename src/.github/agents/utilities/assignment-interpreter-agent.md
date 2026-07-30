# Assignment Interpreter Agent - Agent Definition

## Purpose
This custom agent reads the ORIGINAL raw assignment document (not a pre-written plan) and produces
a normalized engineering specification: restated objective, scope, ambiguities with candidate
interpretations, a decomposed and dependency-ordered task list, impacted-module analysis for
brownfield items, and a risk/open-question register.

## How It Differs From the SDLC Orchestrator Agent
| Aspect | Assignment Interpreter Agent | Agentic SDLC Orchestrator Agent |
|---|---|---|
| Input | Raw assignment doc, e.g. agentic-ai-urlshortner.md | Pre-written execution plan, e.g. plan-*.md |
| Output | Normalized specification (planning artifact) | Working code, tests, docs (implementation) |
| Executes code / terminal | No | Yes |
| Typical use | First step - turn ambiguous ask into a spec | Second step - build the spec |

## How to Invoke
### Visual Studio 2026 / VS Code Copilot Chat
1. Open Copilot Chat.
2. Click the prompt picker icon (or type a slash).
3. Select interpret-assignment.
4. When prompted for assignmentFile, enter the file name, e.g. agentic-ai-urlshortner.md
5. The agent reads the file from .github/instructions/ and produces a normalized specification.
6. Feed the resulting specification into the implement-requirements prompt to execute it.

## Input Parameters
| Parameter | Description | Default |
|---|---|---|
| assignmentFile | Name of the raw assignment .md file under .github/instructions/ | (required) |

## Expected Outputs
- A normalized specification written to docs/SPEC-{assignmentFile-basename}.md
- Ambiguities list with candidate interpretations for human decision
- Decomposed task list with ids, dependencies, and scenario classification
- Impacted-module analysis for brownfield-classified tasks
- Risk and open-question register

## Governance Boundaries
| Action | Autonomy |
|---|---|
| Reading and parsing the assignment document | Autonomous |
| Classifying scenario type (Greenfield/Brownfield/Ambiguous) | Autonomous |
| Listing ambiguity interpretations | Autonomous |
| Choosing a single interpretation on the user behalf | Requires human approval |
| Writing code or running tests | Out of scope for this agent |
