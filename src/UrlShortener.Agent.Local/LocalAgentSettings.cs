namespace UrlShortener.Agent.Local;

/// <summary>
/// Configuration for the locally-hosted model backend used to run the
/// Assignment Interpreter Agent workflow outside of GitHub Copilot Chat.
/// </summary>
public sealed class LocalAgentSettings
{
    /// <summary>The local backend to talk to: "Ollama" or "OpenAiCompatible" (LM Studio, vLLM, etc.).</summary>
    public string Backend { get; set; } = "Ollama";

    /// <summary>Base URL of the local model server.</summary>
    public string BaseUrl { get; set; } = "http://localhost:11434";

    /// <summary>Model name/tag to request from the local server.</summary>
    public string Model { get; set; } = "llama3";

    /// <summary>Request timeout in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 120;
}
