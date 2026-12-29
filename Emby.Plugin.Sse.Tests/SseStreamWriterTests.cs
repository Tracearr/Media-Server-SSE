using System;
using System.IO.Pipelines;
using System.Threading;
using System.Threading.Tasks;
using Emby.Plugin.Sse.Api;
using MediaBrowser.Model.Services;
using MediaServer.Sse.Core.Broadcasting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Emby.Plugin.Sse.Tests;

public class SseStreamWriterTests
{
    [Fact]
    public async Task WriteToAsync_ServerStopping_EndsStream()
    {
        using var broadcaster = new SseEventBroadcaster(NullLogger<SseEventBroadcaster>.Instance);
        using var stopping = new CancellationTokenSource();
        var response = Mock.Of<IResponse>(r => r.OutputWriter == new Pipe().Writer);
        var writer = new SseStreamWriter(broadcaster, "1.0.0.0", stopping.Token);

        var stream = writer.WriteToAsync(response, CancellationToken.None);
        Assert.False(stream.IsCompleted);
        Assert.Equal(1, broadcaster.SubscriberCount);

        stopping.Cancel();

        await stream.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, broadcaster.SubscriberCount);
    }
}
