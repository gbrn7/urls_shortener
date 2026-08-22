using System.Collections.Concurrent;
using System.Security.Cryptography;
using url_shortener.DTOs;
using url_shortener.Models;

namespace url_shortener.Services;

public class InMemoryUrlShortenerService : IUrlShortenerService
{
    private readonly ConcurrentDictionary<string, ShortUrl> _urls = new(StringComparer.OrdinalIgnoreCase);
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public Task<ShortUrlResponse> CreateShortUrlAsync(CreateShortUrlRequest request, string baseUrl, Guid? userId = null)
    {
        string shortCode;

        if (!string.IsNullOrWhiteSpace(request.CustomAlias))
        {
            shortCode = request.CustomAlias.Trim();

            if (_urls.ContainsKey(shortCode))
            {
                throw new InvalidOperationException($"Alias '{shortCode}' is already in use.");
            }
        }
        else
        {
            shortCode = GenerateUniqueShortCode();
        }

        var shortUrlModel = new ShortUrl
        {
            Id = Guid.NewGuid(),
            ShortCode = shortCode,
            OriginalUrl = request.OriginalUrl,
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            ClickCount = 0
        };

        if (!_urls.TryAdd(shortCode, shortUrlModel))
        {
            throw new InvalidOperationException($"Failed to create short URL for code '{shortCode}'.");
        }

        var response = MapToResponse(shortUrlModel, baseUrl);
        return Task.FromResult(response);
    }

    public Task<ShortUrl?> GetByShortCodeAsync(string shortCode)
    {
        if (_urls.TryGetValue(shortCode, out var shortUrl))
        {
            // Check expiry
            if (shortUrl.ExpiresAt.HasValue && shortUrl.ExpiresAt.Value < DateTime.UtcNow)
            {
                return Task.FromResult<ShortUrl?>(null);
            }

            return Task.FromResult<ShortUrl?>(shortUrl);
        }

        return Task.FromResult<ShortUrl?>(null);
    }

    public Task IncrementClickCountAsync(string shortCode)
    {
        if (_urls.TryGetValue(shortCode, out var shortUrl))
        {
            lock (shortUrl)
            {
                shortUrl.ClickCount++;
            }
        }

        return Task.CompletedTask;
    }

    public Task<ShortUrlResponse?> GetStatsAsync(string shortCode, string baseUrl)
    {
        if (_urls.TryGetValue(shortCode, out var shortUrl))
        {
            var response = MapToResponse(shortUrl, baseUrl);
            return Task.FromResult<ShortUrlResponse?>(response);
        }

        return Task.FromResult<ShortUrlResponse?>(null);
    }

    public Task<IEnumerable<ShortUrlResponse>> GetUserUrlsAsync(Guid userId, string baseUrl)
    {
        var userUrls = _urls.Values
            .Where(u => u.UserId == userId)
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => MapToResponse(u, baseUrl))
            .ToList();

        return Task.FromResult<IEnumerable<ShortUrlResponse>>(userUrls);
    }

    public Task<bool> DeleteShortUrlAsync(string shortCode, Guid userId)
    {
        if (!_urls.TryGetValue(shortCode, out var shortUrl))
        {
            return Task.FromResult(false);
        }

        if (shortUrl.UserId != userId)
        {
            throw new UnauthorizedAccessException("You are not authorized to delete this short URL.");
        }

        _urls.TryRemove(shortCode, out _);
        return Task.FromResult(true);
    }

    private string GenerateUniqueShortCode(int length = 6)
    {
        while (true)
        {
            var code = GenerateRandomString(length);
            if (!_urls.ContainsKey(code))
            {
                return code;
            }
        }
    }

    private static string GenerateRandomString(int length)
    {
        var chars = new char[length];
        var bytes = RandomNumberGenerator.GetBytes(length);

        for (int i = 0; i < length; i++)
        {
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        }

        return new string(chars);
    }

    private static ShortUrlResponse MapToResponse(ShortUrl model, string baseUrl)
    {
        return new ShortUrlResponse
        {
            ShortCode = model.ShortCode,
            ShortUrl = $"{baseUrl.TrimEnd('/')}/{model.ShortCode}",
            OriginalUrl = model.OriginalUrl,
            ExpiresAt = model.ExpiresAt,
            CreatedAt = model.CreatedAt,
            ClickCount = model.ClickCount
        };
    }
}
