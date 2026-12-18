# LiveUpdates

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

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
