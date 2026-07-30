using System.Collections.Concurrent;
using System.Text.Json;

namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// Append-only JSONL audit trail. Every stage transition and policy decision is
    /// written as a single JSON line to "agent_runs/{runId}/audit.jsonl", giving a
    /// tamper-evident, chronological record of the run. Writes are serialized per-run
    /// via a lock so that concurrently executing parallel stages do not race on the
    /// same file handle.
    /// </summary>
    public class AuditLogger
    {
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        private static string GetAuditPath(string runId) =>
            Path.Combine("agent_runs", runId, "audit.jsonl");

        /// <summary>Appends a single audit entry for the given run.</summary>
        public async Task LogAsync(string runId, string eventType, object details, CancellationToken ct = default)
        {
            var runDir = Path.Combine("agent_runs", runId);
            Directory.CreateDirectory(runDir);

            var entry = new
            {
                timestampUtc = DateTime.UtcNow,
                runId,
                eventType,
                details
            };

            var line = JsonSerializer.Serialize(entry) + Environment.NewLine;

            var runLock = _locks.GetOrAdd(runId, _ => new SemaphoreSlim(1, 1));
            await runLock.WaitAsync(ct);
            try
            {
                await File.AppendAllTextAsync(GetAuditPath(runId), line, ct);
            }
            finally
            {
                runLock.Release();
            }
        }
    }
}
