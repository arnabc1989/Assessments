namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Architecture stage: records the high-level design decision for the run
    /// (DAG shape, module boundaries) as a DecisionEntry and artifact.
    /// </summary>
    public class ArchitectureTask : IAgentTask
    {
        public string Name => "Architecture";

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "architecture.txt");
            var decision = $"Scenario '{context.ScenarioType}' will follow the standard DAG: " +
                "Requirements -> [ImpactAnalysis if Brownfield] -> Architecture -> [Implement+Test+Document parallel] -> HumanApproval -> Release -> Validate.";
            File.WriteAllText(path, decision);
            context.RecordDecision(Name, decision, "Matches DAG summary defined in copilot-instructions.md for the classified scenario type.");
            return Task.FromResult(TaskResult.Ok("Architecture decided", 0.95, path));
        }
    }
}
