using System.ComponentModel.DataAnnotations;

namespace UrlShortener.Api.Models
{
    public class ShortUrl
    {
        [Key]
        public Guid Id { get; set; }
        [Required]
        public string Alias { get; set; } = null!;
        [Required]
        public string OriginalUrl { get; set; } = null!;
        public DateTime CreatedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public int Clicks { get; set; }
        public string? CreatedByRunId { get; set; }
        public string? Metadata { get; set; }
    }
}
