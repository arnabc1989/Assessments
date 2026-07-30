namespace UrlShortener.Api.Agent.Tasks
{
    using System.Threading;
    using System.Threading.Tasks;
    using UrlShortener.Api.Agent;

    public class ImplementTask : IAgentTask
    {
        public string Name => "Implement";
        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "implementation.txt");
            File.WriteAllText(path, "Core implementation scaffolded");
            return Task.FromResult(TaskResult.Ok("Implementation scaffolded", 0.92, path));
        }
    }
}
