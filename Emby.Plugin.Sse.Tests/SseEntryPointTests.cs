using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading.Channels;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Activity;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Events;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Tasks;
using MediaServer.Sse.Core.Broadcasting;
using MediaServer.Sse.Core.Models;
using Moq;
using Xunit;

namespace Emby.Plugin.Sse.Tests;

public class SseEntryPointTests : IDisposable
{
    private readonly Mock<ISessionManager> _sessionManager;
    private readonly Mock<ILibraryManager> _libraryManager;
    private readonly Mock<ITaskManager> _taskManager;
    private readonly Mock<IActivityManager> _activityManager;
    private readonly Mock<IUserManager> _userManager;
    private readonly Mock<ILogManager> _logManager;
    private readonly Mock<ILogger> _logger;

    public SseEntryPointTests()
    {
        _sessionManager = new Mock<ISessionManager>();
        _libraryManager = new Mock<ILibraryManager>();
        _taskManager = new Mock<ITaskManager>();
        _activityManager = new Mock<IActivityManager>();
        _userManager = new Mock<IUserManager>();
        _logManager = new Mock<ILogManager>();
        _logger = new Mock<ILogger>();
        _logManager.Setup(m => m.GetLogger(It.IsAny<string>())).Returns(_logger.Object);
    }

    private SseEntryPoint CreateEntryPoint() =>
        new SseEntryPoint(
            _sessionManager.Object,
            _libraryManager.Object,
            _taskManager.Object,
            _activityManager.Object,
            _userManager.Object,
            _logManager.Object);

    public void Dispose()
    {
        // Clean up static state between tests
        SseEntryPoint.Broadcaster?.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Run_SetsBroadcasterStaticProperty()
    {
        var entryPoint = CreateEntryPoint();

        entryPoint.Run();

        Assert.NotNull(SseEntryPoint.Broadcaster);
        entryPoint.Dispose();
    }

    [Fact]
    public void Dispose_ClearsBroadcaster()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        Assert.NotNull(SseEntryPoint.Broadcaster);

        entryPoint.Dispose();

        Assert.Null(SseEntryPoint.Broadcaster);
    }

    [Fact]
    public void PlaybackStart_BroadcastsPlayingEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var userId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var args = CreatePlaybackProgressArgs(userId, itemId, sessionId: "session1", isPaused: false, positionTicks: 100);
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackStart += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("playing", evt!.EventType);
        Assert.Equal("session1", evt.SessionId);
        Assert.Equal(itemId.ToString("N"), evt.ItemId);
        Assert.Equal(userId.ToString("N"), evt.UserId);
        Assert.Equal("playing", evt.State);

