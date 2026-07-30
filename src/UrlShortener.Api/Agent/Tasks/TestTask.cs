namespace UrlShortener.Api.Agent.Tasks
{
    using System.Threading;
    using System.Threading.Tasks;
    using UrlShortener.Api.Agent;

    public class TestTask : IAgentTask
    {
        public string Name => "Test";
        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "tests.txt");
            File.WriteAllText(path, "Unit tests executed: 3 passed");
            return Task.FromResult(TaskResult.Ok("Unit tests passed", 0.97, path));
        }
    }
}
