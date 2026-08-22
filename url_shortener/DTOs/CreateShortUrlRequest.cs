using System.ComponentModel.DataAnnotations;

namespace url_shortener.DTOs;

public class CreateShortUrlRequest
{
    [Required(ErrorMessage = "OriginalUrl is required.")]
    [Url(ErrorMessage = "Invalid URL format.")]
    public string OriginalUrl { get; set; } = string.Empty;

    public string? CustomAlias { get; set; }

    public DateTime? ExpiresAt { get; set; }
}
