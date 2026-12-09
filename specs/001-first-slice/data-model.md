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
- ClubSettings also holds ClubLinkVersion (default 1; decided 2026-12-09): the club's one link is a
  signed token naming this version. Resetting the link bumps it, so the old link and every attendee
  cookie bound to it stop working; it publishes ClubLinkReset. Version 1's token is the invite token
  already shared, so the migration that added it left a working link at once. There is no closing it.
**Membership**: PersonId, Role (Member | Organiser), Status (Active | Suspended), JoinedAt, IsNew
(the newcomer mark: set by an organiser, and true for a member's first three game nights; FR-022b).
- ClubSettings also holds NewcomerWeightLimit (BGG weight, default 3.0), read by Seating.
- An organiser can change any member's settings for them, signed-in members included; each change is
  an AuditEntry with the organiser as actor (FR-027a).
- At least two active organisers once a second exists; the last two cannot be demoted.
**AuditEntry**: Id, At, ActorPersonId (nullable for the club link), Channel (SignedIn | OpenLink |
Proxy | System), Action, Subject, Before, After.

## Games

**Game**: GameId, BggId (unique), Name, ImageUrl, MinPlayers, MaxPlayers, BestPlayers,
PlayingTimeMinutes, Weight, BggRating, FetchedAt.
- Stale after 7 days; refreshed by the worker, never on page load.

## GameNights

**GameNightSeries**: Id, Name, RRule (any iCalendar recurrence, e.g. weekly Monday 19:00), Venue (optional;
the club's DefaultVenue when empty), ClosingTime, Tables (optional table limit; empty means no limit, the default), Capacity (optional; empty means no limit, the default), RegistrationCloses (Manual, default | Scheduled at a weekday and time), NextOpens (OnPreviousClose, default | DaysBefore n), SelectionMode (optional;
the club's default when empty).
- A club can have several series.
**GameNight**: GameNightId, SeriesId (empty for a one-off night), Date, StartTime, ClosingTime, Venue, Tables, Capacity
(optional; empty means no limit, the default; decided 2026-12-09, replacing the default of Tables ×
AverageTableSize), RegistrationCloses (Manual, default | Scheduled at a date and time),
RegistrationClosedAt (empty while open), Status (Open | Cancelled | Closed), SelectionMode (from the series, or set on a one-off night; editable until the
night opens).
- On GameNightOpened each module snapshots its settings for the night (Selection: the mode and each
  stage strategy's settings; Seating: the table building strategies offered, their default and
  settings, and the analyses offered).
- States: Open → Closed; Open → Cancelled. Moving changes Date and publishes GameNightMoved.
- Tables is an optional table limit (corrected 2026-12-09): empty means as many tables as the club
  likes. It caps the number of games that run, never the players at a table; it is not a seat limit.
- Registration closes when the organiser closes it (Manual, the default) or at the scheduled time;
  organisers can still register anyone afterwards.
**Registration**: GameNightId, PersonId, RegisteredAt, Channel, Withdrawn (bool).
- Never refused when the night has no Capacity (the default). Refused only when the club has set a
  Capacity and it is reached (reserves arrive in feature 002).
- Changes through the club link are refused for Account persons. A night has no link of its own (its
  OpenLinkVersion and OpenLinkClosed were dropped on 2026-12-09): the club link opens every night.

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
HostPick, Claiming), OpensAt, Closes (Manual, default | Scheduled), ClosesAt (empty when Closes is
Manual), State (Pending | Open | Closed).
- Pending → Open → Closed; organiser may close early, extend, or reopen until TablesPublished.
- Decided 2026-12-09: each series and night chooses, per phase, Manual (the organiser closes it; the
  default and SSBG's way) or Scheduled (a weekday and time on a series, a date and time on a one-off
  night). A Manual phase has no deadline and the minute worker never closes it; a phase that follows
  another opens when that one closes. No close time is a built-in default.
**Nomination**: Id, GameNightId, HostPersonId, GameId, Preferred (bool), MinPlayers, MaxPlayers
(default BGG's range; the host may change them, FR-037), Expansions (list of BggId or free-text name),
CopyOwnerPersonId, TutorialLink (optional URL; FR-012a), Channel, IsProxy, Withdrawn.
- At most N (default 3) active nominations per host; exactly one Preferred when any exist.
- The host may be a NameOnly person (decided 2026-12-09): they nominate through the club link, or an
  organiser nominates for them (IsProxy). Changes through the club link are refused for Account
  persons, as for registrations and ballots.
**Ballot**: GameNightId, PersonId, Ranks (ordered GameIds, 1..K, default K 3), Ok (set of GameIds),
No (set of GameIds), Channel, IsProxy, UpdatedAt.
- A game appears in at most one of Ranks, Ok, No. Editable until Voting closes (organisers any
  time). Votes on a withdrawn nomination move up: later ranks shift forward.
- A host's ballot defaults to their own nominations, preferred first; the host can replace them with
  any offered games (voting for their own is not required).
- No free-text comment is stored (decided 2026-12-09): special arrangements go by private message
  to the organiser, outside the app.
- Collected only: Selection scores nothing and chooses no games. Ballots are assessed at table
  building, by Seating, which also works out each game's points for the Build tables screen and for
  hosts (see GamePoints).
- On a night that starts as Stv (feature 002) Ok and No are not collected: the ballot is the ranked
  list of wanted games only. Stv ignores Ok and No on ballots collected for another strategy.
ScoreResult was removed on 2026-12-09: Selection keeps no scores and no games that run. See Seating.

## Seating

**TableBuildingSettings** (snapshot per night): Offered (strategy names) and Default, both read from
Selection's settings snapshot (Democracy: ByHand and Borda offered, ByHand the default, decided 2026-12-09 in place of the same
day's earlier Borda default; Stv joins them in feature 002), and Seating's own settings: points per
rank (3, 2, 1; lower ranks 0) and for OK (0.5), SSBG's confirmed Vote Stats values, which another
club may change. The club's values are the defaults; the organiser can customise them for a night,
and the night's values are part of this snapshot (decided 2026-12-09; FR-021a). The Build tables
screen's points and Borda both use the night's values.
**GamePoints** (a view, not stored): for each offered game, its points from the night's ballots and
the points settings. Shown on the Build tables screen under every strategy, ByHand included, beside
Voters by game (who ranked the game and at what rank, who marked it OK, who is seated); a host sees
the points for their own games only. It chooses no game and seats nobody.
- Other owners (with the library, a later feature): beside a game with more voters than it can
  seat, the other members who own it, read from Library by query. Nothing until the library exists.
**SeatingPlan**: GameNightId, GamesToRun (optional; the number of games the organiser has set),
Draft (tables), Published (tables, nullable), PublishedAt.
- The draft's tables are the night's games that run: Seating owns them.
- The organiser decides how many games run (decided 2026-12-09). GamesToRun is empty until they set
  it on the Build tables screen; a strategy then proposes a number in its proposal. The number
  of hosts does not fix it. Where the night has a table limit (GameNight.Tables), GamesToRun cannot
  exceed it; with none there is no cap. Tables need not be full.
**Proposal**: Id, GameNightId, Strategy, GamesToRun (the plan's number when set, otherwise the number
the strategy proposes), tables, unseated, and the strategy's own view (Stv: its rounds and
the seed of its draw; Borda has none of its own since 2026-12-09, as each game's points are on the
shared screen), BuiltAt.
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
  (By hand); a host has at most one table. The number of tables is the organiser's choice,
  up to GameNight.Tables where the club has set that table limit (corrected 2026-12-09, replacing
  "a guide, not a limit"). A table limit never limits Seats: MaxPlayers alone does.
- TutorialLink and the host's player range come from the table's nomination (FR-012a, FR-037).
- Newcomers (Membership's IsNew) are flagged on the unseated list, in Voters by game and at tables;
  a newcomer at a game heavier than NewcomerWeightLimit is a warning, not a block (FR-022b).

## Notifications

**ChannelPreference**: PersonId, Email on/off per message kind. Set by the member, or by an organiser
for them (audited; FR-027a).
**Message**: Id, PersonId, Kind, Link, SentAt, Status.

## Relationships

GameNight 1–* Registration; GameNight 1–2 Phase; GameNight 1–* Nomination; Nomination *–1 Game;
GameNight 1–* Ballot; GameNight 1–1 SeatingPlan; Table *–1 Game. Cross-module links are ids only.
