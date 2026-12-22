using MediaServer.Sse.Core.Broadcasting;
using Jellyfin.Plugin.Sse.Consumers;
using MediaServer.Sse.Core.Models;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Controller.Events.Authentication;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Dto;
using Moq;
using Xunit;

namespace MediaServer.Sse.Tests.Consumers;

public class LoginConsumerTests
{
    private readonly Mock<ISseEventBroadcaster> _broadcaster = new();
    private readonly LoginSseConsumer _consumer;

    public LoginConsumerTests()
    {
        _consumer = new LoginSseConsumer(_broadcaster.Object);
    }

    [Fact]
    public async Task OnEvent_LoginSucceeded_BroadcastsUserLogin()
    {
        var userId = Guid.NewGuid();

        await _consumer.OnEvent(new AuthenticationResultEventArgs(new AuthenticationResult
        {
            User = new UserDto { Id = userId, Name = "alice" },
            SessionInfo = new SessionInfoDto
            {
                Id = "session1",
                Client = "Jellyfin Web",
                DeviceName = "Firefox",
                DeviceId = "device1",
                RemoteEndPoint = "203.0.113.7",
            },
        }));

        _broadcaster.Verify(b => b.Broadcast(It.Is<SseEvent>(e =>
            e.EventType == "user.login" &&
            e.UserId == userId.ToString("N") &&
            e.Username == "alice" &&
            e.SessionId == "session1" &&
            e.App == "Jellyfin Web" &&
            e.Device == "Firefox" &&
            e.DeviceId == "device1" &&
            e.IpAddress == "203.0.113.7")), Times.Once);
    }

    [Fact]
    public async Task OnEvent_LoginFailed_BroadcastsUserLoginFailed()
    {
        await _consumer.OnEvent(new AuthenticationRequestEventArgs(new AuthenticationRequest
        {
            Username = "alice",
            Password = "hunter2",
            App = "Jellyfin Web",
            DeviceName = "Firefox",
            DeviceId = "device1",
            RemoteEndPoint = "203.0.113.7",
        }));

        _broadcaster.Verify(b => b.Broadcast(It.Is<SseEvent>(e =>
            e.EventType == "user.login.failed" &&
            e.UserId == null &&
            e.Username == "alice" &&
            e.App == "Jellyfin Web" &&
            e.Device == "Firefox" &&
            e.DeviceId == "device1" &&
            e.IpAddress == "203.0.113.7")), Times.Once);
    }
}
