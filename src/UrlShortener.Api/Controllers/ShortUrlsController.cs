using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using UrlShortener.Api.DTOs;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Controllers
{
    /// <summary>
    /// API controller for managing short URLs.
    /// Provides endpoints for creating, redirecting, and retrieving statistics for shortened URLs.
    /// </summary>
    [ApiController]
    [Route("")]
    [EnableCors("AllowAll")]
    public class ShortUrlsController : ControllerBase
    {
        private readonly IUrlService _svc;
        public ShortUrlsController(IUrlService svc) { _svc = svc; }

        /// <summary>
        /// Gets the API root information and available endpoints.
        /// </summary>
        /// <returns>API information and endpoint documentation</returns>
        /// <response code="200">Returns API information with available endpoints</response>
        [HttpGet("")]
        public IActionResult Index()
        {
            return Ok(new 
            { 
                message = "URL Shortener API", 
                version = "1.0",
                endpoints = new
                {
                    shorten = new { method = "POST", path = "/api/shorten", description = "Create a short URL" },
                    redirect = new { method = "GET", path = "/{alias}", description = "Redirect to original URL" },
                    stats = new { method = "GET", path = "/api/stats/{alias}", description = "Get URL statistics" }
                },
                example = new { url = "https://api.example.com/api/shorten", body = "{ \"url\": \"https://example.com/long-page\", \"ttlMinutes\": 1440 }" }
            });
        }

        /// <summary>
        /// Creates a new short URL for the provided original URL.
        /// </summary>
        /// <param name="req">The request containing the original URL and optional alias and TTL</param>
        /// <returns>The created short URL details including alias and full short URL</returns>
        /// <response code="200">Short URL successfully created</response>
        /// <response code="400">Bad request - invalid URL or other validation error</response>
        /// <response code="409">Conflict - the requested alias is already taken</response>
        [HttpPost("api/shorten")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public async Task<IActionResult> Shorten([FromBody] ShortenRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Url))
                return BadRequest(new { error = "url is required" });

            var runId = HttpContext.TraceIdentifier;
            try
            {
                var ttl = req.TtlMinutes.HasValue ? (TimeSpan?)TimeSpan.FromMinutes(req.TtlMinutes.Value) : null;
                var entity = await _svc.CreateAsync(req.Url, req.Alias, ttl, runId);
                var host = $"{Request.Scheme}://{Request.Host}";
                return Ok(new { alias = entity.Alias, shortUrl = $"{host}/{entity.Alias}", expiresAt = entity.ExpiresAt });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Redirects to the original URL associated with the provided short URL alias.
        /// Increments the click counter for the short URL.
        /// </summary>
        /// <remarks>
        /// By default this issues a real HTTP 302 redirect to the original URL, which is the
        /// correct behavior for end-user navigation but cannot be followed cross-origin by
        /// browser-based tools (Swagger UI "Try it out", fetch/XHR, etc.) since the redirect
        /// target's server does not return CORS headers for this API's origin. Pass
        /// <c>redirect=false</c> to instead receive the resolved URL as a JSON payload without
        /// triggering the redirect, which is safe to call from such clients.
        /// </remarks>
        /// <param name="alias">The short URL alias (e.g., "abc123")</param>
        /// <param name="redirect">
        /// When <c>false</c>, returns the resolved URL as JSON instead of issuing a 302 redirect.
        /// Defaults to <c>true</c>.
        /// </param>
        /// <returns>A redirect to the original URL, or its JSON representation when <paramref name="redirect"/> is <c>false</c>.</returns>
        /// <response code="200">Resolved URL returned as JSON (only when redirect=false).</response>
        /// <response code="302">Redirect to original URL successful.</response>
        /// <response code="404">Short URL not found or expired.</response>
        [HttpGet("{alias}")]
        [Produces("application/json")]
        public async Task<IActionResult> RedirectTo(string alias, [FromQuery] bool redirect = true)
        {
            var referrer = Request.Headers.Referer.ToString();
            var s = await _svc.ResolveAsync(alias, string.IsNullOrWhiteSpace(referrer) ? null : referrer);
            if (s == null) return NotFound();

            if (!redirect)
                return Ok(new { alias = s.Alias, originalUrl = s.OriginalUrl });

            return Redirect(s.OriginalUrl);
        }

        /// <summary>
        /// Retrieves statistics for a short URL, including click count and expiration details.
        /// </summary>
        /// <param name="alias">The short URL alias to get statistics for</param>
        /// <returns>Statistics including click count, creation date, expiration date, and original URL</returns>
        /// <response code="200">Statistics successfully retrieved</response>
        /// <response code="404">Short URL not found</response>
        [HttpGet("api/stats/{alias}")]
        [Produces("application/json")]
        public async Task<IActionResult> Stats(string alias)
        {
            var s = await _svc.GetStatsAsync(alias);
            if (s == null) return NotFound();
            return Ok(new { s.Clicks, s.CreatedAt, s.ExpiresAt, s.OriginalUrl });
        }
    }
}
