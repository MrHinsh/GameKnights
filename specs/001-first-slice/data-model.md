# Data Model: First Slice

One club per deployment, so no entity carries a club id. Each entity belongs to exactly one module.

## People

**Person**: PersonId, DisplayName (unique, case-insensitive, trimmed, 1–40 chars), Kind
(NameOnly | Account), Email (Account only, verified), Identities (provider + subject), CreatedAt.
- A NameOnly person has only DisplayName. Merge (organiser): NameOnly → Account keeps the Account's
  PersonId and publishes PeopleMerged so every module repoints its rows.

## Membership

**ClubSettings**: Name, Venue, ClosingTime, TimeZone (default Europe/London), AverageTableSize (4),
TeachAllowanceMinutes, ScoringMethod (Borda | Stv, default Borda), BordaWeights (3, 2, 1, OK 0.5).
**Membership**: PersonId, Role (Member | Organiser), Status (Active | Suspended), JoinedAt.
- At least two active organisers once a second exists; the last two cannot be demoted.
**AuditEntry**: Id, At, ActorPersonId (nullable for open link), Channel (SignedIn | OpenLink |
Proxy | System), Action, Subject, Before, After.

## Games

**Game**: GameId, BggId (unique), Name, ImageUrl, MinPlayers, MaxPlayers, BestPlayers,
PlayingTimeMinutes, Weight, BggRating, FetchedAt.
- Stale after 7 days; refreshed by the worker, never on page load.

## GameNights

**GameNightSeries**: Id, RRule (weekly, e.g. Monday 19:00), Venue, ClosingTime, Tables, Capacity,
LeadDays.
**GameNight**: GameNightId, SeriesId, Date, StartTime, ClosingTime, Venue, Tables, Capacity
(default Tables × AverageTableSize), Status (Open | Cancelled | Closed), OpenLinkVersion,
OpenLinkClosed (bool).
- States: Open → Closed; Open → Cancelled. Moving changes Date and publishes GameNightMoved.
**Registration**: GameNightId, PersonId, RegisteredAt, Channel, Withdrawn (bool).
- Refused when Capacity is reached (reserves arrive in feature 002).
- Changes through the open link are refused for Account persons.

## Selection

**Phase**: GameNightId, Kind (HostCall | Voting), OpensAt, ClosesAt, State (Pending | Open |
Closed).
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
