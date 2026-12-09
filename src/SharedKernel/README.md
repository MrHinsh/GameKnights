# SharedKernel

What every capability shares: ids, `Result` and refusals, `ApiResult` and its HTTP mapping (Api/),
the current member port, domain events and the outbox, and the live-updates port.

## Slots

| Slot | What it decides |
| --- | --- |
| [LiveUpdates](LiveUpdates/README.md) | How live changes reach open pages |
