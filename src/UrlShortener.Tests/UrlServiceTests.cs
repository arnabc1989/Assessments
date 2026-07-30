using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Threading.Tasks;
using UrlShortener.Api.Data;
using UrlShortener.Api.Services;
using Xunit;

namespace UrlShortener.Tests
{
    public class UrlServiceTests
    {
        private AppDbContext CreateDb()
        {
            var opts = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(opts);
        }

        private static UrlService CreateService(AppDbContext db) =>
            new UrlService(db, new Microsoft.Extensions.Logging.Abstractions.NullLogger<UrlService>(), new MemoryCache(new MemoryCacheOptions()));

        [Fact]
        public async Task CreateAndResolve_IncrementsClicks()
        {
            using var db = CreateDb();
            var svc = CreateService(db);
            var created = await svc.CreateAsync("https://example.com/test");
            var resolved = await svc.ResolveAsync(created.Alias);
            Assert.NotNull(resolved);
            Assert.Equal(1, resolved!.Clicks);
        }

        [Fact]
        public async Task DuplicateAlias_Throws()
        {
            using var db = CreateDb();
            var svc = CreateService(db);
            var a = await svc.CreateAsync("https://example.com/1", "alias1");
            await Assert.ThrowsAsync<InvalidOperationException>(() => svc.CreateAsync("https://example.com/2", "alias1"));
        }

        [Fact]
        public async Task GetAnalyticsAsync_ReturnsAggregatedClickData()
        {
            using var db = CreateDb();
            var svc = CreateService(db);
            var created = await svc.CreateAsync("https://example.com/analytics");

            await svc.ResolveAsync(created.Alias, "https://referrer-a.com");
            await svc.ResolveAsync(created.Alias, "https://referrer-a.com");
            await svc.ResolveAsync(created.Alias, "https://referrer-b.com");

            var analytics = await svc.GetAnalyticsAsync(created.Alias);

            Assert.NotNull(analytics);
            Assert.Equal(3, analytics!.TotalClicks);
            Assert.True(analytics.TopReferrers.ContainsKey("https://referrer-a.com"));
            Assert.Equal(2, analytics.TopReferrers["https://referrer-a.com"]);
            Assert.NotNull(analytics.PeakHourUtc);
        }

        [Fact]
        public async Task GetAnalyticsAsync_ReturnsNull_ForUnknownAlias()
        {
            using var db = CreateDb();
            var svc = CreateService(db);
            var analytics = await svc.GetAnalyticsAsync("does-not-exist");
            Assert.Null(analytics);
        }
    }
}
