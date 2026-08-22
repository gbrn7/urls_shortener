namespace url_shortener.Models;

public class ClickEvent
{
    public Guid ShortUrlId { get; set; }
    public DateTime ClickedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}
