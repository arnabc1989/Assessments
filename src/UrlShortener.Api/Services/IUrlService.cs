using UrlShortener.Api.Models;

namespace UrlShortener.Api.Services
{
    /// <summary>Aggregated analytics for a short URL alias.</summary>
    public record AnalyticsResult(
        string Alias,
        int TotalClicks,
        IReadOnlyDictionary<string, int> ClicksByDay,
        IReadOnlyDictionary<string, int> TopReferrers,
        int? PeakHourUtc);

    public interface IUrlService
    {
        Task<ShortUrl> CreateAsync(string originalUrl, string? alias = null, TimeSpan? ttl = null, string? agentRunId = null);
        Task<ShortUrl?> ResolveAsync(string alias, string? referrer = null);
        Task<ShortUrl?> GetStatsAsync(string alias);
        Task<AnalyticsResult?> GetAnalyticsAsync(string alias);
    }
}
