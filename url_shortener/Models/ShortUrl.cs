namespace url_shortener.Models;

public class ShortUrl
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ShortCode { get; set; } = string.Empty;
    public string OriginalUrl { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public int ClickCount { get; set; }

    public User? User { get; set; }
    public ICollection<ClickLog> ClickLogs { get; set; } = new List<ClickLog>();
}
