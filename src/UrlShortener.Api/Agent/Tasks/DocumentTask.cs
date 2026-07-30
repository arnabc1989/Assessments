namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Documentation stage: generates artifact documentation for the run (runs in
    /// parallel with Implement and Test).
    /// </summary>
    public class DocumentTask : IAgentTask
    {
        public string Name => "Document";

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "documentation.txt");
            File.WriteAllText(path, $"Documentation generated for scenario '{context.ScenarioType}'.");
            return Task.FromResult(TaskResult.Ok("Documentation generated", 0.9, path));
        }
    }
}
