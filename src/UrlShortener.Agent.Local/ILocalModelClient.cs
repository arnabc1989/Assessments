using System.Net.Http.Json;
using System.Text.Json;

namespace UrlShortener.Agent.Local;

/// <summary>A single turn in a multi-turn conversation with the local model.</summary>
public sealed record ChatMessage(string Role, string Content);

/// <summary>
/// Minimal client abstraction for a locally-hosted LLM completion call.
/// Implementations post a single prompt and return the full text response.
/// </summary>
public interface ILocalModelClient
{
    /// <summary>Sends a prompt to the local model and returns the completed text.</summary>
    Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a full conversation (system prompt + prior turns) to the local model and returns
    /// the next assistant response. Used by the ReAct-style tool-calling loop to maintain
    /// context across multiple iterations.
    /// </summary>
    Task<string> ChatAsync(string systemPrompt, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken);
}

/// <summary>
/// Client for a locally-hosted Ollama server (default http://localhost:11434).
/// </summary>
public sealed class OllamaModelClient : ILocalModelClient
{
    private readonly HttpClient _httpClient;
    private readonly LocalAgentSettings _settings;

    public OllamaModelClient(HttpClient httpClient, LocalAgentSettings settings)
    {
        _httpClient = httpClient;
        _settings = settings;
    }

    public Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken) =>
        ChatAsync(systemPrompt, new[] { new ChatMessage("user", userPrompt) }, cancellationToken);

    public async Task<string> ChatAsync(string systemPrompt, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken)
    {
        // Ollama's /api/chat endpoint natively supports multi-turn message history.
        var messages = new List<object> { new { role = "system", content = systemPrompt } };
        messages.AddRange(history.Select(m => (object)new { role = m.Role, content = m.Content }));

        var requestBody = new
        {
            model = _settings.Model,
            messages,
            stream = false
        };

        using var response = await _httpClient.PostAsJsonAsync("/api/chat", requestBody, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        if (document.RootElement.TryGetProperty("message", out var messageElement) &&
            messageElement.TryGetProperty("content", out var contentElement))
        {
            return contentElement.GetString() ?? string.Empty;
        }

        return string.Empty;
    }
}

/// <summary>
/// Client for any local OpenAI-compatible chat completions server
/// (LM Studio, vLLM, llama.cpp server, etc.).
/// </summary>
public sealed class OpenAiCompatibleModelClient : ILocalModelClient
{
    private readonly HttpClient _httpClient;
    private readonly LocalAgentSettings _settings;

    public OpenAiCompatibleModelClient(HttpClient httpClient, LocalAgentSettings settings)
    {
        _httpClient = httpClient;
        _settings = settings;
    }

    public Task<string> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken) =>
        ChatAsync(systemPrompt, new[] { new ChatMessage("user", userPrompt) }, cancellationToken);

    public async Task<string> ChatAsync(string systemPrompt, IReadOnlyList<ChatMessage> history, CancellationToken cancellationToken)
    {
        var messages = new List<object> { new { role = "system", content = systemPrompt } };
        messages.AddRange(history.Select(m => (object)new { role = m.Role, content = m.Content }));

        var requestBody = new
        {
            model = _settings.Model,
            messages,
            stream = false
        };

        using var response = await _httpClient.PostAsJsonAsync("/v1/chat/completions", requestBody, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var choices = document.RootElement.GetProperty("choices");
        if (choices.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        var message = choices[0].GetProperty("message");
        return message.TryGetProperty("content", out var contentElement)
            ? contentElement.GetString() ?? string.Empty
            : string.Empty;
    }
}
