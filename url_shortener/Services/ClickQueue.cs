using System.Threading.Channels;
using url_shortener.Models;

namespace url_shortener.Services;

public class ClickQueue : IClickQueue
{
    private readonly Channel<ClickEvent> _channel;

    public ClickQueue()
    {
        var options = new BoundedChannelOptions(10000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = false,
            SingleReader = true
        };
        _channel = Channel.CreateBounded<ClickEvent>(options);
    }

    public ValueTask QueueClickAsync(ClickEvent clickEvent)
    {
        return _channel.Writer.WriteAsync(clickEvent);
    }

    public IAsyncEnumerable<ClickEvent> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
