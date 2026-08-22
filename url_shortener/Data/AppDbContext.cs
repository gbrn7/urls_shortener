using Microsoft.EntityFrameworkCore;
using MongoDB.EntityFrameworkCore.Extensions;
using url_shortener.Models;

namespace url_shortener.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<ShortUrl> ShortUrls => Set<ShortUrl>();
    public DbSet<ClickLog> ClickLogs => Set<ClickLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().ToCollection("users");
        modelBuilder.Entity<ShortUrl>().ToCollection("short_urls");
        modelBuilder.Entity<ClickLog>().ToCollection("click_logs");

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<ShortUrl>(entity =>
        {
            entity.HasIndex(s => s.ShortCode).IsUnique();
        });
    }
}
