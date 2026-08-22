using url_shortener.DTOs;
using url_shortener.Models;

namespace url_shortener.Services;

public interface IUrlShortenerService
{
    Task<ShortUrlResponse> CreateShortUrlAsync(CreateShortUrlRequest request, string baseUrl, Guid? userId = null);
    Task<ShortUrl?> GetByShortCodeAsync(string shortCode);
    Task IncrementClickCountAsync(string shortCode);
    Task<ShortUrlResponse?> GetStatsAsync(string shortCode, string baseUrl);
    Task<IEnumerable<ShortUrlResponse>> GetUserUrlsAsync(Guid userId, string baseUrl);
    Task<bool> DeleteShortUrlAsync(string shortCode, Guid userId);
}
