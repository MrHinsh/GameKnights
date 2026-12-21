# SharedKernel

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Some things every capability needs in the same form: ids, results and refusals, domain events and live updates. SharedKernel holds them once.

## What it owns

Ids, `Result` and refusals, `ApiResult` and its HTTP mapping, the current member port, domain events and the outbox, the live-updates port, and `IUpgradeStep` (`Application/`): a capability's fill of values its older data lacks, which the host runs once per start after the database is made and before seeding; a step fills only empty values, so running it again changes nothing. `IMessagesPeople` (`Events/`) marks a handler whose effect leaves the app (email, push, posts): a restore records each such handler as having handled the backup's pending events, and leaves them pending for every other handler (#120).

## Extension points

- [LiveUpdates](LiveUpdates/README.md): how live changes reach open pages.

## Shared screens

None.
