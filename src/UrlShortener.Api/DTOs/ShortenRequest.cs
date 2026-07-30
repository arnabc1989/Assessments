namespace UrlShortener.Api.DTOs
{
    /// <summary>
    /// Request model for creating a shortened URL.
    /// </summary>
    public class ShortenRequest
    {
        /// <summary>
        /// Gets or sets the original URL to be shortened.
        /// This is a required field.
        /// </summary>
        /// <example>https://github.com/username/repository/blob/main/README.md</example>
        public string Url { get; set; } = null!;

        /// <summary>
        /// Gets or sets the optional custom alias for the shortened URL.
        /// If not provided, a random alias will be generated.
        /// </summary>
        /// <example>my-custom-alias</example>
        public string? Alias { get; set; }

        /// <summary>
        /// Gets or sets the optional time-to-live (TTL) in minutes for the shortened URL.
        /// After this time, the URL will expire and become inaccessible.
        /// If not provided, the URL will not expire.
        /// </summary>
        /// <example>1440</example>
        public int? TtlMinutes { get; set; }
    }
}
