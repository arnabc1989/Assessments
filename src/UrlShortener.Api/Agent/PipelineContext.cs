namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// A single recorded decision made during an orchestration run (architecture choice,
    /// ambiguity resolution, retry, rollback, re-plan, etc.), captured for the audit trail.
    /// </summary>
    public class DecisionEntry
    {
        public string Stage { get; init; } = string.Empty;
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public string Decision { get; init; } = string.Empty;
        public string Rationale { get; init; } = string.Empty;
    }

    /// <summary>
    /// Shared, mutable state passed through every stage of an orchestration run.
    /// Tracks the scenario type, decision lineage, re-plan count, and arbitrary
    /// stage outputs that downstream stages may depend on.
    /// </summary>
    public class PipelineContext
    {
        public string RunId { get; init; } = string.Empty;
        public string Requirement { get; init; } = string.Empty;
        public string ScenarioType { get; set; } = "Greenfield";
        public int RePlanCount { get; set; }
        public List<DecisionEntry> Decisions { get; } = new();
        public Dictionary<string, TaskResult> StageResults { get; } = new();

        /// <summary>Records a decision made during the run for audit/lineage purposes.</summary>
        public void RecordDecision(string stage, string decision, string rationale)
        {
            Decisions.Add(new DecisionEntry { Stage = stage, Decision = decision, Rationale = rationale });
        }
    }
}
