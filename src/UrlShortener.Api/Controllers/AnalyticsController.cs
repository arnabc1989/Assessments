using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Controllers
{
    /// <summary>
    /// API controller exposing aggregated click analytics for short URLs
    /// (per SPEC Ambiguity A2 decision: clicks by day, top referrers, peak hour).
    /// </summary>
    [ApiController]
    [Route("api/analytics")]
    [EnableCors("AllowAll")]
    public class AnalyticsController : ControllerBase
    {
        private readonly IUrlService _svc;

        public AnalyticsController(IUrlService svc)
        {
            _svc = svc;
        }

        /// <summary>
        /// Retrieves aggregated analytics for a short URL alias: total clicks, clicks per day,
        /// top referrers, and the peak click hour (UTC).
        /// </summary>
        /// <param name="alias">The short URL alias to retrieve analytics for.</param>
        /// <returns>Aggregated analytics for the alias.</returns>
        /// <response code="200">Analytics successfully retrieved.</response>
        /// <response code="404">The alias does not exist.</response>
        [HttpGet("{alias}")]
        [Produces("application/json")]
        public async Task<IActionResult> GetAnalytics(string alias)
        {
            var result = await _svc.GetAnalyticsAsync(alias);
            if (result == null) return NotFound(new { error = "alias not found" });
            return Ok(result);
        }
    }
}
