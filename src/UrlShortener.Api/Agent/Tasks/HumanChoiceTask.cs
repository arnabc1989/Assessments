namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Ambiguous-scenario-only stage: gates progression to Architecture on an explicit
    /// human choice among the candidate interpretations enumerated by AmbiguityResolution.
    /// </summary>
    public class HumanChoiceTask : IAgentTask
    {
        private readonly HumanApprovalGate _approvalGate;

        public string Name => "HumanChoice";

        public HumanChoiceTask(HumanApprovalGate approvalGate)
        {
            _approvalGate = approvalGate;
        }

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            if (!_approvalGate.IsApproved(context.RunId))
                return Task.FromResult(TaskResult.Fail("Awaiting human choice among candidate interpretations.", 0.0));

            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "human-choice.txt");
            File.WriteAllText(path, "Human selected an interpretation; proceeding to Architecture.");
            context.RecordDecision(Name, "Human selected interpretation", "Recorded via approval gate marker file.");
            return Task.FromResult(TaskResult.Ok("Human choice recorded", 1.0, path));
        }
    }
}
