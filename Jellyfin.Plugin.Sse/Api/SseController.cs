using System.Text.Json;
using Jellyfin.Plugin.Sse;
using MediaBrowser.Common.Api;
using MediaServer.Sse.Core.Broadcasting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Sse.Api;

[Authorize(Policy = Policies.RequiresElevation)]
[ApiController]
[Route("api/sse")]
public class SseController(
    ISseEventBroadcaster broadcaster,
    IHostApplicationLifetime lifetime,
    ILogger<SseController> logger) : ControllerBase
{
    [HttpGet("events")]
    [Produces("text/event-stream")]
    public async Task GetEvents()
    {
        Response.Headers.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        Response.Headers.Connection = "keep-alive";

        // Kestrel cancels RequestAborted on shutdown only after waiting out the host's 30s timeout
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(
            HttpContext.RequestAborted, lifetime.ApplicationStopping);

        var (id, reader) = broadcaster.Subscribe();
        logger.LogInformation("SSE client connected: {Id}", id);

        try
        {
            var version = typeof(SsePlugin).Assembly.GetName().Version?.ToString();
            await Response.WriteAsync(SseHello.BuildFrame(version, "jellyfin"), cts.Token);
            await Response.Body.FlushAsync(cts.Token);

            await foreach (var evt in reader.ReadAllAsync(cts.Token))
            {
                var data = JsonSerializer.Serialize(evt);
                await Response.WriteAsync($"event: {evt.EventType}\ndata: {data}\n\n", cts.Token);
                await Response.Body.FlushAsync(cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // expected on client disconnect or server shutdown
        }
        finally
        {
            broadcaster.Unsubscribe(id);
            logger.LogInformation("SSE client disconnected: {Id}", id);
        }
    }
}
