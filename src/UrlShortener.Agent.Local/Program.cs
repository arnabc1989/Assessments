using System.Text;
using System.Text.Json;
using UrlShortener.Agent.Local;

// Standalone runner that replicates Copilot Chat custom agents for the URL Shortener project
// against a locally-hosted LLM instead of GitHub Copilot.
//
// Usage:
//   dotnet run --project UrlShortener.Agent.Local -- interpret <assignmentFile.md> [--backend Ollama|OpenAiCompatible] [--model <name>] [--base-url <url>]
//   dotnet run --project UrlShortener.Agent.Local -- implement <requirementFile.md> [--backend Ollama|OpenAiCompatible] [--model <name>] [--base-url <url>]
//
// Examples:
//   dotnet run --project UrlShortener.Agent.Local -- interpret agentic-ai-urlshortner.md --backend Ollama --model llama3
//   dotnet run --project UrlShortener.Agent.Local -- implement plan-agentic-url-shortener-revised-full-sdlc-plan.md --backend Ollama --model llama3.1

if (args.Length < 2)
{
    PrintUsage();
    return 1;
}

string subcommand = args[0];
string targetFile = args[1];
string[] remainingArgs = args[2..];

string? backendOverride = GetOption(remainingArgs, "--backend");
string? modelOverride = GetOption(remainingArgs, "--model");
string? baseUrlOverride = GetOption(remainingArgs, "--base-url");

string solutionRoot = FindSolutionRoot(AppContext.BaseDirectory);
LocalAgentSettings settings = await LoadSettingsAsync(backendOverride, modelOverride, baseUrlOverride);

Console.WriteLine($"Backend : {settings.Backend}");
Console.WriteLine($"Model   : {settings.Model}");
Console.WriteLine($"BaseUrl : {settings.BaseUrl}");

using var httpClient = new HttpClient
{
    BaseAddress = new Uri(settings.BaseUrl),
    Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds)
};

ILocalModelClient client = settings.Backend.Equals("OpenAiCompatible", StringComparison.OrdinalIgnoreCase)
    ? new OpenAiCompatibleModelClient(httpClient, settings)
    : new OllamaModelClient(httpClient, settings);

return subcommand.ToLowerInvariant() switch
{
    "interpret" => await RunInterpretAsync(targetFile, client, solutionRoot),
    "implement" => await RunImplementAsync(targetFile, client, solutionRoot),
    _ => Unrecognized(subcommand)
};

static int Unrecognized(string subcommand)
{
    Console.Error.WriteLine($"Unrecognized subcommand '{subcommand}'. Expected 'interpret' or 'implement'.");
    PrintUsage();
    return 1;
}

static void PrintUsage()
{
    Console.Error.WriteLine("Usage: dotnet run --project UrlShortener.Agent.Local -- <interpret|implement> <fileName.md> [--backend Ollama|OpenAiCompatible] [--model <name>] [--base-url <url>]");
}

static async Task<LocalAgentSettings> LoadSettingsAsync(string? backendOverride, string? modelOverride, string? baseUrlOverride)
{
    string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

    LocalAgentSettings settings = File.Exists(settingsPath)
        ? JsonSerializer.Deserialize<LocalAgentSettings>(await File.ReadAllTextAsync(settingsPath))
            ?? new LocalAgentSettings()
        : new LocalAgentSettings();

    if (!string.IsNullOrWhiteSpace(backendOverride)) settings.Backend = backendOverride!;
    if (!string.IsNullOrWhiteSpace(modelOverride)) settings.Model = modelOverride!;
    if (!string.IsNullOrWhiteSpace(baseUrlOverride)) settings.BaseUrl = baseUrlOverride!;

    return settings;
}