        entryPoint.Dispose();
    }

    [Fact]
    public void PlaybackProgress_NotPaused_BroadcastsProgressEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var userId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var args = CreatePlaybackProgressArgs(userId, itemId, sessionId: "s1", isPaused: false, positionTicks: 10000);
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackProgress += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("progress", evt!.EventType);
        Assert.Equal("playing", evt.State);
        Assert.Equal(10000L, evt.PositionTicks);

        entryPoint.Dispose();
    }

    [Fact]
    public void PlaybackProgress_Paused_BroadcastsPausedEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var userId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var args = CreatePlaybackProgressArgs(userId, itemId, sessionId: "s1", isPaused: true, positionTicks: 5000);
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackProgress += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("paused", evt!.EventType);
        Assert.Equal("paused", evt.State);
        Assert.Equal(5000L, evt.PositionTicks);

        entryPoint.Dispose();
    }

    [Fact]
    public void PlaybackStopped_BroadcastsStoppedEventWithPlayedToCompletion()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var userId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var args = CreatePlaybackStopArgs(userId, itemId, sessionId: "session1", playedToCompletion: true);
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackStopped += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("stopped", evt!.EventType);
        Assert.Equal("stopped", evt.State);
        Assert.True(evt.PlayedToCompletion);

        entryPoint.Dispose();
    }

    [Fact]
    public void SessionStarted_BroadcastsSessionStartEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var args = new SessionEventArgs
        {
            SessionInfo = new SessionInfo { Id = "sess-42", UserId = "user-abc" }
        };
        var reader = Subscribe();

        _sessionManager.Raise(m => m.SessionStarted += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("session.start", evt!.EventType);
        Assert.Equal("sess-42", evt.SessionId);
        Assert.Equal("user-abc", evt.UserId);

        entryPoint.Dispose();
    }

    [Fact]
    public void SessionEnded_BroadcastsSessionEndEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var args = new SessionEventArgs
        {
            SessionInfo = new SessionInfo { Id = "sess-99", UserId = "user-xyz" }
        };
        var reader = Subscribe();

        _sessionManager.Raise(m => m.SessionEnded += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("session.end", evt!.EventType);
        Assert.Equal("sess-99", evt.SessionId);
        Assert.Equal("user-xyz", evt.UserId);

        entryPoint.Dispose();
    }

    [Fact]
    public void PlaybackStart_SkipsWhenNoUsers()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var args = CreatePlaybackProgressArgs(Guid.Empty, Guid.NewGuid(), "s1", false, 0, includeUser: false);
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackStart += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.Null(evt);

        entryPoint.Dispose();
    }

    [Fact]
    public void PlaybackStart_SkipsWhenItemIsNull()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var userId = Guid.NewGuid();
        var user = new User { Id = userId };
        var args = new PlaybackProgressEventArgs
        {
            Item = null!,
            Session = new SessionInfo { Id = "s1" },
            Users = new List<User> { user },
            PlaybackPositionTicks = 0
        };
        var reader = Subscribe();

        _sessionManager.Raise(m => m.PlaybackStart += null, _sessionManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.Null(evt);

        entryPoint.Dispose();
    }

    [Fact]
    public void ItemAdded_BroadcastsLibraryItemAddedEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var args = CreateItemChangeArgs(internalId: 2539, parentInternalId: 17);
        var reader = Subscribe();

        _libraryManager.Raise(m => m.ItemAdded += null, _libraryManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("library.item.added", evt!.EventType);
        Assert.Equal("2539", evt.ItemId);
        Assert.Equal("Audio", evt.ItemType);
        Assert.Equal("17", evt.ParentId);

        entryPoint.Dispose();
    }

    [Fact]
    public void ItemRemoved_BroadcastsLibraryItemRemovedEvent()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var args = CreateItemChangeArgs(internalId: 2539, parentInternalId: 17);
        var reader = Subscribe();

        _libraryManager.Raise(m => m.ItemRemoved += null, _libraryManager.Object, args);

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("library.item.removed", evt!.EventType);
        Assert.Equal("2539", evt.ItemId);

        entryPoint.Dispose();
    }

    [Fact]
    public void ItemAdded_SkipsThemeMedia()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var item = new Audio { Id = Guid.NewGuid(), ExtraType = ExtraType.ThemeSong };
        var args = new ItemChangeEventArgs(_libraryManager.Object) { Item = item };
        var reader = Subscribe();

        _libraryManager.Raise(m => m.ItemAdded += null, _libraryManager.Object, args);

        Assert.Null(ReadSingle(reader));

        entryPoint.Dispose();
    }

    [Fact]
    public void ItemAdded_SkipsVirtualItem()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var item = new Audio { Id = Guid.NewGuid(), IsVirtualItem = true };
        var args = new ItemChangeEventArgs(_libraryManager.Object) { Item = item };
        var reader = Subscribe();

        _libraryManager.Raise(m => m.ItemAdded += null, _libraryManager.Object, args);

        Assert.Null(ReadSingle(reader));

        entryPoint.Dispose();
    }

    [Fact]
    public void ItemAdded_UnexpectedItemShape_LogsAndDropsInsteadOfThrowing()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();

        var item = new ThrowingItem { Id = Guid.NewGuid() };
        var args = new ItemChangeEventArgs(_libraryManager.Object) { Item = item };
        var reader = Subscribe();

        _libraryManager.Raise(m => m.ItemAdded += null, _libraryManager.Object, args);

        Assert.Null(ReadSingle(reader));
        _logger.Verify(l => l.ErrorException(It.IsAny<string>(), It.IsAny<Exception>()), Times.Once);

        entryPoint.Dispose();
    }

    [Fact]
    public void ActivityEntryCreated_OtherType_BroadcastsNothing()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();

        RaiseActivity(new ActivityLogEntry { Type = "VideoPlayback", Name = "alice is playing Heat" });

        Assert.Null(ReadSingle(reader));

        entryPoint.Dispose();
    }

    [Fact]
    public void ActivityEntryCreated_Download_BroadcastsLibraryItemDownloaded()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();
        var userId = Guid.NewGuid();

        RaiseActivity(new ActivityLogEntry
        {
            Type = "UserDownloadingContent",
            Name = "alice is Downloading Heat",
            ShortOverview = "From Emby Home with Emby Web on Firefox",
            UserId = userId.ToString(),
        });

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("library.item.downloaded", evt!.EventType);
        Assert.Equal(userId.ToString("N"), evt.UserId);
        Assert.Null(evt.ItemId);
        Assert.Equal("alice is Downloading Heat", evt.ItemName);
        Assert.Equal("Emby Web", evt.App);
        Assert.Equal("Firefox", evt.Device);
        _userManager.Verify(m => m.GetUserById(It.IsAny<long>()), Times.Never);

        entryPoint.Dispose();
    }

    [Fact]
    public void ActivityEntryCreated_NumericUserId_ResolvesToUserGuid()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();
        var userId = Guid.NewGuid();
        _userManager.Setup(m => m.GetUserById(17L)).Returns(new User { Id = userId, InternalId = 17 });

        RaiseActivity(new ActivityLogEntry { Type = "UserDownloadingContent", UserId = "17" });

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal(userId.ToString("N"), evt!.UserId);

        entryPoint.Dispose();
    }

    [Fact]
    public void ActivityEntryCreated_UnknownNumericUserId_OmitsUserId()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();

        RaiseActivity(new ActivityLogEntry { Type = "UserDownloadingContent", UserId = "404" });

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Null(evt!.UserId);
        _logger.Verify(l => l.Debug(It.IsAny<string>(), It.IsAny<object[]>()), Times.Once);

        entryPoint.Dispose();
    }

    [Fact]
    public void ActivityEntryCreated_ServerNameContainsWith_ParsesAppAndDevice()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();

        RaiseActivity(new ActivityLogEntry
        {
            Type = "UserDownloadingContent",
            Name = "alice is Downloading Heat",
            ShortOverview = "From Home with Pool with Emby Web on Firefox",
        });

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("Emby Web", evt!.App);
        Assert.Equal("Firefox", evt.Device);

        entryPoint.Dispose();
    }

    [Fact]
    public void AuthenticationSucceeded_BroadcastsUserLogin()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var userId = Guid.NewGuid().ToString("N");
        var reader = Subscribe();

        _sessionManager.Raise(
            m => m.AuthenticationSucceeded += null,
            _sessionManager.Object,
            new GenericEventArgs<AuthenticationResult>(new AuthenticationResult
            {
                User = new UserDto { Id = userId, Name = "alice" },
                SessionInfo = new SessionInfo
                {
                    Id = "session1",
                    Client = "Emby Web",
                    DeviceName = "Firefox",
                    DeviceId = "device1",
                    RemoteEndPoint = IPAddress.Parse("203.0.113.7"),
                },
            }));

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("user.login", evt!.EventType);
        Assert.Equal(userId, evt.UserId);
        Assert.Equal("alice", evt.Username);
        Assert.Equal("session1", evt.SessionId);
        Assert.Equal("Emby Web", evt.App);
        Assert.Equal("Firefox", evt.Device);
        Assert.Equal("device1", evt.DeviceId);
        Assert.Equal("203.0.113.7", evt.IpAddress);

        entryPoint.Dispose();
    }

    [Fact]
    public void AuthenticationFailed_BroadcastsUserLoginFailedWithoutPassword()
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var reader = Subscribe();

        _sessionManager.Raise(
            m => m.AuthenticationFailed += null,
            _sessionManager.Object,
            new GenericEventArgs<AuthenticationRequest>(new AuthenticationRequest
            {
                Username = "alice",
                Password = "hunter2",
                App = "Emby Web",
                DeviceName = "Firefox",
                DeviceId = "device1",
                RemoteAddress = IPAddress.Parse("203.0.113.7"),
            }));

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal("user.login.failed", evt!.EventType);
        Assert.Null(evt.UserId);
        Assert.Equal("alice", evt.Username);
        Assert.Equal("Emby Web", evt.App);
        Assert.Equal("Firefox", evt.Device);
        Assert.Equal("device1", evt.DeviceId);
        Assert.Equal("203.0.113.7", evt.IpAddress);
        Assert.DoesNotContain("hunter2", JsonSerializer.Serialize(evt));

        entryPoint.Dispose();
    }

    [Fact]
    public void UserCreated_BroadcastsUserCreated() =>
        AssertUserEvent(m => m.UserCreated += null, "user.created");

    [Fact]
    public void UserUpdated_BroadcastsUserUpdated() =>
        AssertUserEvent(m => m.UserUpdated += null, "user.updated");

    [Fact]
    public void UserPolicyUpdated_BroadcastsUserUpdated() =>
        AssertUserEvent(m => m.UserPolicyUpdated += null, "user.updated");

    [Fact]
    public void UserDeleted_BroadcastsUserDeleted() =>
        AssertUserEvent(m => m.UserDeleted += null, "user.deleted");

    private void AssertUserEvent(Action<IUserManager> serverEvent, string eventType)
    {
        var entryPoint = CreateEntryPoint();
        entryPoint.Run();
        var user = new User { Id = Guid.NewGuid(), Name = "alice" };
        var reader = Subscribe();

        _userManager.Raise(serverEvent, _userManager.Object, new GenericEventArgs<User>(user));

        var evt = ReadSingle(reader);
        Assert.NotNull(evt);
        Assert.Equal(eventType, evt!.EventType);
        Assert.Equal(user.Id.ToString("N"), evt.UserId);
        Assert.Equal("alice", evt.Username);

        entryPoint.Dispose();
    }

    private void RaiseActivity(ActivityLogEntry entry) =>
        _activityManager.Raise(
            m => m.EntryCreated += null,
            _activityManager.Object,
            new GenericEventArgs<ActivityLogEntry>(entry));

    private static ItemChangeEventArgs CreateItemChangeArgs(long internalId, long parentInternalId)
    {
        var item = new Audio { Id = Guid.NewGuid(), InternalId = internalId };
        var parent = new Audio { Id = Guid.NewGuid(), InternalId = parentInternalId };
        return new ItemChangeEventArgs(Mock.Of<ILibraryManager>()) { Item = item, Parent = parent };
    }

    private sealed class ThrowingItem : Audio
    {
        public override string GetClientTypeName() => throw new InvalidOperationException("boom");
    }

    private ChannelReader<SseEvent> Subscribe()
    {
        var broadcaster = SseEntryPoint.Broadcaster!;
        var (_, reader) = broadcaster.Subscribe();
        return reader;
    }

    // Broadcast writes synchronously to the channel, so TryRead succeeds immediately after the event is raised.
    private static SseEvent? ReadSingle(ChannelReader<SseEvent> reader)
    {
        return reader.TryRead(out var evt) ? evt : null;
    }

    private static PlaybackProgressEventArgs CreatePlaybackProgressArgs(
        Guid userId, Guid itemId, string sessionId, bool isPaused, long positionTicks, bool includeUser = true)
    {
        var item = new Audio { Id = itemId };
        var session = new SessionInfo { Id = sessionId };

        var args = new PlaybackProgressEventArgs
        {
            Item = item,
            Session = session,
            PlaybackPositionTicks = positionTicks,
            IsPaused = isPaused
        };

        if (includeUser)
        {
            var user = new User { Id = userId };
            args.Users = new List<User> { user };
        }
        else
        {
            args.Users = new List<User>();
        }

        return args;
    }

    private static PlaybackStopEventArgs CreatePlaybackStopArgs(
        Guid userId, Guid itemId, string sessionId, bool playedToCompletion)
    {
        var item = new Audio { Id = itemId };
        var session = new SessionInfo { Id = sessionId };
        var user = new User { Id = userId };

        return new PlaybackStopEventArgs
        {
            Item = item,
            Session = session,
            Users = new List<User> { user },
            PlaybackPositionTicks = 0,
            PlayedToCompletion = playedToCompletion
        };
    }
}
