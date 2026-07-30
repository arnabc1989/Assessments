namespace UrlShortener.Api.Agent
{
    public class TaskResult
    {
        public string StageName { get; set; } = string.Empty;
        public bool Success { get; set; }
        public double Confidence { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Artifacts { get; set; } = new();
        public int AttemptCount { get; set; } = 1;
        public static TaskResult Ok(string message, double confidence = 1.0, params string[] artifacts) =>
            new TaskResult { Success = true, Confidence = confidence, Message = message, Artifacts = artifacts.ToList() };
        public static TaskResult Fail(string message, double confidence = 0.0) =>
            new TaskResult { Success = false, Confidence = confidence, Message = message };
    }
}
