using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.RegularExpressions;
using UrlShortener.Api.Agent.Tasks;

namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// DAG-driven agentic SDLC orchestrator. Builds a dependency graph of stages for the
    /// classified scenario (Greenfield/Brownfield/Ambiguous), executes sequential and
    /// parallel stage groups, enforces policy guardrails, records audit/decision lineage,
    /// gates release on human approval, retries failed stages with bounded attempts and
    /// LIFO rollback, and tracks reliability metrics for the run.
    /// </summary>
    public class AgentOrchestrator
    {
        private static readonly Regex AmbiguousLanguage = new(
            @"\b(make it reliable|improve performance|enhance|optimize|make it better)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly ILogger<AgentOrchestrator> _log;
        private readonly IConfiguration _cfg;
        private readonly PolicyGuardrail _guardrail;
        private readonly AuditLogger _audit;
        private readonly HumanApprovalGate _approvalGate;
        private readonly ReliabilityMetrics _metrics;

        private const int MaxRePlans = 2;

        public AgentOrchestrator(
            ILogger<AgentOrchestrator> log,
            IConfiguration cfg,
            PolicyGuardrail guardrail,
            AuditLogger audit,
            HumanApprovalGate approvalGate,
            ReliabilityMetrics metrics)
        {
            _log = log;
            _cfg = cfg;
            _guardrail = guardrail;
            _audit = audit;
            _approvalGate = approvalGate;
            _metrics = metrics;
        }

        public async Task<RunManifest> RunAsync(string requirement, CancellationToken ct = default)
        {
            var runId = Guid.NewGuid().ToString("N");
            var stopwatch = Stopwatch.StartNew();

            var scenarioType = ClassifyScenario(requirement);
            var context = new PipelineContext { RunId = runId, Requirement = requirement, ScenarioType = scenarioType };

            var manifest = new RunManifest
            {
                RunId = runId,
                Requirement = requirement,
                ScenarioType = scenarioType,
                StartedAt = DateTime.UtcNow
            };

            await _audit.LogAsync(runId, "RunStarted", new { requirement, scenarioType }, ct);

            var piiResult = _guardrail.ScanForPii(requirement);
            if (!piiResult.Allowed)
            {
                await _audit.LogAsync(runId, "PolicyBlocked", piiResult, ct);
                manifest.Failed = true;
                manifest.CompletedAt = DateTime.UtcNow;
                await PersistManifestAsync(runId, manifest, ct);
                _metrics.RecordRun(success: false, retryCount: 0, rollbackCount: 0, stopwatch.Elapsed);
                return manifest;
            }

            var graph = BuildGraph(scenarioType);
            var completedStages = new Stack<StageNode>();
            var totalRetries = 0;
            var totalRollbacks = 0;

            foreach (var level in graph.GetExecutionLevels())
            {
                var gatedStage = level.FirstOrDefault(s => s.RequiresHumanApproval && !_approvalGate.IsApproved(runId));
                if (gatedStage != null)
                {
                    await _audit.LogAsync(runId, "AwaitingHumanApproval", new { stage = gatedStage.Name }, ct);
                    manifest.AwaitingHumanApproval = true;
                    manifest.RePlanCount = context.RePlanCount;
                    manifest.Decisions = context.Decisions;
                    manifest.CompletedAt = DateTime.UtcNow;
                    await PersistManifestAsync(runId, manifest, ct);
                    _metrics.RecordRun(success: false, retryCount: totalRetries, rollbackCount: totalRollbacks, stopwatch.Elapsed);
                    return manifest;
                }

                var levelResults = new List<(StageNode Stage, TaskResult Result)>();

                if (level.Count == 1 || !level.All(s => s.IsParallel))
                {
                    foreach (var stage in level)
                    {
                        var result = await ExecuteStageWithRetryAsync(stage, context, runId, ct);
                        levelResults.Add((stage, result.Result));
                        totalRetries += result.Attempts - 1;
                    }
                }
                else
                {
                    var parallelTasks = level.Select(stage => ExecuteStageWithRetryAsync(stage, context, runId, ct));
                    var parallelOutcomes = await Task.WhenAll(parallelTasks);
                    for (int i = 0; i < level.Count; i++)
                    {
                        levelResults.Add((level[i], parallelOutcomes[i].Result));
                        totalRetries += parallelOutcomes[i].Attempts - 1;
                    }
                }

                foreach (var (stage, result) in levelResults)
                {
                    manifest.TaskResults.Add(result);
                    context.StageResults[stage.Name] = result;
                }

                var failedStage = levelResults.FirstOrDefault(r => !r.Result.Success);
                if (failedStage.Stage != null)
                {
                    await _audit.LogAsync(runId, "StageFailedSafeStop", new { stage = failedStage.Stage.Name, failedStage.Result.Message }, ct);
                    _log.LogWarning("Stage {Stage} failed for run {RunId}; rolling back and safe-stopping.", failedStage.Stage.Name, runId);

                    totalRollbacks += await RollbackAsync(completedStages, context, ct);

                    manifest.Failed = true;
                    manifest.RePlanCount = context.RePlanCount;
                    manifest.Decisions = context.Decisions;
                    manifest.CompletedAt = DateTime.UtcNow;
                    await PersistManifestAsync(runId, manifest, ct);
                    _metrics.RecordRun(success: false, retryCount: totalRetries, rollbackCount: totalRollbacks, stopwatch.Elapsed);
                    return manifest;
                }

                foreach (var (stage, _) in levelResults)
                    completedStages.Push(stage);
            }

            manifest.RePlanCount = context.RePlanCount;
            manifest.Decisions = context.Decisions;
            manifest.CompletedAt = DateTime.UtcNow;
            await _audit.LogAsync(runId, "RunCompleted", new { manifest.OverallConfidence }, ct);
            await PersistManifestAsync(runId, manifest, ct);
            _metrics.RecordRun(success: true, retryCount: totalRetries, rollbackCount: totalRollbacks, stopwatch.Elapsed);
            return manifest;
        }

        /// <summary>Detects deliberately vague requirement language per §5 Ambiguous scenario.</summary>
        public string ClassifyScenario(string requirement)
        {
            if (AmbiguousLanguage.IsMatch(requirement)) return "Ambiguous";
            if (requirement.Contains("existing", StringComparison.OrdinalIgnoreCase) ||
                requirement.Contains("enhance", StringComparison.OrdinalIgnoreCase) ||
                requirement.Contains("add analytics", StringComparison.OrdinalIgnoreCase))
                return "Brownfield";
            return "Greenfield";
        }

        private DependencyGraph BuildGraph(string scenarioType)
        {
            var stages = new List<StageNode>
            {
                new() { Name = "Requirements", Task = new ScaffoldTask(), DependsOn = new() }
            };

            var lastGateStage = "Requirements";

            if (scenarioType == "Ambiguous")
            {
                stages.Add(new StageNode { Name = "AmbiguityResolution", Task = new AmbiguityResolutionTask(), DependsOn = new() { lastGateStage } });
                stages.Add(new StageNode { Name = "HumanChoice", Task = new HumanChoiceTask(_approvalGate), DependsOn = new() { "AmbiguityResolution" }, RequiresHumanApproval = true });
                lastGateStage = "HumanChoice";
            }

            if (scenarioType == "Brownfield")
            {
                stages.Add(new StageNode { Name = "ImpactAnalysis", Task = new ImpactAnalysisTask(), DependsOn = new() { lastGateStage } });
                lastGateStage = "ImpactAnalysis";
            }

            stages.Add(new StageNode { Name = "Architecture", Task = new ArchitectureTask(), DependsOn = new() { lastGateStage } });

            stages.Add(new StageNode { Name = "Implement", Task = new ImplementTask(), DependsOn = new() { "Architecture" }, IsParallel = true });
            stages.Add(new StageNode { Name = "Test", Task = new TestTask(), DependsOn = new() { "Architecture" }, IsParallel = true });
            stages.Add(new StageNode { Name = "Document", Task = new DocumentTask(), DependsOn = new() { "Architecture" }, IsParallel = true });

            stages.Add(new StageNode
            {
                Name = "ReleaseReadiness",
                Task = new ReleaseReadinessTask(_approvalGate, _guardrail),
                DependsOn = new() { "Implement", "Test", "Document" },
                RequiresHumanApproval = true
            });

            stages.Add(new StageNode { Name = "Validate", Task = new ValidateTask(), DependsOn = new() { "ReleaseReadiness" } });

            var graph = new DependencyGraph(stages);
            graph.Validate();
            return graph;
        }

        private async Task<(TaskResult Result, int Attempts)> ExecuteStageWithRetryAsync(StageNode stage, PipelineContext context, string runId, CancellationToken ct)
        {
            TaskResult result = TaskResult.Fail("Not executed");
            for (int attempt = 1; attempt <= stage.MaxRetries; attempt++)
            {
                _log.LogInformation("Executing stage {Stage} (attempt {Attempt}) for run {RunId}", stage.Name, attempt, runId);
                await _audit.LogAsync(runId, "StageStarted", new { stage = stage.Name, attempt }, ct);

                result = await stage.Task.ExecuteAsync(context, ct);
                result.StageName = stage.Name;
                result.AttemptCount = attempt;

                await _audit.LogAsync(runId, "StageCompleted", new { stage = stage.Name, attempt, result.Success, result.Confidence }, ct);

                if (result.Success) return (result, attempt);

                if (attempt < stage.MaxRetries)
                {
                    var backoffMs = (int)Math.Pow(2, attempt) * 250;
                    await Task.Delay(backoffMs, ct);
                }
            }
            return (result, stage.MaxRetries);
        }

        private async Task<int> RollbackAsync(Stack<StageNode> completedStages, PipelineContext context, CancellationToken ct)
        {
            var rollbackCount = 0;
            while (completedStages.Count > 0)
            {
                var stage = completedStages.Pop();
                if (stage.Rollback != null)
                {
                    await stage.Rollback(context, ct);
                    rollbackCount++;
                    await _audit.LogAsync(context.RunId, "StageRolledBack", new { stage = stage.Name }, ct);
                }
            }
            return rollbackCount;
        }

        private static async Task PersistManifestAsync(string runId, RunManifest manifest, CancellationToken ct)
        {
            var runDir = Path.Combine("agent_runs", runId);
            Directory.CreateDirectory(runDir);
            var manifestPath = Path.Combine(runDir, "manifest.json");
            await File.WriteAllTextAsync(manifestPath, System.Text.Json.JsonSerializer.Serialize(manifest, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), ct);
        }
    }
}
