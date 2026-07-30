namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// A single unit of work executed as part of an orchestration stage. Receives the
    /// shared <see cref="PipelineContext"/> so it can read prior stage outputs/decisions
    /// and record its own.
    /// </summary>
    public interface IAgentTask
    {
        string Name { get; }
        Task<TaskResult> ExecuteAsync(PipelineContext context, CancellationToken ct = default);
    }
}
