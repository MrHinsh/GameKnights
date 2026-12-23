# Selection

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Modes alone declare phases; strategy contributions own their guidance and message rules; avoid central concrete option knowledge. Reminder timing/channels belong to frozen mode settings, default720/300/60 Email+Browser, none for manual close. Cross-module registration refusals and owning transaction/inbox effects require explicit handling. Guidance attendance is shared first step; later text comes from selected extensions.

[Approved decisions](../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Before tables can be built, the club needs hosts, games on offer and everyone's wishes. Selection runs those steps in order and keeps the ballots. In the design it scores nothing: the games that run are decided at table building, in Seating.

## What it owns

Selection modes, phases, hosts, nominations and ballots. Selection owns the club's default selection mode (`ClubSelectionDefaults`, `ISelectionQueries.GetClubSelectionModeAsync`, `ISetClubSelectionDefaults`; copied once from Membership by `CopyClubSelectionDefaults`, #117). A night's settings snapshot holds no points for nights opened since; its points columns stay for older nights, whose points Seating reads. A night's phases are the ones its selection mode declares (`ISelectionMode.Phases`: ordered ids, each with the stage that runs it; Democracy: `HostCall`, run by host selection, then `Voting`, run by participant choice), never a strategy and never a fixed list in Selection (#114; decided 2026-12-10, task T102). The night's phases are set up from its mode, in that order, and a phase operation takes only a name in that list (any case, or its place from 0), so `HostCall` and `Voting` stay the names on the API and MCP. Each stage strategy declares the member messages for the phase it runs (`PhaseMessage`: kind, "opened" or "reminder n", wording, link and its place on My messages); Notifications reads them through `ISelectionQueries.GetPhaseMessagesAsync` and keeps no phase list of its own. Two strategies declaring one message kind stop the app at start-up. A phase closes when an organiser closes it, unless the night opened with a scheduled close; the phase after it opens then. Organisers close, open, extend and reopen phases from Night control (`/organiser/nights`, in GameNights), until tables are published. Members are told once when a phase opens and once when it closes; a reopened phase is not announced again. The older code that scores votes and chooses the games that run is still here but Build tables no longer uses it: Seating works out the points and the tables (its removal is task T135 in docs/archive/001-first-slice/tasks.md).

Nominating a game saves the nomination with `GamesOffered` and `HostNominated` in its outbox, in one save; GameNights handles `HostNominated` and signs the host up (#120). Selection signs nobody up itself and never calls GameNights' `IRegister`. A `GamesOffered` left pending by the code before #120 gets its `HostNominated` from an internal upgrade step, at start-up and on restore.

Projects: `GameKnights.Selection` (Domain/, Application/, Data/ and Api/), `GameKnights.Selection.Contracts` (requests, responses, events, queries and extension point interfaces; `PhaseKinds` names the HostCall and Voting phases for screens, and `ISelectionMode.RanksInOrder` tells the picks page and `get_my_picks` whether a night's picks rank in order; `ISelectionQueries.GetNightModeAsync` gives screens the mode a night runs; Selection's one mode choice, `NightModeChoice`, gives `ModeFor(name)`: the named mode when the host registers it, else the first mode the host registers, never failing on an empty or unknown name; a host that registers no mode fails at start; `ModeForNightAsync` fixes an opened night's snapshot and keeps its mode, and a night not yet opened previews the club's current settings; `NightPhaseList` only lists phases), and `GameKnights.Selection.Razor` (screens).

## Extension points

- [Modes](Modes/README.md): the whole recipe for a night.
- [HostSelection](HostSelection/README.md): who hosts.
- [GameOffering](GameOffering/README.md): which games are offered.
- [ParticipantChoice](ParticipantChoice/README.md): how attendees say what they want.
- Host suggestions: games suggested to a host (not built).

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): [My picks](../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html) (phone and desktop, approved 2026-12-17); nominating [Host games](../../docs/design-canvas/selection/game-offering/host-picks/HostGames.html), in place on [the Night page](../../docs/design-canvas/game-nights/core/NightPage.html).

- My picks (approved 17 December 2026): your stack-ranked picks at the top (↑ ↓ ✕, Pick fills the next empty place), then Games offered with Pick, OK and Not for me (Not for me hidden behind "Show Not for me (n)"); picks save as you go, with no Save or Cancel; "← Back to {night}" returns to the Night page, and withdrawing is on the Night page ("Change"). Nights without Democracy show 1st / 2nd / 3rd in place of Pick, with OK and Not for me beside them. Built to this board in #101: the places move by ↑ and ↓ and clear by ✕, by touch and keyboard, with no drag grip; Games offered has the Night page's search and filters (players, playing time, teaching, hide what I've picked). OK and Not for me are remembered per member and game (`RememberedMarks`): a later night offering the game shows the mark "from last time" until the member changes it, and the night's ballot is unchanged until they tap a mark there. "Do you know these games?" asks "I know it" or "I need a teach" for each pick, saved as you go.
- The phase banner (`GameKnights.Selection.Razor`), shown on the Night page and My picks.

## AI assistant tools (MCP)

`GameKnights.Selection.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../docs/archive/001-first-slice/contracts/mcp-tools.md).

- `list_offered_games`, `get_my_picks`, `set_my_picks`: the games offered on a night and your picks. `get_my_picks` returns the places, the marks and the remembered marks; `list_offered_games` (and `GET /api/me/nights/{id}`) takes optional `players`, `playTime` (`short`, `medium` or `long`), `teaching` and `hidePicked`. `set_my_picks` changes only your own picks. On a night that is not a Democracy night 1st, 2nd and 3rd are fixed places (My picks): choosing a taken place takes its game off it, and a ballot's `ranked` may hold an empty place (`00000000-0000-0000-0000-000000000000`), so a game chosen 3rd stays 3rd. The ballot keeps those places (`Ballot.Places`, returned as `places` by the ballot reads and as `rankedByPlace` by `get_my_picks`); `Ranks` and everything that counts or seats leaves the empty places out (`RankPlaces` in Contracts holds the place rules).
- `search_games` (BGG; up to 10 hits, each with the game card's details), `get_my_nominations`, `nominate_game`, `withdraw_nomination`, `mark_preferred_nomination`, `set_nomination_players`, `add_expansion`, `remove_expansion`: the host call. Every `INominate` call names who acts and through which channel, and each change is audited with both (`Nominated`, `NominationPreferred`, `NominationChanged`, `NominationWithdrawn`; Proxy only when an organiser acts for another host, never for the import). (`GameChoiceTools`)
- `nominate_for_member`: organisers nominate or withdraw a game for a chosen member, at any time, as a proxy change in the audit trail (NominatedForMember); `POST /api/game-nights/{id}/nominations/for/{personId}`, `DELETE …/nominations/for/{personId}/{nid}`. No screen yet: acting for a member on `/host-call` waits for an approved design (T149). After voting closes only an organiser can change a nomination's players or expansions (NM-22). (`NominateForMemberTools`)
- Organisers: `list_strategies`, every selection strategy by stage with its settings and whether it is built (`GET /api/selection/strategies`, M49). (`StrategyTools`)
