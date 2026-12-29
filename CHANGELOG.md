# Changelog

All notable changes to this project are documented here. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.7.0] - 2026-12-29

### Added

- `user.login` and `user.login.failed` events on Jellyfin and Emby. Payloads carry `username`, `app`, `device`, `deviceId`, and `ipAddress`; `user.login` adds `userId` and `sessionId`. Jellyfin does not report failed logins for usernames that don't exist.
- `user.created`, `user.updated`, and `user.deleted` events on Jellyfin and Emby with `userId` and `username`. `user.updated` can repeat for one change, and on Emby it also fires on each login. Jellyfin 12.0 reports renames only; permission changes need 12.1 or later.

### Fixed

- An open events stream held up server shutdown for 30 seconds on Jellyfin and Emby. `docker stop` gave up waiting and killed the server before it finished, and dashboard restarts took 30 seconds longer. The plugin now ends its streams as soon as the server starts to stop ([#8](https://github.com/Tracearr/Media-Server-SSE/issues/8)).

## [0.6.1] - 2026-11-02

### Fixed

- Emby plugin failed to start on Emby's macOS builds with `Could not load file or assembly 'System.Threading.Channels, Version=8.0.0.0'`, and `/emby/sse/events` returned 500. Those builds run on .NET 6 and bundle Channels 6.0; the plugin now references 6.0 ([#5](https://github.com/Tracearr/Media-Server-SSE/issues/5)).

## [0.6.0] - 2026-10-20

### Added

- `library.item.downloaded` event on Jellyfin and Emby when a user downloads an item, from the server's activity log. Payload carries `userId`, `itemId` (absent on Emby, whose entry has none), `itemName` (the activity entry's name), and `app` and `device` parsed from the entry's overview.
- On Emby, the activity entry names the user by numeric internal id, so `library.item.downloaded` looks the user up and sends the same 32-character GUID that playback events carry. `userId` is omitted when no user matches.
- `download.transcoded` event on Jellyfin for clients that download at reduced quality through the stream endpoint, which logs no activity. A device session that transcodes without reporting playback for 20 seconds emits `phase: "started"`, and `phase: "ended"` when the transcode goes away. Payload carries `userId`, `deviceId`, `itemId`, `bitrate`, `width`, `height`, `videoCodec`, `audioCodec`, `container`, `bytesTranscoded`, and `completionPercentage`. `itemId` and `bytesTranscoded` are read from Jellyfin's internal transcoding job list and are omitted if that read fails.

## [0.5.1] - 2026-10-11

### Security

- The events endpoint now requires an administrator or an API key on both Jellyfin and Emby.

## [0.5.0] - 2026-09-08

### Changed

- Jellyfin builds now target .NET 10 against the Jellyfin 12.0 plugin ABI. Jellyfin 12 moved the server to .NET 10 and changed several plugin interfaces, so a 10.11 build does not load on it. Catalog entries carry `targetAbi` 12.0.0.0, which hides them from 10.11 servers; 0.4.1 stays the last release for 10.11.
- Emby is unaffected. `Emby.Plugin.Sse` is still netstandard2.0 and still targets Emby 4.9+.

## [0.4.1] - 2026-08-08

### Changed

- Emby dashboard thumbnail is the 16:9 catalog tile instead of the square Tracearr logo.
- Catalog art replaced: a 1920x1080 tile shared by the Jellyfin catalog and the Emby thumb, and an Emby terminal preview showing the wire format. The old images were Tracearr app placeholders.
- Both catalog manifests describe the full event set and carry per-version release notes; new releases pull them from this changelog.

## [0.4.0] - 2026-08-07

### Added

- `server.stats` event broadcast every 6 seconds while at least one client is connected, carrying `at` (unix seconds), `hostCpuUtilization`, `processCpuUtilization`, `hostMemoryUtilization`, and `processMemoryUtilization`. Host values read `/proc` and are omitted off Linux; inside a container `/proc` reports the host, matching what Plex's statistics endpoints show. The 6-second cadence matches Plex's resolution so dashboards can chart all server types together.
- `task.started`, `task.progress`, and `task.completed` events from the server's scheduled task manager. Payloads carry `taskId`, `taskName`, and `taskCategory` on start, `progress` (0-100) during execution, and `state` (the completion status) on finish. Progress is throttled to one event per task per percent moved or per 2 seconds, whichever comes first.

## [0.3.0] - 2026-08-04

### Added

- `library.item.added` and `library.item.removed` events, fired when an item finishes being added to or is removed from a library. Payload carries `itemId`, `itemType`, and `parentId` (the immediate parent container, e.g. a season or library folder). Ids match the server's REST API: GUID form on Jellyfin, numeric internal id on Emby. Theme media and virtual/placeholder items are filtered out, same as playback events.

## [0.2.0] - 2026-07-09

### Added

- `hello` event sent as the first frame on every SSE connection, carrying the plugin version and server type. Tracearr uses it to show the installed version and nudge when a newer release exists.

### Changed

- A subscriber whose event buffer fills up is now disconnected so it can reconnect and resync. Previously overflow events were dropped silently while the connection stayed open.
- Per-subscriber event buffer raised from 100 to 512.
- Local dev builds report version 0.0.0.0 so they always read as older than any release.

### Fixed

- Released builds now advertise their real version. The assembly version derives from the release tag instead of a pinned default.
- A client that disconnects during the hello write no longer leaks its subscription (Jellyfin).

## [0.1.0] - 2026-05-07

### Added

- Initial release of Jellyfin and Emby SSE plugins.
- Self-hosted Jellyfin manifest at `manifest.json` for the plugin catalog UI.
- Manual-install zip for Emby (Emby has no user-pasteable catalog URL).
- Six event types: `playing`, `progress`, `paused`, `stopped`, `session.start`, `session.end`, plus `ping` keepalive every 30 seconds.
- Bounded per-subscriber channels (capacity 100); overflow drops silently.
