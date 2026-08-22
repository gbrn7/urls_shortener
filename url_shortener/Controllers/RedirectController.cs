using Microsoft.AspNetCore.Mvc;
using url_shortener.Models;
using url_shortener.Services;

namespace url_shortener.Controllers;

[ApiController]
public class RedirectController : ControllerBase
{
    private readonly IUrlShortenerService _urlShortenerService;
    private readonly IClickQueue _clickQueue;

    public RedirectController(IUrlShortenerService urlShortenerService, IClickQueue clickQueue)
    {
        _urlShortenerService = urlShortenerService;
        _clickQueue = clickQueue;
    }

    [HttpGet("{shortCode}")]
    public async Task<IActionResult> RedirectToOriginal(string shortCode)
    {
        // Don't capture api routes if hit by accident
        if (shortCode.Equals("api", StringComparison.OrdinalIgnoreCase))
        {
            return NotFound();
        }

        var shortUrl = await _urlShortenerService.GetByShortCodeAsync(shortCode);

        if (shortUrl == null)
        {
            return NotFound(new { message = $"Short URL '{shortCode}' was not found or has expired." });
        }

        // Asynchronously enqueue click event (Non-blocking)
        var clickEvent = new ClickEvent
        {
            ShortUrlId = shortUrl.Id,
            ClickedAt = DateTime.UtcNow,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers["User-Agent"].ToString()
        };

        // Queue without blocking the redirect response
        await _clickQueue.QueueClickAsync(clickEvent);

        return Redirect(shortUrl.OriginalUrl);
    }
}
