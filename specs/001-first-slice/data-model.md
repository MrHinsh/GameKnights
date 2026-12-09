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
  stage option's settings; Seating: the seating option, allocators and analyses offered).
- States: Open → Closed; Open → Cancelled. Moving changes Date and publishes GameNightMoved.
**Registration**: GameNightId, PersonId, RegisteredAt, Channel, Withdrawn (bool).
- Refused when Capacity is reached (reserves arrive in feature 002).
- Changes through the open link are refused for Account persons.

## Selection

**SelectionMode**: PresetName (optional), and for each stage the option name and its typed settings:
HostSelection (Volunteer | Raffle), GameOffering (HostPicks | Curated), ParticipantChoice
(RankedChoice | None), VoteScoring (Borda with weights | Stv), Seating (AllocatorWithReview |
Self-claim). Options are resolved by name from each module's policy registry; an unbuilt option is
listed as unavailable. Checked for compatibility when saved.
**Phase**: GameNightId, Kind (a phase name contributed by a stage option, e.g. HostCall, Voting, Raffle,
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
**ScoreResult**: GameNightId, Method, PerGame (GameId, Score, Round reached), GamesThatRun.

## Seating

**SeatingPlan**: GameNightId, Draft (tables), Published (tables, nullable), PublishedAt.
**Table**: TableNo, GameId, HostPersonId, MinPlayers, MaxPlayers, Seats (PersonIds).
- Host always seated at own table; Seats ≤ MaxPlayers; a person holds at most one seat.
- Publishing warns (does not block) on unseated participants and tables below minimum.

## Notifications

**ChannelPreference**: PersonId, Email on/off per message kind.
**Message**: Id, PersonId, Kind, Link, SentAt, Status.

## Relationships

GameNight 1–* Registration; GameNight 1–2 Phase; GameNight 1–* Nomination; Nomination *–1 Game;
GameNight 1–* Ballot; GameNight 1–1 SeatingPlan; Table *–1 Game. Cross-module links are ids only.
