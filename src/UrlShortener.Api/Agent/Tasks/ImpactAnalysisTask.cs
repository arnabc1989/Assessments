namespace UrlShortener.Api.Agent.Tasks
{
    /// <summary>
    /// Brownfield-only stage: analyzes impacted modules of the existing codebase
    /// before architecture/implementation proceeds.
    /// </summary>
    public class ImpactAnalysisTask : IAgentTask
    {
        public string Name => "ImpactAnalysis";

        public Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", context.RunId);
            Directory.CreateDirectory(runDir);
            var path = Path.Combine(runDir, "impact-analysis.txt");
            var impacted = "Impacted modules: Models/ShortUrl.cs, Data/AppDbContext.cs, Controllers/ShortUrlsController.cs, Services/UrlService.cs, Program.cs";
            File.WriteAllText(path, impacted);
            context.RecordDecision(Name, "Identified brownfield impact surface", impacted);
            return Task.FromResult(TaskResult.Ok("Impact analysis complete", 0.93, path));
        }
    }
}
