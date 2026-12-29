using System;
using System.Threading;
using Emby.Plugin.Sse.Api;
using MediaBrowser.Model.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Moq;
using Xunit;

namespace Emby.Plugin.Sse.Tests;

public class HostLifetimeTests
{
    [Fact]
    public void GetStoppingToken_RequestHoldsHttpContext_ReturnsApplicationStopping()
    {
        using var stopping = new CancellationTokenSource();
        var lifetime = Mock.Of<IHostApplicationLifetime>(l => l.ApplicationStopping == stopping.Token);
        var services = Mock.Of<IServiceProvider>(s => s.GetService(typeof(IHostApplicationLifetime)) == lifetime);
        var request = new KestrelRequest(new DefaultHttpContext { RequestServices = services });

        Assert.Equal(stopping.Token, HostLifetime.GetStoppingToken(request, Mock.Of<ILogger>()));
    }

    [Fact]
    public void GetStoppingToken_NoHttpContext_WarnsAndReturnsNone()
    {
        var logger = new Mock<ILogger>();

        Assert.Equal(CancellationToken.None, HostLifetime.GetStoppingToken(new object(), logger.Object));

        logger.Verify(l => l.Warn(It.IsAny<string>(), It.IsAny<object[]>()), Times.Once);
    }

    // Same shape as Emby's NetCoreRequest: the context is only reachable as a private field
    private sealed class KestrelRequest(HttpContext context)
    {
        private readonly HttpContext _context = context;

        public override string ToString() => _context.TraceIdentifier;
    }
}
