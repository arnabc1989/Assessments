using System.Diagnostics;
using System.Text;

namespace UrlShortener.Agent.Local;

/// <summary>
/// Executes <see cref="AgentAction"/> instances requested by the local model, scoped strictly
/// to the solution root directory, logging every action to the console for auditability
/// (mirroring the append-only audit-trail behavior of the real AgentOrchestrator).
/// </summary>
public sealed class ToolExecutor
{
    private readonly string _solutionRoot;
    private readonly TimeSpan _commandTimeout;

    public ToolExecutor(string solutionRoot, TimeSpan commandTimeout)
    {
        _solutionRoot = solutionRoot;
        _commandTimeout = commandTimeout;
    }

    /// <summary>
    /// Executes the given action and returns an observation string to feed back to the model
    /// as the result of the tool call.
    /// </summary>
    public async Task<string> ExecuteAsync(AgentAction action, CancellationToken cancellationToken)
    {
        switch (action.Type)
        {
            case AgentActionType.ReadFile:
                return await ReadFileAsync(action, cancellationToken).ConfigureAwait(false);

            case AgentActionType.WriteFile:
                return await WriteFileAsync(action, cancellationToken).ConfigureAwait(false);

            case AgentActionType.RunCommand:
                return await RunCommandAsync(action, cancellationToken).ConfigureAwait(false);

            case AgentActionType.Finish:
                return "finish acknowledged";

            default:
                return "ERROR: unsupported action type.";
        }
    }

    private async Task<string> ReadFileAsync(AgentAction action, CancellationToken cancellationToken)
    {
        if (!TryResolvePath(action.Path, out string? fullPath, out string? error))
        {
            LogAction("read_file", action, error!);
            return $"ERROR: {error}";
        }

        if (!File.Exists(fullPath))
        {
            LogAction("read_file", action, "file not found");
            return $"ERROR: file not found: {action.Path}";
        }

        string content = await File.ReadAllTextAsync(fullPath!, cancellationToken).ConfigureAwait(false);
        LogAction("read_file", action, $"{content.Length} chars read");
        return content;
    }

    private async Task<string> WriteFileAsync(AgentAction action, CancellationToken cancellationToken)
    {
        if (!TryResolvePath(action.Path, out string? fullPath, out string? error))
        {
            LogAction("write_file", action, error!);
            return $"ERROR: {error}";
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath!)!);
        await File.WriteAllTextAsync(fullPath!, action.Content ?? string.Empty, cancellationToken).ConfigureAwait(false);
        LogAction("write_file", action, $"{(action.Content ?? string.Empty).Length} chars written");
        return $"OK: wrote {action.Path}";
    }

    private async Task<string> RunCommandAsync(AgentAction action, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(action.Command))
        {
            LogAction("run_command", action, "missing command");
            return "ERROR: run_command action missing 'command'.";
        }

        LogAction("run_command", action, "executing");

        var startInfo = new ProcessStartInfo
        {
            FileName = "pwsh",
            Arguments = $"-NoProfile -NonInteractive -Command \"{action.Command.Replace("\"", "`\"")}\"",
            WorkingDirectory = _solutionRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = startInfo };
        var stdOut = new StringBuilder();
        var stdErr = new StringBuilder();

        process.OutputDataReceived += (_, e) => { if (e.Data is not null) stdOut.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stdErr.AppendLine(e.Data); };

        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_commandTimeout);

            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            return $"ERROR: command timed out after {_commandTimeout.TotalSeconds}s: {action.Command}";
        }

        string result = $"exit_code={process.ExitCode}\nstdout:\n{stdOut}\nstderr:\n{stdErr}";
        return result.Length > 8000 ? result[..8000] + "\n...[truncated]" : result;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // best effort
        }
    }

    private bool TryResolvePath(string? relativePath, out string? fullPath, out string? error)
    {
        fullPath = null;
        error = null;

        if (string.IsNullOrWhiteSpace(relativePath))
        {
            error = "action missing 'path'.";
            return false;
        }

        string combined = Path.GetFullPath(Path.Combine(_solutionRoot, relativePath));
        string rootWithSeparator = _solutionRoot.EndsWith(Path.DirectorySeparatorChar)
            ? _solutionRoot
            : _solutionRoot + Path.DirectorySeparatorChar;

        if (!combined.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(combined, _solutionRoot, StringComparison.OrdinalIgnoreCase))
        {
            error = $"path '{relativePath}' resolves outside the solution root and was blocked.";
            return false;
        }

        fullPath = combined;
        return true;
    }

    private static void LogAction(string actionName, AgentAction action, string outcome)
    {
        string reason = string.IsNullOrWhiteSpace(action.Reason) ? "(no reason given)" : action.Reason;
        string target = actionName switch
        {
            "run_command" => action.Command ?? "(none)",
            _ => action.Path ?? "(none)"
        };
        Console.WriteLine($"[tool] {actionName} target='{target}' reason='{reason}' -> {outcome}");
    }
}
