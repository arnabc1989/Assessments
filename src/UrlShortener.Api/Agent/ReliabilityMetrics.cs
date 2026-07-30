using System.Collections.Concurrent;

namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// Tracks reliability metrics across orchestration runs: success rate, retry/rollback
    /// frequency, mean time to recovery (MTTR), and end-to-end run latency. Metrics are
    /// held in-memory for the lifetime of the process (registered as a singleton).
    /// </summary>
    public class ReliabilityMetrics
    {
        private readonly ConcurrentBag<RunOutcome> _outcomes = new();

        private record RunOutcome(bool Success, int RetryCount, int RollbackCount, TimeSpan Duration, TimeSpan? RecoveryTime);

        /// <summary>Records the outcome of a completed run.</summary>
        public void RecordRun(bool success, int retryCount, int rollbackCount, TimeSpan duration, TimeSpan? recoveryTime = null)
        {
            _outcomes.Add(new RunOutcome(success, retryCount, rollbackCount, duration, recoveryTime));
        }

        /// <summary>Fraction of recorded runs that completed successfully (0.0 - 1.0).</summary>
        public double SuccessRate => _outcomes.IsEmpty ? 1.0 : _outcomes.Count(o => o.Success) / (double)_outcomes.Count;

        /// <summary>Total number of retries observed across all runs.</summary>
        public int TotalRetries => _outcomes.Sum(o => o.RetryCount);

        /// <summary>Total number of rollbacks observed across all runs.</summary>
        public int TotalRollbacks => _outcomes.Sum(o => o.RollbackCount);

        /// <summary>Mean time to recovery across runs that recorded a recovery time.</summary>
        public TimeSpan MeanTimeToRecovery
        {
            get
            {
                var recoveries = _outcomes.Where(o => o.RecoveryTime.HasValue).Select(o => o.RecoveryTime!.Value).ToList();
                return recoveries.Count == 0 ? TimeSpan.Zero : TimeSpan.FromTicks((long)recoveries.Average(r => r.Ticks));
            }
        }

        /// <summary>Average end-to-end latency across all recorded runs.</summary>
        public TimeSpan AverageEndToEndLatency =>
            _outcomes.IsEmpty ? TimeSpan.Zero : TimeSpan.FromTicks((long)_outcomes.Average(o => o.Duration.Ticks));

        public int TotalRuns => _outcomes.Count;
    }
}
