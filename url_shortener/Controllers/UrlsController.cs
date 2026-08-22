using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using url_shortener.DTOs;
using url_shortener.Services;

namespace url_shortener.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UrlsController : ControllerBase
{
    private readonly IUrlShortenerService _urlShortenerService;

    public UrlsController(IUrlShortenerService urlShortenerService)
    {
        _urlShortenerService = urlShortenerService;
    }

    [HttpPost]
    [EnableRateLimiting("CreateUrlPolicy")]
    public async Task<IActionResult> CreateShortUrl([FromBody] CreateShortUrlRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            Guid? userId = null;
            if (User.Identity?.IsAuthenticated == true)
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (Guid.TryParse(userIdClaim, out var parsedGuid))
                {
                    userId = parsedGuid;
                }
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var response = await _urlShortenerService.CreateShortUrlAsync(request, baseUrl, userId);

            return CreatedAtAction(nameof(GetStats), new { code = response.ShortCode }, response);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetUserUrls()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var urls = await _urlShortenerService.GetUserUrlsAsync(userId, baseUrl);
            return Ok(urls);
        }
        return Unauthorized();
    }

    [HttpGet("{code}/stats")]
    public async Task<IActionResult> GetStats(string code)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var stats = await _urlShortenerService.GetStatsAsync(code, baseUrl);

        if (stats == null)
        {
            return NotFound(new { message = $"Short URL code '{code}' not found or has expired." });
        }

        return Ok(stats);
    }

    [HttpDelete("{code}")]
    [Authorize]
    public async Task<IActionResult> DeleteShortUrl(string code)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var deleted = await _urlShortenerService.DeleteShortUrlAsync(code, userId);
            if (!deleted)
            {
                return NotFound(new { message = $"Short URL '{code}' not found." });
            }
            return NoContent();
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }
}
