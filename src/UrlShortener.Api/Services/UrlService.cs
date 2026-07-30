using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Data.Sqlite;
using UrlShortener.Api.Data;
using UrlShortener.Api.Models;

namespace UrlShortener.Api.Services
{
    public class UrlService : IUrlService
    {
        private readonly AppDbContext _db;
        private readonly ILogger<UrlService> _log;
        private readonly IMemoryCache _cache;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

        public UrlService(AppDbContext db, ILogger<UrlService> log, IMemoryCache cache)
        {
            _db = db;
            _log = log;
            _cache = cache;
        }

        public async Task<ShortUrl> CreateAsync(string originalUrl, string? alias = null, TimeSpan? ttl = null, string? agentRunId = null)
        {
            if (!Uri.IsWellFormedUriString(originalUrl, UriKind.Absolute))
                throw new ArgumentException("Invalid URL", nameof(originalUrl));

            if (!string.IsNullOrWhiteSpace(alias))
            {
                // Custom alias requested: check for an existing alias up front (fast path,
                // works for all providers including EF Core InMemory used in tests), and also
                // guard against the DB's unique index rejecting a concurrent insert of the same
                // alias (a real race the AnyAsync check alone cannot fully prevent on SQLite).
                if (await _db.ShortUrls.AnyAsync(s => s.Alias == alias))
                    throw new InvalidOperationException("Alias already exists");

                try
                {
                    return await InsertAsync(alias, originalUrl, ttl, agentRunId);
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
                {
                    throw new InvalidOperationException("Alias already exists");
                }
            }

            // Classic Bitly/TinyURL algorithm: allocate a globally unique, monotonically
            // increasing numeric ID (via UrlSequence's autoincrement key) and Base62-encode it
            // into the alias. The sequence table guarantees uniqueness at the source, so no
            // collision-retry loop against ShortUrls is needed for system-generated aliases.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var generatedAlias = await GenerateAliasAsync();
                try
                {
                    return await InsertAsync(generatedAlias, originalUrl, ttl, agentRunId);
                }
                catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
                {
                    // Extremely unlikely given the unique sequence source, but retry defensively
                    // (e.g. if a legacy/random alias from before this change already occupies it).
                    _log.LogWarning("Generated alias {Alias} collided; retrying (attempt {Attempt}).", generatedAlias, attempt + 1);
                }
            }

            throw new InvalidOperationException("Failed to generate a unique alias after multiple attempts.");
        }

        private async Task<ShortUrl> InsertAsync(string alias, string originalUrl, TimeSpan? ttl, string? agentRunId)
        {
            var entity = new ShortUrl
            {
                Id = Guid.NewGuid(),
                Alias = alias,
                OriginalUrl = originalUrl,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = ttl.HasValue ? DateTime.UtcNow.Add(ttl.Value) : null,
                Clicks = 0,
                CreatedByRunId = agentRunId
            };

            _db.ShortUrls.Add(entity);
            await _db.SaveChangesAsync();
            _log.LogInformation("Created short url {Alias} for {Url}", alias, originalUrl);
            return entity;
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
            ex.InnerException is SqliteException { SqliteErrorCode: 19 }; // SQLITE_CONSTRAINT

        public async Task<ShortUrl?> ResolveAsync(string alias, string? referrer = null)
        {
            var cacheKey = $"shorturl:{alias}";
            if (!_cache.TryGetValue<ShortUrl>(cacheKey, out var cached) || cached == null)
            {
                cached = await _db.ShortUrls.AsNoTracking().SingleOrDefaultAsync(x => x.Alias == alias);
                if (cached != null)
                    _cache.Set(cacheKey, cached, CacheDuration);
            }

            if (cached == null) return null;
            if (cached.ExpiresAt.HasValue && cached.ExpiresAt.Value < DateTime.UtcNow) return null;

            // increment clicks atomically and record analytics event on the tracked entity
            var tracked = await _db.ShortUrls.SingleAsync(x => x.Alias == alias);
            tracked.Clicks++;
            _db.ClickEvents.Add(new ClickEvent
            {
                Id = Guid.NewGuid(),
                ShortUrlId = tracked.Id,
                Alias = alias,
                ClickedAtUtc = DateTime.UtcNow,
                Referrer = referrer
            });
            await _db.SaveChangesAsync();

            // keep cache in sync with the latest click count
            _cache.Set(cacheKey, tracked, CacheDuration);
            return tracked;
        }

        public Task<ShortUrl?> GetStatsAsync(string alias) =>
            _db.ShortUrls.SingleOrDefaultAsync(x => x.Alias == alias);

        /// <summary>
        /// Aggregates click analytics for an alias: clicks per day, top referrers, and the
        /// UTC hour with the highest click volume (per SPEC Ambiguity A2 decision).
        /// </summary>
        public async Task<AnalyticsResult?> GetAnalyticsAsync(string alias)
        {
            var shortUrlExists = await _db.ShortUrls.AnyAsync(s => s.Alias == alias);
            if (!shortUrlExists) return null;

            var events = await _db.ClickEvents.Where(c => c.Alias == alias).ToListAsync();

            var clicksByDay = events
                .GroupBy(e => e.ClickedAtUtc.Date.ToString("yyyy-MM-dd"))
                .ToDictionary(g => g.Key, g => g.Count());

            var topReferrers = events
                .Where(e => !string.IsNullOrWhiteSpace(e.Referrer))
                .GroupBy(e => e.Referrer!)
                .OrderByDescending(g => g.Count())
                .Take(5)
                .ToDictionary(g => g.Key, g => g.Count());

            int? peakHour = events.Count == 0
                ? null
                : events.GroupBy(e => e.ClickedAtUtc.Hour).OrderByDescending(g => g.Count()).First().Key;

            return new AnalyticsResult(alias, events.Count, clicksByDay, topReferrers, peakHour);
        }

        /// <summary>
        /// Classic Bitly/TinyURL alias generation: allocates a new globally unique,
        /// monotonically increasing numeric ID by inserting a row into <see cref="UrlSequence"/>
        /// (relying on the database's autoincrement primary key for uniqueness), then
        /// Base62-encodes that ID into a compact alphanumeric alias.
        /// </summary>
        private async Task<string> GenerateAliasAsync()
        {
            var sequence = new UrlSequence();
            _db.UrlSequences.Add(sequence);
            await _db.SaveChangesAsync();
            return Base62Encoder.Encode(sequence.Id);
        }
    }
}
