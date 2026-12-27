# src

> **If you are editing a design, you MUST read [the design canvas rules](../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

The amended baseline preserves one owner per fact and screen/API/MCP parity. Remaining work includes owning transactions/events, frozen mode/policy settings and order, multi-browser notifications, complete portable data versus full recovery and prefer-four soft policy. No new product code is delivered by the documentation reconciliation.

[Approved decisions](../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

The app's code, one folder per capability. Folders use the club's words; every project starts with
`GameKnights` and matches its folder path (docs/archive/design.md, Project layout).

## Capabilities

The [current Slice 1 baseline](../docs/archive/001-first-slice/reconciliation.md) distinguishes approved
behaviour from implementation status and lists decisions still needed.

- [People](People/README.md): who someone is: person, profile and sign-in identities.
- [Membership](Membership/README.md): the club, its settings and look, members and roles, the club link, and the audit trail organisers read (`/organiser/audit`).
- [Library](Library/README.md): games (the cache of BGG data) and, later, collections; Games lives here for now.
- [GameNights](GameNights/README.md): series, one-off nights, game nights and their registrations, the phase schedule and the waiting list of a full night.
- [Selection](Selection/README.md): phases, the host call, nominations and ballots. It scores nothing.
- [Seating](Seating/README.md): table building (the games that run and who sits where), placement rules (who may or should sit where), the draft plan and the published tables. A night's registrations and tables can be exported as CSV or printed, so it can run on paper (the registrations export is GameNights', the tables export and print view are Seating's).
- [Notifications](Notifications/README.md): messages to members through their chosen channels.
- [Stats](Stats/README.md): the club's stats and each member's own (`/stats`), stored and recomputed in the background when tables are published, a night imported or cancelled, or people merged.
- [SharedKernel](SharedKernel/README.md): ids, results, domain events, the outbox and the live-updates port.
- [Hosts](Hosts/README.md): the API, the screens, the MCP server, the workers and the one deployable that runs them.

Each capability folder holds `GameKnights.<Capability>` (Domain/, Application/, Data/ and Api/),
`GameKnights.<Capability>.Contracts` (requests, responses, events, queries and extension point interfaces) and,
when it has screens, `GameKnights.<Capability>.Razor`, and its MCP tools in `GameKnights.<Capability>.Mcp`. Each extension point is a subfolder, `<ExtensionPoint>/<Strategy>/`, with one
folder per strategy. The root [README](../README.md#extension-points-and-strategies) lists every extension point and strategy.
A strategy with screens of its own has its own `.Razor` project in its folder, referenced only by `GameKnights.Web`; for example `Selection/Modes/Democracy/GameKnights.Selection.Modes.Democracy.Razor` holds Sheet view (#113).

Extension points with strategies today: [People/SignIn](People/SignIn/README.md), [Library/Reference](Library/Reference/README.md), [GameNights/Links](GameNights/Links/README.md), [Selection/Modes](Selection/Modes/README.md), [Selection/HostSelection](Selection/HostSelection/README.md), [Selection/GameOffering](Selection/GameOffering/README.md), [Selection/ParticipantChoice](Selection/ParticipantChoice/README.md), [Seating/TableBuilding](Seating/TableBuilding/README.md) (By hand, Borda and STV), [Seating/PlacementRules](Seating/PlacementRules/README.md) (Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables, Players who need a teach at teaching tables; the last two are built today; #137 removes them), [Seating/Analyses](Seating/Analyses/README.md) (Demand vs seats, Forecast tables; API and MCP only, the screen waits for its board), [Notifications/Channels](Notifications/Channels/README.md), [SharedKernel/LiveUpdates](SharedKernel/LiveUpdates/README.md).

Table building (Seating) is being reworked (tasks T130 to T146 in docs/archive/001-first-slice/tasks.md). `Seating/TableBuilding/{ByHand,Borda,Stv}` are built and are what the Build tables screen runs; `PlayersClaimSeats` is not built. Selection's old vote scoring (Borda and STV) and its `ChosenGame` table are removed (T135). Seating by hand and publishing are part of the Seating core; the older Approaches and Allocators slots are removed. A night runs from what it opened with (#55): its strategy (else By hand, never the club's live default), its frozen policy list, and, for each kept draft, the rule data it was built with. Capabilities fill what older data lacks through upgrade steps (`IUpgradeStep`, SharedKernel) that the host runs at start, before seeding.

Placement rules (Seating) are built (21c2ecc; tasks T157 to T164 and T171 in docs/archive/001-first-slice/tasks.md say what remains): rules about where a person may or should sit, chosen by the organiser and applied on top of whichever table building strategy runs. They follow the same pattern, one folder per rule in `Seating/PlacementRules/<Name>/`: `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (task T171; both built today, #137 removes them) first, then `Fairness`. `Fairness` is not built; the others are. Decided 2026-12-10: placement rules are renamed Policies, grouped by feature on one page, with Club policies and Night and series policies (task T222).

## How a request flows

1. A person opens a page. `GameKnights.Web` routes it to a page in one of the `.Razor` projects. (An AI\r
   assistant calls a tool at `/mcp` instead; `GameKnights.Mcp` routes it to a tool in one of the `.Mcp` projects.)
2. The page calls `IClubApi` (`GameKnights.Api.Client`), which sends an HTTP request to the API,
   carrying the signed-in member in a short-lived `club` cookie, or nothing on the club link.
3. `GameKnights.Api` checks sign-in, then either a capability's own endpoint (its `Api/` folder,
   mapped by `Map<Capability>Api`) or a screen composed across capabilities (`Screens/`) handles it.
4. The endpoint calls the capability's use cases and queries through its Contracts; each use case
   commits to its own module's database context with its outbox.
5. The result returns as JSON, or as RFC 9457 problem details with a `code`, which the client turns
   into an `ApiResult`. Domain events go out through the outbox to other capabilities; live counts
   reach open pages through the SharedKernel's live-updates port. What a page may read, and when it reads again, is in
   [How pages load](../docs/specs/architecture.md#how-pages-load) (#45, not built yet).

## A vertical slice: API + MCP/Web

No work is done, and no screen added, without parity: every journey moment is an API operation,
served by the screens and, for anyone with an account, by the MCP server. To add one:

1. **API**: the operation in `IClubApi` (`Hosts/GameKnights.Api.Client`) and its endpoint in
   `GameKnights.Api` (or the capability's `Api/` folder).
2. **Web**: the page or area in the capability's (or strategy's) `.Razor` project, calling `IClubApi`.
3. **MCP**: a tool in the capability's (or strategy's) `.Mcp` project, calling the same `IClubApi`
   operation. A tool is a static method on a `[McpServerToolType]` class, with
   `[McpServerTool(Name = "verb_noun")]`, a `[Description]` written for an AI caller (what it does,
   when it is refused, where its ids come from) and `IClubApi api` and `CancellationToken ct`
   parameters; return the view, or throw `McpException` with the API's message on a refusal (each
   `.Mcp` project's `Answer.From` does it). Design tools around the journey, not one per endpoint.
   Tools that act for someone else take `confirm` and refuse without it. Read-only context can be a
   `[McpServerResourceType]` resource. Example: `Selection/GameKnights.Selection.Mcp/GameChoiceTools.cs`.
   A new `.Mcp` project references only `ModelContextProtocol.Core` and `GameKnights.Api.Client`,
   and is added to `Hosts/GameKnights.Mcp` (project reference and `McpAssemblies.All`).
4. **Parity**: one `Moment` in `tests/Architecture/ParityTests.cs` naming the operation, the page
   route and the tool (or the reason a front end cannot serve it). The test fails if any is missing, or
   if a page or tool exists that no moment names.
5. **Tests**: the screen's journey in `tests/E2E`, and the tool's in `tests/E2E/McpJourneyTests.cs`
   (an MCP client with a development token, `DevelopmentToken.For(personId)`).

A journey that spans capabilities (the club import is one: People, Library, GameNights, Seating and
Selection at once) is composed in `Hosts/GameKnights.Api/Screens/` from each capability's driving ports,
never by writing another module's tables. When it brings in records rather than acting live (past nights,
past tables, imported games), the owning capability offers a port that writes them directly, system admins
only (import and export are for system admins only, organiser or not, decided 2026-12-11), with an auditable event on the `Import` channel and without the live events that would tell people.
