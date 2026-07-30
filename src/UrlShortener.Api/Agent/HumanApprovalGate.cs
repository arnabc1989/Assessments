namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// File-based human approval checkpoint. A stage gated by approval will not proceed
    /// until an "approved.json" marker file exists under the run's artifact directory,
    /// which is written when a human calls the approval endpoint/CLI for the run.
    /// </summary>
    public class HumanApprovalGate
    {
        private const string ApprovalFileName = "approved.json";

        private static string GetApprovalPath(string runId) =>
            Path.Combine("agent_runs", runId, ApprovalFileName);

        /// <summary>Returns whether the given run has been approved by a human.</summary>
        public bool IsApproved(string runId) => File.Exists(GetApprovalPath(runId));

        /// <summary>Records human approval for the given run.</summary>
        public async Task ApproveAsync(string runId, string approvedBy, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", runId);
            Directory.CreateDirectory(runDir);
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                approvedBy,
                approvedAtUtc = DateTime.UtcNow
            }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(GetApprovalPath(runId), payload, ct);
        }
    }
}
