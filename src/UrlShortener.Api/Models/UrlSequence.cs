namespace UrlShortener.Api.Models
{
    /// <summary>
    /// Monotonic counter used purely as a unique ID generator for Base62-encoded short URL
    /// aliases (the classic Bitly/TinyURL design: a globally unique, strictly increasing
    /// sequence number, Base62-encoded into the alias). Backed by SQLite's own autoincrement
    /// primary key, which guarantees uniqueness without a collision-retry loop.
    /// </summary>
    public class UrlSequence
    {
        public long Id { get; set; }
    }
}
