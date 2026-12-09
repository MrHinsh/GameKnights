# SharedKernel

## Why it exists

Some things every capability needs in the same form: ids, results and refusals, domain events and live updates. SharedKernel holds them once.

## What it owns

Ids, `Result` and refusals, `ApiResult` and its HTTP mapping, the current member port, domain events and the outbox, and the live-updates port.

## Extension points

- [LiveUpdates](LiveUpdates/README.md): how live changes reach open pages.

## Shared screens

None.
