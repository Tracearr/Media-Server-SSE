using System.Reflection;
using Jellyfin.Plugin.Sse.Api;
using MediaBrowser.Common.Api;
using MediaServer.Sse.Core.Broadcasting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace MediaServer.Sse.Tests.Api;

public class SseControllerTests
{
    [Fact]
    public void EventsRequireAnAdministrator()
    {
        var attribute = typeof(SseController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(Policies.RequiresElevation, attribute.Policy);
    }

    [Fact]
    public async Task GetEvents_ServerStopping_EndsStream()
    {
        using var broadcaster = new SseEventBroadcaster(NullLogger<SseEventBroadcaster>.Instance);
        using var stopping = new CancellationTokenSource();
        var controller = new SseController(
            broadcaster,
            Mock.Of<IHostApplicationLifetime>(l => l.ApplicationStopping == stopping.Token),
            NullLogger<SseController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var stream = controller.GetEvents();
        Assert.False(stream.IsCompleted);
        Assert.Equal(1, broadcaster.SubscriberCount);

        stopping.Cancel();

        await stream.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, broadcaster.SubscriberCount);
    }
}
