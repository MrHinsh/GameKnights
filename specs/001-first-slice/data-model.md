# Data Model: First Slice

One club per deployment, so no entity carries a club id. Each entity belongs to exactly one module.

## People

**Person**: PersonId, DisplayName (unique, case-insensitive, trimmed, 1–40 chars), Kind
(NameOnly | Account), Email (Account only, verified), Identities (provider + subject), CreatedAt.
- A NameOnly person has only DisplayName. Merge (organiser): NameOnly → Account keeps the Account's
  PersonId and publishes PeopleMerged so every module repoints its rows.

## Membership

**ClubSettings**: Name, DefaultVenue, ClosingTime, TimeZone (default Europe/London), AverageTableSize (4),
TeachAllowanceMinutes, Theme (neutral | ssbg), DefaultSelectionMode (a SelectionMode; default the Democracy preset).
- Club values are defaults only: each series and game night starts from them and can override them.
**Membership**: PersonId, Role (Member | Organiser), Status (Active | Suspended), JoinedAt.
- At least two active organisers once a second exists; the last two cannot be demoted.
**AuditEntry**: Id, At, ActorPersonId (nullable for open link), Channel (SignedIn | OpenLink |
Proxy | System), Action, Subject, Before, After.

## Games

**Game**: GameId, BggId (unique), Name, ImageUrl, MinPlayers, MaxPlayers, BestPlayers,
PlayingTimeMinutes, Weight, BggRating, FetchedAt.
- Stale after 7 days; refreshed by the worker, never on page load.

## GameNights

**GameNightSeries**: Id, Name, RRule (any iCalendar recurrence, e.g. weekly Monday 19:00), Venue (optional;
the club's DefaultVenue when empty), ClosingTime, Tables, Capacity, NextOpens (OnPreviousClose, default | DaysBefore n), SelectionMode (optional;
the club's default when empty).
- A club can have several series.
**GameNight**: GameNightId, SeriesId (empty for a one-off night), Date, StartTime, ClosingTime, Venue, Tables, Capacity
(default Tables × AverageTableSize), Status (Open | Cancelled | Closed), OpenLinkVersion,
OpenLinkClosed (bool), SelectionMode (from the series, or set on a one-off night; editable until the
night opens).
- On GameNightOpened each module snapshots its settings for the night (Selection: the mode and each
  stage strategy's settings; Seating: the table building strategies offered, their default and
  settings, and the analyses offered).
- States: Open → Closed; Open → Cancelled. Moving changes Date and publishes GameNightMoved.
**Registration**: GameNightId, PersonId, RegisteredAt, Channel, Withdrawn (bool).
- Refused when Capacity is reached (reserves arrive in feature 002).
- Changes through the open link are refused for Account persons.

## Selection

**SelectionMode**: PresetName (optional), and for each stage the strategy name and its typed settings:
HostSelection (Volunteer | Raffle), GameOffering (HostPicks | Curated), ParticipantChoice
(RankedChoice | None), TableBuilding (the strategies offered, from ByHand | Borda | Stv |
PlayersClaimSeats, and which is the default). Strategies are resolved by name from each module's
registry; an unbuilt strategy is listed as unavailable. Checked for compatibility when saved: a
ballot type rules out only the table building strategies that need a different ballot (Borda and Stv
need RankedChoice; ByHand takes any ballot or none; PlayersClaimSeats needs none). Stv is not ruled
out by MaxRanks; with MaxRanks of 3 or fewer it carries a warning.
**Phase**: GameNightId, Kind (a phase name contributed by a stage strategy, e.g. HostCall, Voting, Raffle,
HostPick, Claiming), OpensAt, ClosesAt, State (Pending | Open | Closed).
- Pending → Open → Closed; organiser may close early, extend, or reopen until TablesPublished.
**Nomination**: Id, GameNightId, HostPersonId, GameId, Preferred (bool), MinPlayers, MaxPlayers
(default BGG's range; the host may change them, FR-037), Expansions (list of BggId or free-text name),
CopyOwnerPersonId, Withdrawn.
- At most N (default 3) active nominations per host; exactly one Preferred when any exist.
**Ballot**: GameNightId, PersonId, Ranks (ordered GameIds, 1..K, default K 3), Ok (set of GameIds),
No (set of GameIds), Channel, IsProxy, UpdatedAt.
- A game appears in at most one of Ranks, Ok, No. Editable until Voting closes (organisers any
  time). Votes on a withdrawn nomination move up: later ranks shift forward.
- Collected only: Selection scores nothing and chooses no games. Ballots are assessed at table
  building, by Seating.
- On a night that starts as Stv (feature 002) Ok and No are not collected: the ballot is the ranked
  list of wanted games only. Stv ignores Ok and No on ballots collected for another strategy.
ScoreResult was removed on 2026-12-09: Selection keeps no scores and no games that run. See Seating.

## Seating

**TableBuildingSettings** (snapshot per night): Offered (strategy names) and Default, both read from
Selection's settings snapshot (Democracy: ByHand and Borda offered, Borda the default; Stv joins them
in feature 002), and Seating's own settings: Borda points per rank (3, 2, 1; lower ranks 0) and for
OK (0.5).
**SeatingPlan**: GameNightId, Draft (tables), Published (tables, nullable), PublishedAt.
- The draft's tables are the night's games that run: Seating owns them.
**Proposal**: Id, GameNightId, Strategy, tables, unseated, and the strategy's own view (Borda: points
per game; Stv: its rounds and the seed of its draw), BuiltAt.
- A strategy's result: the draft it produces. The organiser can hold several, compare them and adopt
  one as the plan's draft. Each run publishes TablesBuilt (strategy, seed of any draw, actor) for the
  audit trail.
- A participant with no ballot: Borda places them last, by their ranking algorithm (the ranking
  algorithms come in a later feature, so in this slice they stay unseated); ByHand and Stv leave
  them unseated for the organiser.
- Stv (feature 002) counts each host's offer as its own table, so two hosts bringing the same game
  are two tables.
**Table**: TableNo, GameId, HostPersonId, MinPlayers, MaxPlayers, Seats (PersonIds).
- Host always seated at own table; Seats ≤ MaxPlayers; a person holds at most one seat.
- Publishing warns (does not block) on unseated participants and tables below minimum.
- A table is added by adopting a proposal, or by the organiser picking an offered game and its host
  (By hand); a host has at most one table, and there are no more tables than the game night has.

## Notifications

**ChannelPreference**: PersonId, Email on/off per message kind.
**Message**: Id, PersonId, Kind, Link, SentAt, Status.

## Relationships

GameNight 1–* Registration; GameNight 1–2 Phase; GameNight 1–* Nomination; Nomination *–1 Game;
GameNight 1–* Ballot; GameNight 1–1 SeatingPlan; Table *–1 Game. Cross-module links are ids only.
