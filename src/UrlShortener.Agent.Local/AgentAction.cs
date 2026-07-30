using System.Text.Json;
using System.Text.Json.Serialization;

namespace UrlShortener.Agent.Local;

/// <summary>
/// The kind of action the local model is requesting the runner to perform next,
/// as part of the ReAct-style tool-calling loop for the Agentic SDLC Orchestrator.
/// </summary>
public enum AgentActionType
{
    ReadFile,
    WriteFile,
    RunCommand,
    Finish,
    Unknown
}

/// <summary>
/// A single structured action requested by the local model in plain text (JSON),
/// since native tool-calling APIs cannot be assumed for arbitrary local models.
/// </summary>
public sealed class AgentAction
{
    /// <summary>The action to perform.</summary>
    public AgentActionType Type { get; set; } = AgentActionType.Unknown;

    /// <summary>File path (relative to the solution root) for read_file/write_file actions.</summary>
    public string? Path { get; set; }

    /// <summary>File content for write_file actions.</summary>
    public string? Content { get; set; }

    /// <summary>Shell command to execute for run_command actions.</summary>
    public string? Command { get; set; }

    /// <summary>Free-text rationale for the action, used for audit/console logging.</summary>
    public string? Reason { get; set; }

    /// <summary>Final summary text supplied with a finish action.</summary>
    public string? Summary { get; set; }

    private sealed class RawAgentAction
    {
        public string? Type { get; set; }
        public string? Path { get; set; }
        public string? Content { get; set; }
        public string? Command { get; set; }
        public string? Reason { get; set; }
        public string? Summary { get; set; }
    }

    /// <summary>
    /// Attempts to extract and parse the first well-formed JSON object found in raw model
    /// output. Local models frequently wrap JSON in markdown fences or add commentary, so
    /// this scans for balanced braces rather than requiring the whole response to be JSON.
    /// </summary>
    public static bool TryParse(string modelOutput, out AgentAction? action, out string? error)
    {
        action = null;
        error = null;

        string? candidate = ExtractFirstJsonObject(modelOutput);
        if (candidate is null)
        {
            error = "No JSON object found in model output.";
            return false;
        }

        try
        {
            var raw = JsonSerializer.Deserialize<RawAgentAction>(candidate, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (raw is null || string.IsNullOrWhiteSpace(raw.Type))
            {
                error = "JSON object missing required 'type' field.";
                return false;
            }

            action = new AgentAction
            {
                Type = ParseActionType(raw.Type),
                Path = raw.Path,
                Content = raw.Content,
                Command = raw.Command,
                Reason = raw.Reason,
                Summary = raw.Summary
            };

            if (action.Type == AgentActionType.Unknown)
            {
                error = $"Unrecognized action type '{raw.Type}'.";
                return false;
            }

            return true;
        }
        catch (JsonException ex)
        {
            error = $"Failed to parse JSON action: {ex.Message}";
            return false;
        }
    }

    private static AgentActionType ParseActionType(string type) => type.Trim().ToLowerInvariant() switch
    {
        "read_file" => AgentActionType.ReadFile,
        "write_file" => AgentActionType.WriteFile,
        "run_command" => AgentActionType.RunCommand,
        "finish" => AgentActionType.Finish,
        _ => AgentActionType.Unknown
    };

    private static string? ExtractFirstJsonObject(string text)
    {
        int start = text.IndexOf('{');
        if (start < 0)
        {
            return null;
        }

        int depth = 0;
        bool inString = false;
        bool escape = false;

        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];

            if (inString)
            {
                if (escape)
                {
                    escape = false;
                }
                else if (c == '\\')
                {
                    escape = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return text[start..(i + 1)];
                }
            }
        }

        return null;
    }
}
