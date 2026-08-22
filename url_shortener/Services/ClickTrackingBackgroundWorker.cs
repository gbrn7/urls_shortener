using Microsoft.EntityFrameworkCore;
using url_shortener.Data;
using url_shortener.Models;

namespace url_shortener.Services;

public class ClickTrackingBackgroundWorker : BackgroundService
{
    private readonly IClickQueue _queue;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ClickTrackingBackgroundWorker> _logger;

    public ClickTrackingBackgroundWorker(
        IClickQueue queue,
        IServiceProvider serviceProvider,
        ILogger<ClickTrackingBackgroundWorker> logger)
    {
        _queue = queue;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Click Tracking Background Worker is starting.");

        try
        {
            await foreach (var clickEvent in _queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    // Create click log entry
                    var clickLog = new ClickLog
                    {
                        Id = Guid.NewGuid(),
                        ShortUrlId = clickEvent.ShortUrlId,
                        ClickedAt = clickEvent.ClickedAt,
                        IpAddress = clickEvent.IpAddress,
                        UserAgent = clickEvent.UserAgent
                    };

                    context.ClickLogs.Add(clickLog);

                    // Fetch short URL and update counter using standard state tracking
                    var shortUrl = await context.ShortUrls
                        .FirstOrDefaultAsync(s => s.Id == clickEvent.ShortUrlId, stoppingToken);
                    if (shortUrl != null)
                    {
                        shortUrl.ClickCount++;
                    }

                    await context.SaveChangesAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing click tracking event for ShortUrlId: {ShortUrlId}", clickEvent.ShortUrlId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Click Tracking Background Worker is stopping due to cancellation.");
        }
    }
}
