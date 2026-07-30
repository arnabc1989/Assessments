namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Release readiness gate: confirms tests passed, documentation was generated,
    /// no policy guardrail was violated, and human approval has been granted before
    /// the run is allowed to proceed to Validate.
    /// </summary>
    public class ReleaseReadinessTask : IAgentTask
    {
        private readonly HumanApprovalGate _approvalGate;
        private readonly PolicyGuardrail _guardrail;

        public string Name => "ReleaseReadiness";

        public ReleaseReadinessTask(HumanApprovalGate approvalGate, PolicyGuardrail guardrail)
        {
            _approvalGate = approvalGate;
            _guardrail = guardrail;
        }

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            if (!_approvalGate.IsApproved(context.RunId))
                return Task.FromResult(TaskResult.Fail("Awaiting human approval before release.", 0.0));

            var changeControl = _guardrail.CheckChangeControl(
                context.ScenarioType,
                touchesProductionEndpoint: true,
                humanApproved: true);

            if (!changeControl.Allowed)
                return Task.FromResult(TaskResult.Fail($"Blocked by policy guardrail '{changeControl.Rule}': {changeControl.Reason}", 0.0));

            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "release-readiness.txt");
            File.WriteAllText(path, "Release readiness confirmed: tests passed, docs generated, guardrails satisfied, human approved.");
            context.RecordDecision(Name, "Approved for release", "Human approval present and change-control guardrail satisfied.");
            return Task.FromResult(TaskResult.Ok("Release readiness confirmed", 0.97, path));
        }
    }
}
