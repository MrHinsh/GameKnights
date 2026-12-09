# src

The app's code, one folder per capability. Folders use the club's words; every project starts with
`GameKnights` and matches its folder path (docs/design.md, Project layout).

## Capabilities

- [People](People/README.md): who someone is: person, profile and sign-in identities.
- [Membership](Membership/README.md): the club, its settings and look, members and roles, invites.
- [Library](Library/README.md): games (the cache of BGG data) and, later, collections; Games lives here for now.
- [GameNights](GameNights/README.md): game nights, registrations, the reserve list and the open link.
- [Selection](Selection/README.md): phases, the host call, nominations, votes and scoring.
- [Seating](Seating/README.md): tables, seats, the draft plan and the published tables.
- [Notifications](Notifications/README.md): messages to members through their chosen channels.
- [SharedKernel](SharedKernel/README.md): ids, results, domain events, the outbox and the live-updates port.
- [Hosts](Hosts/README.md): the API, the screens, the workers and the one deployable that runs them.

Each capability folder holds `GameKnights.<Capability>` (Domain/, Application/, Data/ and Api/),
`GameKnights.<Capability>.Contracts` (requests, responses, events, queries and slot interfaces) and,
when it has screens, `GameKnights.<Capability>.Razor`. Slots are subfolders, `<Slot>/<Name>/`, one
folder per option. The root [README](../README.md#extensions) explains the extension model and links every slot and option README.

Slots with options today: [People/SignIn](People/SignIn/README.md), [Library/Reference](Library/Reference/README.md), [GameNights/Links](GameNights/Links/README.md), [Selection/Modes](Selection/Modes/README.md), [Selection/HostSelection](Selection/HostSelection/README.md), [Selection/GameOffering](Selection/GameOffering/README.md), [Selection/ParticipantChoice](Selection/ParticipantChoice/README.md), [Selection/VoteScoring](Selection/VoteScoring/README.md), [Seating/Approaches](Seating/Approaches/README.md), [Seating/Allocators](Seating/Allocators/README.md), [Seating/Analyses](Seating/Analyses/README.md) (none built), [Notifications/Channels](Notifications/Channels/README.md), [SharedKernel/LiveUpdates](SharedKernel/LiveUpdates/README.md).

## How a request flows

1. A person opens a page. `GameKnights.Web` routes it to a page in one of the `.Razor` projects.
2. The page calls `IClubApi` (`GameKnights.Api.Client`), which sends an HTTP request to the API,
   carrying the signed-in member in a short-lived `club` cookie, or nothing on the open link.
3. `GameKnights.Api` checks sign-in, then either a capability's own endpoint (its `Api/` folder,
   mapped by `Map<Capability>Api`) or a screen composed across capabilities (`Screens/`) handles it.
4. The endpoint calls the capability's use cases and queries through its Contracts; each use case
   commits to its own module's database context with its outbox.
5. The result returns as JSON, or as RFC 9457 problem details with a `code`, which the client turns
   into an `ApiResult`. Domain events go out through the outbox to other capabilities; live counts
   reach open pages through the SharedKernel's live-updates port.
