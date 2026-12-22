using MediaServer.Sse.Core.Broadcasting;
using MediaServer.Sse.Core.Models;
using Jellyfin.Data.Events.Users;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Events;

namespace Jellyfin.Plugin.Sse.Consumers;

public class UserSseConsumer(ISseEventBroadcaster broadcaster) :
    IEventConsumer<UserCreatedEventArgs>,
    IEventConsumer<UserUpdatedEventArgs>,
    IEventConsumer<UserDeletedEventArgs>
{
    public Task OnEvent(UserCreatedEventArgs eventArgs) => Broadcast("user.created", eventArgs.Argument);

    public Task OnEvent(UserUpdatedEventArgs eventArgs) => Broadcast("user.updated", eventArgs.Argument);

    public Task OnEvent(UserDeletedEventArgs eventArgs) => Broadcast("user.deleted", eventArgs.Argument);

    private Task Broadcast(string eventType, User user)
    {
        broadcaster.Broadcast(new SseEvent
        {
            EventType = eventType,
            UserId = user.Id.ToString("N"),
            Username = user.Username
        });

        return Task.CompletedTask;
    }
}
