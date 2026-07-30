namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// Represents a single stage in the agentic SDLC orchestration DAG.
    /// A stage wraps an <see cref="IAgentTask"/> together with its dependencies,
    /// retry policy, rollback delegate, and whether it may run in parallel with
    /// other stages that share the same dependency depth.
    /// </summary>
    public class StageNode
    {
        /// <summary>The unique name of the stage (e.g. "Implement", "Test").</summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>The task executed when this stage runs.</summary>
        public IAgentTask Task { get; init; } = null!;

        /// <summary>Names of stages that must complete successfully before this stage runs.</summary>
        public List<string> DependsOn { get; init; } = new();

        /// <summary>Whether this stage is allowed to execute concurrently with sibling stages at the same depth.</summary>
        public bool IsParallel { get; init; }

        /// <summary>Maximum number of attempts for this stage before it is considered failed. Default 3 per governance rules.</summary>
        public int MaxRetries { get; init; } = 3;

        /// <summary>Optional rollback delegate invoked (LIFO) if a later stage fails and this stage must be undone.</summary>
        public Func<PipelineContext, CancellationToken, Task>? Rollback { get; init; }

        /// <summary>Whether this stage requires an explicit human approval gate before it may execute.</summary>
        public bool RequiresHumanApproval { get; init; }
    }
}
