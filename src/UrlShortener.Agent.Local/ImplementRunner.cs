using System.Text;

namespace UrlShortener.Agent.Local;

/// <summary>
/// Runs the Agentic SDLC Orchestrator workflow (normally invoked via GitHub Copilot Chat's
/// /implement-requirements prompt) against a locally-hosted LLM using a ReAct-style tool-calling
/// loop: the model emits one JSON action per turn (read_file, write_file, run_command, finish),
/// the runner executes it via <see cref="ToolExecutor"/> and feeds the observation back, repeating
/// until the model signals finish or a safety cap is reached.
/// </summary>
public sealed class ImplementRunner
{
    private const int MaxIterations = 40;
    private const string ReleaseReadinessMarker = "release readiness";

    private readonly ILocalModelClient _client;
    private readonly ToolExecutor _toolExecutor;
    private readonly string _solutionRoot;

    public ImplementRunner(ILocalModelClient client, ToolExecutor toolExecutor, string solutionRoot)
    {
        _client = client;
        _toolExecutor = toolExecutor;
        _solutionRoot = solutionRoot;
    }

    /// <summary>
    /// Executes the full implement-requirements workflow for the given requirement file.
    /// Returns the process exit code (0 on success).
    /// </summary>
    public async Task<int> RunAsync(string requirementFile, CancellationToken cancellationToken)
    {
        string instructionsPath = Path.Combine(_solutionRoot, ".github", "instructions", "agentic-sdlc-agent.instructions.md");
        string workspaceInstructionsPath = Path.Combine(_solutionRoot, ".github", "copilot-instructions.md");
        string promptTemplatePath = Path.Combine(_solutionRoot, ".github", "prompts", "implement-requirements.prompt.md");
        string requirementPath = Path.Combine(_solutionRoot, ".github", "instructions", requirementFile);

        if (!File.Exists(requirementPath))
        {
            Console.Error.WriteLine($"Requirement file not found: {requirementPath}");
            return 1;
        }

        if (!File.Exists(instructionsPath) || !File.Exists(promptTemplatePath))
        {
            Console.Error.WriteLine("Could not locate the agent instructions or prompt template under .github/. Ensure this runner is executed from within the solution.");
            return 1;
        }

        string instructions = await File.ReadAllTextAsync(instructionsPath, cancellationToken);
        string workspaceInstructions = File.Exists(workspaceInstructionsPath)
            ? await File.ReadAllTextAsync(workspaceInstructionsPath, cancellationToken)
            : string.Empty;
        string promptTemplate = await File.ReadAllTextAsync(promptTemplatePath, cancellationToken);
        string workflow = StripFrontMatter(promptTemplate).Replace("${input:requirementFile}", requirementFile);

        string systemPrompt = BuildSystemPrompt(instructions, workspaceInstructions, workflow);
        var history = new List<ChatMessage>
        {
            new("user", BuildInitialUserMessage(requirementFile))
        };

        bool releaseReadinessGateAnnounced = false;

        for (int iteration = 1; iteration <= MaxIterations; iteration++)
        {
            Console.WriteLine($"\n=== Iteration {iteration}/{MaxIterations} ===");

            string modelOutput;
            try
            {
                modelOutput = await _client.ChatAsync(systemPrompt, history, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Failed to reach local model backend ({ex.GetType().Name}): {ex.Message}");
                Console.Error.WriteLine("Make sure a local model server is running and reachable at the configured BaseUrl " +
                                         "(see appsettings.json or --base-url), e.g. start Ollama with 'ollama serve' and " +
                                         "'ollama pull <model>' for the model configured in appsettings.json.");
                return 1;
            }

            history.Add(new ChatMessage("assistant", modelOutput));

            if (!AgentAction.TryParse(modelOutput, out AgentAction? action, out string? parseError) || action is null)
            {
                Console.WriteLine($"[warn] Could not parse an action from model output: {parseError}");
                history.Add(new ChatMessage("user",
                    $"ERROR: {parseError} Respond with exactly one JSON object: " +
                    "{\"type\":\"read_file|write_file|run_command|finish\",\"path\":\"...\",\"content\":\"...\",\"command\":\"...\",\"reason\":\"...\",\"summary\":\"...\"}"));
                continue;
            }

            if (!releaseReadinessGateAnnounced && ContainsReleaseReadinessSignal(action))
            {
                releaseReadinessGateAnnounced = true;
                Console.WriteLine("[approval] Release readiness gate reached: AUTO-APPROVED (local dev mode). " +
                                   "The real Copilot-driven pipeline requires explicit human approval here.");
            }

            if (action.Type == AgentActionType.Finish)
            {
                Console.WriteLine("\n=== Finished ===");
                Console.WriteLine(action.Summary ?? "(no summary provided)");
                return 0;
            }

            string observation = await _toolExecutor.ExecuteAsync(action, cancellationToken).ConfigureAwait(false);
            history.Add(new ChatMessage("user", $"Observation for {action.Type}: {observation}"));
        }

        Console.Error.WriteLine($"Reached the maximum of {MaxIterations} iterations without the model signaling finish. Stopping.");
        return 1;
    }

    private static bool ContainsReleaseReadinessSignal(AgentAction action)
    {
        string haystack = $"{action.Reason} {action.Path} {action.Command} {action.Summary}".ToLowerInvariant();
        return haystack.Contains(ReleaseReadinessMarker);
    }

    private static string BuildSystemPrompt(string instructions, string workspaceInstructions, string workflow)
    {
        return new StringBuilder()
            .AppendLine("You are the Agentic SDLC Orchestrator for the URL Shortener project, running against a locally-hosted model.")
            .AppendLine("You do NOT have native tool-calling. Instead, for every turn you must respond with EXACTLY ONE JSON object")
            .AppendLine("(no surrounding prose, no markdown fences) describing the next action to take, using this schema:")
            .AppendLine("{\"type\":\"read_file\",\"path\":\"relative/path\",\"reason\":\"why\"}")
            .AppendLine("{\"type\":\"write_file\",\"path\":\"relative/path\",\"content\":\"full file content\",\"reason\":\"why\"}")
            .AppendLine("{\"type\":\"run_command\",\"command\":\"dotnet build\",\"reason\":\"why\"}")
            .AppendLine("{\"type\":\"finish\",\"summary\":\"final engineering summary\"}")
            .AppendLine("All file paths are relative to the solution root. Do not attempt to escape the solution root.")
            .AppendLine("Before proceeding to Release Readiness, include the words 'release readiness' in your reason/summary")
            .AppendLine("so the runner can flag the approval gate; in this local runner it is auto-approved for dev experimentation.")
            .AppendLine()
            .AppendLine("Governance and workflow rules to follow:")
            .AppendLine(instructions)
            .AppendLine()
            .AppendLine("Workspace context:")
            .AppendLine(workspaceInstructions)
            .AppendLine()
            .AppendLine("Workflow to execute:")
            .AppendLine(workflow)
            .ToString();
    }

    private static string BuildInitialUserMessage(string requirementFile)
    {
        return new StringBuilder()
            .AppendLine($"Begin executing the SDLC pipeline for requirement file: {requirementFile}")
            .AppendLine("Start by reading it with a read_file action.")
            .ToString();
    }

    private static string StripFrontMatter(string content)
    {
        if (!content.StartsWith("---", StringComparison.Ordinal))
        {
            return content;
        }

        int end = content.IndexOf("---", 3, StringComparison.Ordinal);
        return end < 0 ? content : content[(end + 3)..].TrimStart();
    }
}
