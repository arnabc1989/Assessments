namespace UrlShortener.Api.Agent
{
    public class RunManifest
    {
        public string RunId { get; set; } = null!;
        public string Requirement { get; set; } = null!;
        public string ScenarioType { get; set; } = "Greenfield";
        public DateTime StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool AwaitingHumanApproval { get; set; }
        public bool Failed { get; set; }
        public int RePlanCount { get; set; }
        public List<TaskResult> TaskResults { get; set; } = new();
        public List<DecisionEntry> Decisions { get; set; } = new();
        public double OverallConfidence => TaskResults.Any() ? TaskResults.Average(t => t.Confidence) : 0.0;
    }
}