// Runs the Assignment Interpreter Agent workflow: a single prompt/response call that
// produces a normalized specification document (no file edits, no terminal commands).
static async Task<int> RunInterpretAsync(string assignmentFile, ILocalModelClient client, string solutionRoot)
{
    string instructionsPath = Path.Combine(solutionRoot, ".github", "instructions", "assignment-interpreter-agent.instructions.md");
    string workspaceInstructionsPath = Path.Combine(solutionRoot, ".github", "copilot-instructions.md");
    string promptTemplatePath = Path.Combine(solutionRoot, ".github", "prompts", "interpret-assignment.prompt.md");
    string assignmentPath = Path.Combine(solutionRoot, ".github", "instructions", assignmentFile);

    if (!File.Exists(assignmentPath))
    {
        Console.Error.WriteLine($"Assignment file not found: {assignmentPath}");
        return 1;
    }

    if (!File.Exists(instructionsPath) || !File.Exists(promptTemplatePath))
    {
        Console.Error.WriteLine("Could not locate the agent instructions or prompt template under .github/. Ensure this runner is executed from within the solution.");
        return 1;
    }

    string instructions = await File.ReadAllTextAsync(instructionsPath);
    string workspaceInstructions = File.Exists(workspaceInstructionsPath)
        ? await File.ReadAllTextAsync(workspaceInstructionsPath)
        : string.Empty;
    string promptTemplate = await File.ReadAllTextAsync(promptTemplatePath);
    string assignmentContent = await File.ReadAllTextAsync(assignmentPath);

    // Strip the YAML front matter and substitute the ${input:assignmentFile} placeholder,
    // mirroring what GitHub Copilot Chat does when it renders the prompt file.
    string workflow = StripFrontMatter(promptTemplate).Replace("${input:assignmentFile}", assignmentFile);

    var systemPrompt = new StringBuilder()
        .AppendLine("You are the Assignment Interpreter Agent for the URL Shortener project.")
        .AppendLine("Follow these governance and output rules exactly:")
        .AppendLine(instructions)
        .AppendLine()
        .AppendLine("Workspace context:")
        .AppendLine(workspaceInstructions)
        .ToString();

    var userPrompt = new StringBuilder()
        .AppendLine(workflow)
        .AppendLine()
        .AppendLine($"--- Content of {assignmentFile} ---")
        .AppendLine(assignmentContent)
        .ToString();

    Console.WriteLine($"Reading : {assignmentPath}");

    string specification;
    try
    {
        specification = await client.CompleteAsync(systemPrompt, userPrompt, CancellationToken.None);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to reach local model backend at {client.GetType().Name} ({ex.GetType().Name}): {ex.Message}");
        Console.Error.WriteLine("Make sure a local model server is running and reachable at the configured BaseUrl " +
                                 "(see appsettings.json or --base-url), e.g. start Ollama with 'ollama serve' and " +
                                 "'ollama pull <model>' for the model configured in appsettings.json.");
        return 1;
    }

    if (string.IsNullOrWhiteSpace(specification))
    {
        Console.Error.WriteLine("Local model returned an empty response.");
        return 1;
    }

    string outputBaseName = Path.GetFileNameWithoutExtension(assignmentFile);
    string outputPath = Path.Combine(solutionRoot, "UrlShortener.Api", "docs", $"SPEC-{outputBaseName}.md");
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    await File.WriteAllTextAsync(outputPath, specification);

    Console.WriteLine($"Specification written to {outputPath}");
    Console.WriteLine("Next step: review the specification, resolve any listed ambiguities, then feed it into the implement workflow.");
    return 0;
}

// Runs the Agentic SDLC Orchestrator workflow: a multi-turn ReAct tool-calling loop that
// reads/writes files and runs terminal commands to actually implement the requirement file.
static async Task<int> RunImplementAsync(string requirementFile, ILocalModelClient client, string solutionRoot)
{
    var toolExecutor = new ToolExecutor(solutionRoot, commandTimeout: TimeSpan.FromMinutes(5));
    var runner = new ImplementRunner(client, toolExecutor, solutionRoot);
    return await runner.RunAsync(requirementFile, CancellationToken.None);
}

static string? GetOption(string[] args, string name)
{
    for (int i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
        {
            return args[i + 1];
        }
    }
    return null;
}

static string StripFrontMatter(string content)
{
    if (!content.StartsWith("---", StringComparison.Ordinal))
    {
        return content;
    }

    int end = content.IndexOf("---", 3, StringComparison.Ordinal);
    return end < 0 ? content : content[(end + 3)..].TrimStart();
}

static string FindSolutionRoot(string startDirectory)
{
    var directory = new DirectoryInfo(startDirectory);
    while (directory is not null)
    {
        if (directory.GetFiles("*.slnx").Length > 0 || directory.GetFiles("*.sln").Length > 0)
        {
            return directory.FullName;
        }
        directory = directory.Parent;
    }

    throw new InvalidOperationException($"Could not locate solution root above {startDirectory}");
}
