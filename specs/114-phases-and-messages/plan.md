# Implementation Plan: #55 WP2 (#114) — A night's phases and messages come from its own selection mode

**Branch**: `topic/55-wp2-phases-messages` | **Spec**: [spec.md](spec.md) (approved) | **Created**: 2026-12-17

## Summary

`ISelectionMode` gains `Phases` (ordered string ids) and a map from each phase to the stage strategy that runs it;
Democracy declares `HostCall` then `Voting`. `SetUpPhases` builds the night's phases from the night's frozen mode
(falling back to the default mode, as stages already do). Selection's `PhaseKind` enum goes; `Phase.Kind` and the
contracts' `PhaseKindDto` become a phase id string. Each stage strategy declares the member messages for "the phase
I run" (opened / reminder n) with today's wording; Notifications reads them through a new Selection query, so its
`PhaseKind` enum, `MessageRules.ForPhase` and the phase lines of `MessageText`/`Label` go. My messages (page, API,
MCP) builds its list from the declarations plus Notifications' own non-phase kinds, in today's order. Nothing anyone
sees changes; no migration.

## Settled assumption: the phase name on the wire

Checked 2026-12-17. `PhaseKindDto` never reaches a person as a number:

- **HTTP in**: `POST /api/game-nights/{id}/phases/{kind}/{action}` takes `kind` as a route string, parsed by
  `Enum.TryParse<PhaseKindDto>(kind, ignoreCase: true)` + `Enum.IsDefined` (`NightControlScreen.cs:72`).
- **HTTP/MCP out**: `PhaseControlView` already carries `p.Kind.ToString()` (`NightControlScreen.cs:117`), i.e. the
  strings `"HostCall"`/`"Voting"`. MCP `*_phase` tools pass the string through `ClubApi.Nights.cs:76-85`.
- **Export/import file**: `ClubImport.FileJson` uses `JsonStringEnumConverter`, so any enum is written as its name.

So the JSON people see keeps `"HostCall"`/`"Voting"` unchanged. Three things the plan must preserve:

1. **Case-insensitive names**: today `hostcall`, `VOTING` are accepted. The new check matches the night's phase ids
   with `StringComparison.OrdinalIgnoreCase` and passes on the canonical id.
2. **Numeric names**: `Enum.TryParse` + `IsDefined` also accept `"0"`/`"1"` today (accidental). To change nothing,
   the check maps a whole-number name to the phase at that position in the mode's list; covered by a test.
3. **The outbox (not seen, but stored)**: domain events are stored with `OutboxDbContextBase.JsonOptions`
   (Web defaults, **no** string enum converter), so `PhaseOpened`, `PhaseClosingSoon`, `PhaseClosed` and
   `PhaseChanged` rows written before the change hold `"kind": 0` or `1`. A string `Kind` would fail to read
   undelivered rows. Fix: a `PhaseIdJsonConverter` in Selection's contracts on those event properties reads a
   number as the id at that position in Democracy's list (the only mode before this change) and a string as is;
   it writes the string. Covered by a test that deserialises a stored numeric payload.

## Technical context

.NET / C#, EF Core, System.Text.Json, xUnit. Modules touched: Selection (domain, application, contracts, Democracy,
Volunteer, RankedChoice), Notifications (domain, application, Razor page, API, MCP), Hosts (Api screens that compare
`PhaseKindDto.HostCall`, SampleClub, SheetClub, ClubImport). Containers via `wslc` only.

## Design

### Selection contracts
- `ISelectionMode.Phases(SelectionClubSettings club) : IReadOnlyList<ModePhase>` — **approved name `Phases`**;
  `ModePhase(string Id, SelectionStage RunBy)` where `SelectionStage` is `HostSelection | GameOffering |
  ParticipantChoice`. (`ModePhase`/`SelectionStage` are also new names: listed below for approval with the message type.)
- `PhaseKindDto` enum is removed; every contract use (`PhaseDto.Kind`, `IControlPhases`, the four phase events)
  takes `string` phase id. Hosts' comparisons with `PhaseKindDto.HostCall` become comparisons with Democracy's id via
  a `Phases.HostCall` constant **in the Hosts/Democracy side only**, never in Notifications.
- Message declaration type (name pending Martin's approval — see "Proposed name"), declared by stage strategies via
  a default interface member `IReadOnlyList<PhaseMessage> Messages => []` on the three stage slots.
- `ISelectionQueries.GetPhaseMessagesAsync(GameNightId? night, CancellationToken)` returns the declarations for the
  night's strategies (or the default mode's when null, for My messages), each resolved to its phase id.

