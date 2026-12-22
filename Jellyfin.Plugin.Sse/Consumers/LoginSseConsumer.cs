using MediaServer.Sse.Core.Broadcasting;
using MediaServer.Sse.Core.Models;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Events.Authentication;

namespace Jellyfin.Plugin.Sse.Consumers;

public class LoginSseConsumer(ISseEventBroadcaster broadcaster) :
    IEventConsumer<AuthenticationResultEventArgs>,
    IEventConsumer<AuthenticationRequestEventArgs>
{
    public Task OnEvent(AuthenticationResultEventArgs eventArgs)
    {
        var session = eventArgs.SessionInfo;
        broadcaster.Broadcast(new SseEvent
        {
            EventType = "user.login",
            UserId = eventArgs.User.Id.ToString("N"),
            Username = eventArgs.User.Name,
            SessionId = session?.Id,
            App = session?.Client,
            Device = session?.DeviceName,
            DeviceId = session?.DeviceId,
            IpAddress = session?.RemoteEndPoint
        });

        return Task.CompletedTask;
    }

    public Task OnEvent(AuthenticationRequestEventArgs eventArgs)
    {
        broadcaster.Broadcast(new SseEvent
        {
            EventType = "user.login.failed",
            Username = eventArgs.Username,
            App = eventArgs.App,
            Device = eventArgs.DeviceName,
            DeviceId = eventArgs.DeviceId,
            IpAddress = eventArgs.RemoteEndPoint
        });

        return Task.CompletedTask;
    }
}
