# SharedKernel: LiveUpdates

**Decides:** how live changes (such as ranked counts while voting is open) reach open pages.

**Who chooses:** the deployment; one strategy today.

**Interface:** `ILiveUpdates` (SharedKernel).

| Strategy | How it works |
| --- | --- |
| [SignalR](SignalR/README.md) | A SignalR hub at `/hubs/votes` for browsers, and in-process watchers for server-rendered pages. |
