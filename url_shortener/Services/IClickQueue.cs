using url_shortener.Models;

namespace url_shortener.Services;

public interface IClickQueue
{
    ValueTask QueueClickAsync(ClickEvent clickEvent);
    IAsyncEnumerable<ClickEvent> ReadAllAsync(CancellationToken cancellationToken);
}
