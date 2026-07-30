using Microsoft.EntityFrameworkCore;
using UrlShortener.Api.Models;

namespace UrlShortener.Api.Data
{
    public class AppDbContext : DbContext
    {
        public DbSet<ShortUrl> ShortUrls { get; set; } = null!;
        public DbSet<ClickEvent> ClickEvents { get; set; } = null!;
        public DbSet<UrlSequence> UrlSequences { get; set; } = null!;
        public AppDbContext(DbContextOptions<AppDbContext> opts) : base(opts) { }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ShortUrl>()
                .HasIndex(s => s.Alias)
                .IsUnique();

            modelBuilder.Entity<ClickEvent>()
                .HasIndex(c => c.Alias);

            // Backs the Base62 unique-ID alias generator: each row's autoincrement Id is the
            // globally unique sequence value that gets Base62-encoded into a short URL alias.
            modelBuilder.Entity<UrlSequence>()
                .Property(s => s.Id)
                .ValueGeneratedOnAdd();
        }
    }
}
