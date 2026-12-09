# src

The app's code, one folder per capability. Folders use the club's words; every project starts with
`GameKnights` and matches its folder path (docs/design.md, Project layout).

## Capabilities

- [People](People/README.md): who someone is: person, profile and sign-in identities.
- [Membership](Membership/README.md): the club, its settings and look, members and roles, the club link.
- [Library](Library/README.md): games (the cache of BGG data) and, later, collections; Games lives here for now.
- [GameNights](GameNights/README.md): game nights, registrations and the reserve list.
- [Selection](Selection/README.md): phases, the host call, nominations and ballots. It scores nothing.
- [Seating](Seating/README.md): table building (the games that run and who sits where), placement rules (who may or should sit where), the draft plan and the published tables.
- [Notifications](Notifications/README.md): messages to members through their chosen channels.
- [SharedKernel](SharedKernel/README.md): ids, results, domain events, the outbox and the live-updates port.
- [Hosts](Hosts/README.md): the API, the screens, the workers and the one deployable that runs them.

Each capability folder holds `GameKnights.<Capability>` (Domain/, Application/, Data/ and Api/),
`GameKnights.<Capability>.Contracts` (requests, responses, events, queries and extension point interfaces) and,
when it has screens, `GameKnights.<Capability>.Razor`. Each extension point is a subfolder, `<ExtensionPoint>/<Strategy>/`, with one
folder per strategy. The root [README](../README.md#extension-points-and-strategies) lists every extension point and strategy.

Extension points with strategies today: [People/SignIn](People/SignIn/README.md), [Library/Reference](Library/Reference/README.md), [GameNights/Links](GameNights/Links/README.md), [Selection/Modes](Selection/Modes/README.md), [Selection/HostSelection](Selection/HostSelection/README.md), [Selection/GameOffering](Selection/GameOffering/README.md), [Selection/ParticipantChoice](Selection/ParticipantChoice/README.md), [Seating/Analyses](Seating/Analyses/README.md) (none built), [Notifications/Channels](Notifications/Channels/README.md), [SharedKernel/LiveUpdates](SharedKernel/LiveUpdates/README.md).

Table building (Seating) is being reworked (tasks T130 to T145 in specs/001-first-slice/tasks.md). Until then the code is in older folders that will move to `Seating/TableBuilding/{ByHand,Borda,Stv,PlayersClaimSeats}`: [Selection/VoteScoring](Selection/VoteScoring/README.md), [Seating/Approaches](Seating/Approaches/README.md) and [Seating/Allocators](Seating/Allocators/README.md).

Placement rules (Seating) are specified but not built (tasks T157 to T164 in specs/001-first-slice/tasks.md): rules about where a person may or should sit, chosen by the organiser and applied on top of whichever table building strategy runs. They will follow the same pattern, one folder per rule in `Seating/PlacementRules/<Name>/`: `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (task T171) first, then `Fairness`. No folder exists yet.

## How a request flows

1. A person opens a page. `GameKnights.Web` routes it to a page in one of the `.Razor` projects.
2. The page calls `IClubApi` (`GameKnights.Api.Client`), which sends an HTTP request to the API,
   carrying the signed-in member in a short-lived `club` cookie, or nothing on the club link.
3. `GameKnights.Api` checks sign-in, then either a capability's own endpoint (its `Api/` folder,
   mapped by `Map<Capability>Api`) or a screen composed across capabilities (`Screens/`) handles it.
4. The endpoint calls the capability's use cases and queries through its Contracts; each use case
   commits to its own module's database context with its outbox.
5. The result returns as JSON, or as RFC 9457 problem details with a `code`, which the client turns
   into an `ApiResult`. Domain events go out through the outbox to other capabilities; live counts
   reach open pages through the SharedKernel's live-updates port.
