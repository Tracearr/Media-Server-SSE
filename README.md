# Tracearr SSE

Jellyfin and Emby plugins that add a Server-Sent Events (SSE) endpoint for real-time playback, session, library, scheduled task, and server stat events. One authenticated HTTP connection, events the moment they happen. Built for [Tracearr](https://github.com/connorgallopo/Tracearr). Works with anything that consumes SSE.

![curl connected to the Jellyfin SSE endpoint, streaming playback, session, library, and server stat events](assets/sse-terminal.png)

## Why

Neither Jellyfin nor Emby lets an outside app subscribe to playback events over a persistent HTTP connection. The webhook plugins push to external URLs, so your client has to run a reachable HTTP server of its own to listen. On Emby, webhooks also require a Premiere subscription. Jellyfin's WebSocket withholds session data from API-key clients ([jellyfin#13479](https://github.com/jellyfin/jellyfin/issues/13479)). That leaves polling `/Sessions`, which finds a session only after the fact.

This plugin gives you a standard SSE endpoint on the server itself. Events fire when playback starts, stops, pauses, progresses, when sessions connect or disconnect, when items are added to or removed from a library, when a user downloads an item, when users log in or accounts change, when scheduled tasks run, and with server CPU/RAM utilization every 6 seconds. Pause is a first-class event, library items arrive one event per item, and no subscription is involved.

The [plugin docs](https://docs.tracearr.com/sse-plugin) cover [installation](https://docs.tracearr.com/sse-plugin/installation), the full [event reference](https://docs.tracearr.com/sse-plugin/events), [client examples](https://docs.tracearr.com/sse-plugin/consuming) in curl, JavaScript, and Python, [troubleshooting](https://docs.tracearr.com/sse-plugin/troubleshooting), and an honest [comparison with the webhook plugin, the WebSocket, and polling](https://docs.tracearr.com/sse-plugin/comparison).

## Install

### Jellyfin

Requires Jellyfin 12.0 or newer. Jellyfin 12 moved the server to .NET 10 and changed plugin interfaces, so builds for 10.11 do not load on it. The last release for 10.11 is 0.4.1.

1. Open Jellyfin → **Dashboard → Plugins → Repositories**.
2. Add a repository:
   - **Name:** `Tracearr`
   - **URL:** `https://raw.githubusercontent.com/Tracearr/Media-Server-SSE/main/manifest.json`
3. Open the **Catalog**, find **Tracearr SSE**, install.
4. Restart Jellyfin.

Manual install (if you don't want to add the repository): download `Tracearr.Sse.Jellyfin_<version>.zip` from [Releases](https://github.com/Tracearr/Media-Server-SSE/releases), extract `Jellyfin.Plugin.Sse.dll` and `MediaServer.Sse.Core.dll` into your Jellyfin data directory at `plugins/Tracearr SSE/`. Restart.

### Emby

Requires Emby 4.9 or newer. No Emby Premiere needed.

1. Open the Emby dashboard → **Plugins → Catalog**.
2. Find **Tracearr SSE** under **Notifications**, install.
3. Restart Emby.

![Tracearr SSE in the Notifications row of the Emby plugin catalog](assets/emby-catalog.png)

Updates come through the catalog like any other Emby plugin.

Manual install: download `Tracearr.Sse.Emby_<version>.zip` from [Releases](https://github.com/Tracearr/Media-Server-SSE/releases), extract `Emby.Plugin.Sse.dll` into Emby's `programdata/plugins/` directory, restart. If you installed this way before the catalog listing and a catalog update fails with `Access to the path '.../plugins/Emby.Plugin.Sse.dll' is denied`, the DLL is owned by a different user than the one Emby runs as (common when it was copied in as root). Delete the DLL, restart Emby, and install from the catalog.

## Usage

Connect to the SSE endpoint with any client that can set custom headers.

Jellyfin:
```bash
curl -N -H 'Authorization: MediaBrowser Token="YOUR_API_KEY"' \
  http://your-jellyfin:8096/api/sse/events
```

Emby:
```bash
curl -N -H 'X-Emby-Token: YOUR_API_KEY' \
  http://your-emby:8096/emby/sse/events
```

The plugin answers immediately with a `hello` event carrying its version, so you know the connection reached it. Jellyfin also accepts the token as `X-Emby-Token`, `X-MediaBrowser-Token`, or an `api_key` query parameter. The query form is what makes browser `EventSource` work, at the cost of the token appearing in access logs.

## Events

| Event | Fields | When |
|---|---|---|
| `hello` | version, server | Sent once on connect; `server` is `jellyfin` or `emby` |
| `playing` | sessionId, itemId, userId, state, positionTicks | Playback started |
| `progress` | sessionId, itemId, userId, state, positionTicks | Playback position update |
| `paused` | sessionId, itemId, userId, state, positionTicks | Playback paused |
| `stopped` | sessionId, itemId, userId, state, positionTicks, playedToCompletion | Playback stopped |
| `session.start` | sessionId, userId | Device session connected |
| `session.end` | sessionId, userId | Device session disconnected |
| `user.login` | userId, username, sessionId, app, device, deviceId, ipAddress | A user logged in |
| `user.login.failed` | username, app, device, deviceId, ipAddress | A login was rejected; `username` is what was typed |
| `user.created` | userId, username | User account added |
| `user.updated` | userId, username | User renamed or their permissions changed |
| `user.deleted` | userId, username | User account removed |
| `library.item.added` | itemId, itemType, parentId | Item finished being added to a library |
| `library.item.removed` | itemId, itemType, parentId | Item removed from a library |
| `library.item.downloaded` | userId, itemId, itemName, app, device | A user downloaded an item; `itemId` is absent on Emby |
| `download.transcoded` | phase, userId, deviceId, itemId, bitrate, width, height, videoCodec, audioCodec, container, bytesTranscoded, completionPercentage | Jellyfin only. A device pulled a transcode without playing it for 20 seconds (`phase: started`), then stopped (`phase: ended`) |
| `task.started` | taskId, taskName, taskCategory | Scheduled task began running |
| `task.progress` | taskId, taskName, progress | Task progress (throttled to 1% or 2s per task) |
| `task.completed` | taskId, taskName, state | Task finished; state is the completion status |
| `server.stats` | at, hostCpuUtilization, processCpuUtilization, hostMemoryUtilization, processMemoryUtilization | CPU/RAM sample every 6 seconds while a client is connected |
| `ping` | (empty) | Keepalive every 30 seconds |

### Wire format

```
event: hello
data: {"version":"0.4.0.0","server":"jellyfin"}

event: playing
data: {"sessionId":"abc123","itemId":"def456","userId":"user1","state":"playing","positionTicks":0}

event: stopped
data: {"sessionId":"abc123","itemId":"def456","userId":"user1","state":"stopped","positionTicks":50000000,"playedToCompletion":true}

event: library.item.added
data: {"itemId":"def456","itemType":"Movie","parentId":"lib789"}

event: task.progress
data: {"taskId":"7738148ffcd07979c7ceb148e06b3aed","taskName":"Scan Media Library","progress":42.5}

event: server.stats
data: {"at":1786151199,"hostCpuUtilization":3.257,"processCpuUtilization":0.622,"hostMemoryUtilization":30.042,"processMemoryUtilization":0.548}

event: ping
data: {}
```

`sessionId` is the device session ID (matches what Jellyfin/Emby return from `/Sessions`), not the per-playback `PlaySessionId`. Events broadcast to all connected clients; there's no per-connection filtering. Null fields are omitted.

### Behavior notes

- Bounded channel per subscriber (capacity 512). A client that falls behind is disconnected so it can reconnect and resync via `/Sessions`.
- `server.stats` host values read `/proc` and are omitted on non-Linux hosts; inside a container `/proc` reports the host machine. Sampling runs every 6 seconds but only broadcasts while at least one client is connected.
- Progress events pass through at whatever rate the media server reports them (typically every 5–10 seconds). No server-side throttling.
- Theme music and local trailer playback events are filtered out.
- Library events fire once per changed item, no batching. Theme media and virtual/placeholder items (e.g. missing episodes) are filtered out, same as playback events. `parentId` is the item's immediate parent (a season for an episode, a library folder for a top-level series or movie), not necessarily the library root.
- Emby also raises events for container folders (a new movie's directory arrives as `itemType: "Folder"` alongside the movie), and deleting a directory fires a removed event for the folder only, not each child. Jellyfin reports each media item individually in both directions. Don't assume added/removed pairs match one-to-one on Emby; treat removals as a cue to re-query.
- Library event ids match what each server's REST API reports: the 32-character GUID form on Jellyfin, the numeric internal id on Emby. Emby playback events keep the GUID `itemId` they have always had.
- `user.login` fires when someone signs in, not when an app reuses a saved token. `ipAddress` is the address the server recorded, so behind a reverse proxy it depends on the server's known-proxies setting.
- `user.login.failed` covers wrong passwords on both servers. An unknown username is reported by Emby but not by Jellyfin, and neither reports a disabled account trying to log in. Passwords are never sent, but people do sometimes type one into the username box, so treat `username` as sensitive.
- `user.updated` can repeat and doesn't say what changed, so use it as a cue to re-read the user. Emby also raises it on every login, on password changes, and twice for a rename. Jellyfin 12.0 raises it only for renames; permission changes, including disabling a user, need 12.1 or later.
- `library.item.downloaded` comes from the server's activity log entry for `GET /Items/{id}/Download`. `itemName` is that entry's name as the server wrote it ("alice is downloading Heat"); `app` and `device` are parsed from its overview and omitted when the format doesn't match. `userId` is the 32-character GUID on both servers, the same id playback events carry; Emby's entry has the numeric internal id, which the plugin resolves to the user, and `userId` is omitted if no user matches.
- `download.transcoded` covers Jellyfin clients that download at reduced quality: they pull a transcode through the stream endpoint, which writes no activity entry. Sessions are checked every 5 seconds. `itemId` and `bytesTranscoded` come from Jellyfin's internal transcoding job list and are omitted if a future Jellyfin release changes it.

## Verifying releases

Each release has SHA-256 checksums and a build attestation.

```bash
# Plain checksum verification
sha256sum -c SHA256SUMS

# Build attestation (proves the zip came from this repo's CI)
gh attestation verify Tracearr.Sse.Jellyfin_0.1.0.zip --owner Tracearr
```

## Build from source

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/Tracearr/Media-Server-SSE.git
cd Media-Server-SSE

# Jellyfin
dotnet publish Jellyfin.Plugin.Sse --configuration Release --output bin/jellyfin

# Emby
dotnet publish Emby.Plugin.Sse --configuration Release --output bin/emby
```

Run tests:
```bash
dotnet test
```

## Architecture

Three projects, two distribution shapes:

- `MediaServer.Sse.Core`: platform-agnostic event model and broadcaster. Uses `System.Threading.Channels` for fan-out.
- `Jellyfin.Plugin.Sse`: five `IEventConsumer<T>` implementations for playback/session events, five hosted services (library events via `ILibraryManager`, download events via `IActivityManager`, converted downloads from session polling, scheduled task events, server stats sampling), and an ASP.NET Core controller for the SSE endpoint. Ships as `Jellyfin.Plugin.Sse.dll` + `MediaServer.Sse.Core.dll`.
- `Emby.Plugin.Sse`: single `IServerEntryPoint` that subscribes to `ISessionManager`, `ILibraryManager`, `IActivityManager`, and `ITaskManager` events + an `IService` + `IAsyncStreamWriter` endpoint. Ships as a single `Emby.Plugin.Sse.dll`; Core sources are inlined at compile time because Emby's plugin loader only resolves a single DLL per plugin.

## License

[GPL-3.0-or-later](LICENSE)
