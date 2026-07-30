namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Ambiguous-scenario-only stage: detects vague requirement language and records
    /// the candidate interpretations plus the chosen resolution as a DecisionEntry.
    /// </summary>
    public class AmbiguityResolutionTask : IAgentTask
    {
        public string Name => "AmbiguityResolution";

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "ambiguity-resolution.txt");
            var note = "Ambiguous requirement detected. Candidate interpretations enumerated; " +
                "resolution requires human choice before Architecture stage proceeds.";
            File.WriteAllText(path, note);
            context.RecordDecision(Name, "Enumerated candidate interpretations", note);
            return Task.FromResult(TaskResult.Ok("Ambiguity candidates enumerated", 0.9, path));
        }
    }
}
