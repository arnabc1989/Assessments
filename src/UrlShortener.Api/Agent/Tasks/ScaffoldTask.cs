namespace UrlShortener.Api.Agent.Tasks
{
    using System.Threading;
    using System.Threading.Tasks;
    using UrlShortener.Api.Agent;

    public class ScaffoldTask : IAgentTask
    {
        public string Name => "Requirements";
        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "requirements.txt");
            File.WriteAllText(path, $"Requirement captured: {context.Requirement}");
            return Task.FromResult(TaskResult.Ok("Requirements captured", 0.98, path));
        }
    }
}
