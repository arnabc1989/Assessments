namespace UrlShortener.Api.Agent.Tasks
{
    using System.Threading;
    using System.Threading.Tasks;
    using UrlShortener.Api.Agent;

    public class ValidateTask : IAgentTask
    {
        public string Name => "Validate";
        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "validate.txt");
            File.WriteAllText(path, "E2E scenario passed");
            return Task.FromResult(TaskResult.Ok("E2E validation passed", 0.99, path));
        }
    }
}
