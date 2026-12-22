using MediaServer.Sse.Core.Broadcasting;
using Jellyfin.Plugin.Sse.Consumers;
using MediaServer.Sse.Core.Models;
using Jellyfin.Data.Events.Users;
using Jellyfin.Database.Implementations.Entities;
using Moq;
using Xunit;

namespace MediaServer.Sse.Tests.Consumers;

public class UserConsumerTests
{
    private readonly Mock<ISseEventBroadcaster> _broadcaster = new();
    private readonly User _user = new("alice", "auth", "reset") { Id = Guid.NewGuid() };
    private readonly UserSseConsumer _consumer;

    public UserConsumerTests()
    {
        _consumer = new UserSseConsumer(_broadcaster.Object);
    }

    [Fact]
    public async Task OnEvent_UserCreated_BroadcastsUserCreated()
    {
        await _consumer.OnEvent(new UserCreatedEventArgs(_user));

        VerifyBroadcast("user.created");
    }

    [Fact]
    public async Task OnEvent_UserUpdated_BroadcastsUserUpdated()
    {
        await _consumer.OnEvent(new UserUpdatedEventArgs(_user));

        VerifyBroadcast("user.updated");
    }

    [Fact]
    public async Task OnEvent_UserDeleted_BroadcastsUserDeleted()
    {
        await _consumer.OnEvent(new UserDeletedEventArgs(_user));

        VerifyBroadcast("user.deleted");
    }

    private void VerifyBroadcast(string eventType) =>
        _broadcaster.Verify(b => b.Broadcast(It.Is<SseEvent>(e =>
            e.EventType == eventType &&
            e.UserId == _user.Id.ToString("N") &&
            e.Username == "alice")), Times.Once);
}
