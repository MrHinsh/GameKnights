# LiveUpdates

## Why it exists

Pages should show changes, such as vote counts, as they happen. How those changes reach the browser is a technical choice the deployment makes.

## What choosing it decides

How live changes reach open pages. The deployment chooses; there is one strategy today.

## How the choices differ

Only one strategy exists, so there is nothing to compare yet.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [SignalR](SignalR/README.md) | A SignalR hub at `/hubs/votes` for browsers, and watchers for pages drawn on the server. | Built |
