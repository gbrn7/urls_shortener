using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using url_shortener.Data;
using url_shortener.DTOs;
using url_shortener.Models;

namespace url_shortener.Services;

public class EfUrlShortenerService : IUrlShortenerService
{
    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public EfUrlShortenerService(AppDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<ShortUrlResponse> CreateShortUrlAsync(CreateShortUrlRequest request, string baseUrl, Guid? userId = null)
    {
        string shortCode;

        if (!string.IsNullOrWhiteSpace(request.CustomAlias))
        {
            shortCode = request.CustomAlias.Trim();

            var exists = await _context.ShortUrls.AnyAsync(s => s.ShortCode == shortCode);
            if (exists)
            {
                throw new InvalidOperationException($"Alias '{shortCode}' is already in use.");
            }
        }
        else
        {
            shortCode = await GenerateUniqueShortCodeAsync();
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

        _context.ShortUrls.Add(shortUrlModel);
        await _context.SaveChangesAsync();

        return MapToResponse(shortUrlModel, baseUrl);
    }

    public async Task<ShortUrl?> GetByShortCodeAsync(string shortCode)
    {
        var cacheKey = $"shorturl-{shortCode.ToLower()}";

        if (!_cache.TryGetValue<ShortUrl>(cacheKey, out var shortUrl))
        {
            shortUrl = await _context.ShortUrls
                .FirstOrDefaultAsync(s => s.ShortCode == shortCode);

            if (shortUrl != null)
            {
                var cacheEntryOptions = new MemoryCacheEntryOptions();

                if (shortUrl.ExpiresAt.HasValue)
                {
                    // Cache expires when the short link expires
                    cacheEntryOptions.SetAbsoluteExpiration(shortUrl.ExpiresAt.Value);
                }
                else
                {
                    // Sliding expiration: expires if not accessed for 10 minutes
                    cacheEntryOptions.SetSlidingExpiration(TimeSpan.FromMinutes(10));
                }

                _cache.Set(cacheKey, shortUrl, cacheEntryOptions);
            }
        }

        if (shortUrl == null)
        {
            return null;
        }

        // Verify expiry
        if (shortUrl.ExpiresAt.HasValue && shortUrl.ExpiresAt.Value < DateTime.UtcNow)
        {
            _cache.Remove(cacheKey);
            return null;
        }

        return shortUrl;
    }

    public async Task IncrementClickCountAsync(string shortCode)
    {
        var shortUrl = await _context.ShortUrls
            .FirstOrDefaultAsync(s => s.ShortCode == shortCode);

        if (shortUrl != null)
        {
            shortUrl.ClickCount++;
            await _context.SaveChangesAsync();

            // Invalidate cache since ClickCount has updated in DB
            var cacheKey = $"shorturl-{shortCode.ToLower()}";
            _cache.Remove(cacheKey);
        }
    }

    public async Task<ShortUrlResponse?> GetStatsAsync(string shortCode, string baseUrl)
    {
        var shortUrl = await _context.ShortUrls
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.ShortCode == shortCode);

        if (shortUrl == null)
        {
            return null;
        }

        return MapToResponse(shortUrl, baseUrl);
    }

    public async Task<IEnumerable<ShortUrlResponse>> GetUserUrlsAsync(Guid userId, string baseUrl)
    {
        var urls = await _context.ShortUrls
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        return urls.Select(u => MapToResponse(u, baseUrl));
    }

    public async Task<bool> DeleteShortUrlAsync(string shortCode, Guid userId)
    {
        var shortUrl = await _context.ShortUrls
            .FirstOrDefaultAsync(s => s.ShortCode == shortCode);

        if (shortUrl == null)
        {
            return false;
        }

        if (shortUrl.UserId != userId)
        {
            throw new UnauthorizedAccessException("You are not authorized to delete this short URL.");
        }

        _context.ShortUrls.Remove(shortUrl);
        await _context.SaveChangesAsync();

        // Invalidate cache
        var cacheKey = $"shorturl-{shortCode.ToLower()}";
        _cache.Remove(cacheKey);

        return true;
    }

    private async Task<string> GenerateUniqueShortCodeAsync(int length = 6)
    {
        while (true)
        {
            var code = GenerateRandomString(length);
            var exists = await _context.ShortUrls.AnyAsync(s => s.ShortCode == code);
            if (!exists)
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
