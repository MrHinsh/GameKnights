# SharedKernel.LiveUpdates: SignalR

## How it works

Publishes each live change to a SignalR hub at `/hubs/votes`, filtered by topic, and to in-process watchers, which server-rendered pages use.

## Settings

None.

## Front ends

The game night page watches ranked counts through `IClubApi.WatchRankedCounts`.
