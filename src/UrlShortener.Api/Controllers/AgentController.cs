using Microsoft.AspNetCore.Mvc;
using UrlShortener.Api.Agent;

namespace UrlShortener.Api.Controllers
{
    /// <summary>
    /// Request body for triggering an agentic SDLC orchestration run.
    /// </summary>
    public class AgentRunRequest
    {
        /// <summary>The raw requirement text to interpret and execute.</summary>
        public string Requirement { get; set; } = string.Empty;
    }

    /// <summary>
    /// Request body for approving a pending orchestration run.
    /// </summary>
    public class AgentApproveRequest
    {
        /// <summary>Identifier of the human approving the run (e.g. name or email).</summary>
        public string ApprovedBy { get; set; } = "unknown";
    }

    /// <summary>
    /// API controller exposing the agentic SDLC orchestration engine as a live,
    /// runnable end-to-end prototype (per SPEC Ambiguity A3 decision): triggering a run,
    /// polling its manifest/status, and granting human approval before release.
    /// </summary>
    [ApiController]
    [Route("api/agent")]
    public class AgentController : ControllerBase
    {
        private readonly AgentOrchestrator _orchestrator;
        private readonly HumanApprovalGate _approvalGate;

        public AgentController(AgentOrchestrator orchestrator, HumanApprovalGate approvalGate)
        {
            _orchestrator = orchestrator;
            _approvalGate = approvalGate;
        }

        /// <summary>
        /// Triggers a new agentic SDLC orchestration run for the given requirement text.
        /// </summary>
        /// <param name="request">The requirement to interpret and execute.</param>
        /// <returns>The run manifest describing scenario classification and stage results.</returns>
        /// <response code="200">Run completed, failed, or is awaiting human approval; manifest returned.</response>
        /// <response code="400">The requirement text was empty.</response>
        [HttpPost("run")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<IActionResult> RunAsync([FromBody] AgentRunRequest request, CancellationToken ct)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Requirement))
                return BadRequest(new { error = "requirement is required" });

            var manifest = await _orchestrator.RunAsync(request.Requirement, ct);
            return Ok(manifest);
        }

        /// <summary>
        /// Retrieves the manifest/status for a previously triggered orchestration run.
        /// </summary>
        /// <param name="runId">The run identifier returned by <see cref="RunAsync"/>.</param>
        /// <returns>The persisted run manifest.</returns>
        /// <response code="200">Manifest found and returned.</response>
        /// <response code="404">No manifest exists for the given run id.</response>
        [HttpGet("run/{runId}")]
        [Produces("application/json")]
        public async Task<IActionResult> GetRunAsync(string runId, CancellationToken ct)
        {
            var manifestPath = Path.Combine("agent_runs", runId, "manifest.json");
            if (!System.IO.File.Exists(manifestPath))
                return NotFound(new { error = "run not found" });

            var json = await System.IO.File.ReadAllTextAsync(manifestPath, ct);
            return Content(json, "application/json");
        }

        /// <summary>
        /// Grants human approval for a run that is paused awaiting the release-readiness gate.
        /// </summary>
        /// <param name="runId">The run identifier to approve.</param>
        /// <param name="request">Approval metadata (who is approving).</param>
        /// <response code="200">Approval recorded.</response>
        [HttpPost("run/{runId}/approve")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<IActionResult> ApproveAsync(string runId, [FromBody] AgentApproveRequest request, CancellationToken ct)
        {
            await _approvalGate.ApproveAsync(runId, request.ApprovedBy, ct);
            return Ok(new { runId, approvedBy = request.ApprovedBy, approvedAtUtc = DateTime.UtcNow });
        }
    }
}
