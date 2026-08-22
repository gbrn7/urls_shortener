namespace url_shortener.Models;

public class ClickLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShortUrlId { get; set; }
    public DateTime ClickedAt { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    public ShortUrl? ShortUrl { get; set; }
}