### Selection
- `PhaseKind` enum removed; `Phase.Kind` is `string` (column already string(16), unique per night: no migration).
- `SetUpPhases` iterates `mode.Phases(club)`; first phase opens at the schedule's time or now, each next opens when
  the one before closes unless the schedule names it; reminders as today, keyed by id (the schedule rows are already
  named `"HostCall"`/`"Voting"`).
- One `PhaseLookup` resolves a name against the night's mode list (case-insensitive, numeric position) and returns
  today's "no such phase" refusal otherwise; used by `Change`, and the use cases at `SelectionApplication.cs:193, 280,
  331, 402` and `Ballot.cs:80`, which ask for "the phase run by HostSelection/ParticipantChoice" instead of a kind.
- Start-up check: two strategies declaring one `MessageKind` name fail start-up.

### Notifications
- `PhaseKind` and `ForPhase` removed. `TellMembersPhaseOpened`/`ClosingSoon` ask Selection for the night's
  declarations and pick the one whose trigger matches (opened, or reminder n); none → nothing sent.
- `SendMessages` takes subject/body/button/link-target from the declaration for phase kinds; the link target is
  resolved by Notifications' link builder (`Nominate` → `links.HostCall()`, `NightPage` → `ClubLinkAsync`). Body
  layout (footer, venue line, browser lead) unchanged. `MessageKind` names unchanged (stored as strings).
- `MessageText.Label`/`Channels.razor:128, 260-274`/`GET /api/me/notifications`/`get_my_emails` build their list
  from declarations (ordered by declared `Order`) merged with Notifications' own non-phase kinds at their fixed
  positions, yielding today's eleven in today's order with today's help text.

### Hosts
- `NightControlScreen` swaps `Enum.TryParse` for the Selection lookup; the refusal wording stays
  `There's no phase called "{kind}".` `PhaseName`, `DashboardScreen`, `HostCallScreen`, `ClubImport`, `SampleClub`,
  `SheetClub` use the string id.

## Constitution / architecture check
- Modular Monolith: Notifications reads Selection only through `ISelectionQueries` (contracts). Pass.
- Hexagonal: declarations are plain data in contracts; no infrastructure in strategies. Pass.
- Screaming: names say what they are; SC-003 boundary test bans `PhaseKind` and Notifications naming `HostCall`/`Voting`.
- Parity: one screen moment changed invisibly (My messages) with its API operation and MCP tools unchanged; parity
  test unchanged and must pass.

## Testing
SC-001 phase snapshot (with/without schedule) against today's code; SC-002 golden messages per kind on email and
browser; SC-003 boundary test; SC-004 test-only three-phase mode; SC-004a My messages list on page, API, MCP;
wire tests: case-insensitive and numeric names, refusal wording, outbox numeric payload read. Architecture checks
and parity test on each commit. SC-006 by hand on `ssbg` after the manager deploys.

## Docs
As listed in the spec's Docs section; `docs/specs/architecture.md`, data model and contracts reconciled, then
`/speckit-analyze`.

## Proposed name (awaiting Martin's approval — not created yet)

```csharp
namespace GameKnights.Selection.Contracts;

/// <summary>When a strategy's message goes: when the phase it runs opens, or at that phase's nth closing reminder.</summary>
public sealed record PhaseMessageTrigger(int? Reminder) { public static PhaseMessageTrigger Opened => new((int?)null); public static PhaseMessageTrigger ReminderNo(int n) => new(n); }

/// <summary>Where the message's button goes; Notifications turns it into a link.</summary>
public enum PhaseMessageLink { Nominate, NightPage }

/// <summary>A member message a stage strategy sends for the phase it runs.</summary>
public sealed record PhaseMessage(
    string Kind,              // MessageKind name, unchanged: "NominationsOpen", "VotingOpen", "VotingClosesSoon", ...
    PhaseMessageTrigger When, // opened, or reminder n — never a phase id
    string Subject,           // template: {club} {day} {by}
    string Lead,              // first paragraph template; "by" variants handled by {by?...} as today
    string Button,            // "Nominate games" / "Vote now"
    PhaseMessageLink Link,
    string Label,             // My messages label, e.g. "Voting closes soon · 1st reminder"
    string Help,              // My messages help text
    int Order);               // place in the My messages list
```
Also new: `ModePhase(string Id, SelectionStage RunBy)` and `enum SelectionStage { HostSelection, GameOffering, ParticipantChoice }`.
