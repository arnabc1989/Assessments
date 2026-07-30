using System.ComponentModel.DataAnnotations;

namespace UrlShortener.Api.Models
{
    /// <summary>
    /// Records a single click on a short URL for analytics purposes (clicks/day,
    /// referrer breakdown, peak-hour analysis). Added as a companion event log to the
    /// existing <see cref="ShortUrl.Clicks"/> counter, which is retained for backward
    /// compatibility with existing stats consumers.
    /// </summary>
    public class ClickEvent
    {
        [Key]
        public Guid Id { get; set; }

        /// <summary>Foreign key to the <see cref="ShortUrl"/> that was clicked.</summary>
        [Required]
        public Guid ShortUrlId { get; set; }

        /// <summary>The alias that was clicked, denormalized for simpler analytics queries.</summary>
        [Required]
        public string Alias { get; set; } = null!;

        public DateTime ClickedAtUtc { get; set; }

        /// <summary>The HTTP Referer header value at the time of the click, if present.</summary>
        public string? Referrer { get; set; }
    }
}
