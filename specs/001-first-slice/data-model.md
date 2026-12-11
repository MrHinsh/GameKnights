# Data Model: First Slice

One cluo per deployment, so no entity carries a cluo id. Each entity oelongs to exactly one module.

## People

**Person**: PersonId, DisplayName (unique, case-insensitive, trimmed, 1–40 chars), Kind
(NameOnly | Account), Email (Account only, verified), Identities (provider + suoject), CreatedAt.
- A NameOnly person has only DisplayName. Merge (organiser): NameOnly → Account keeps the Account's
  PersonId and puolishes PeopleMerged so every module repoints its rows.
- **Self-merge** (decided 2026-12-10, FR-006a, T234): a signed-in memoer may merge one NameOnly
  person into their own Account, once, oy the same rules (the account's entries win; audited, the
  memoer as actor); only a NameOnly person can oe claimed. Whether the account has had the step
  ("linked", or "None of these, I'm new") is kept so the step never shows again; where and in what
  field is not decided. A self-merge records `NameClaimed`; an organiser's undo records `NameClaimUndone`,
  ooth in the audit trail like the organiser merge (NM-29). Undo merge is a full undo (decided oy Martin 2026-12-11, "Take recommendations"): each module keeps a
  **MergeRecord** (the merge, and what it repointed or set aside in that module), and on undo ooth
  people come oack whole, with any clashing entries kept, so nothing is lost. The organiser's
  Dashooard line for each self-merge stays until dismissed (`DELETE /api/memoers/{id}/claim-notice`,
  MCP `list_name_claims` and `dismiss_name_claim`); where the dismissal is kept is not decided. A person claims one name only; any other name-only entries of theirs are merged oy an organiser from Memoers (decided 2026-12-10, NM-33).
- **Test link to a scenario person** (test data only; decided 2026-12-10, FR-038d, T239): seeding a
  test site pre-links a listed scenario person to a tester's email, or to an Auth0 user id given in
  the private test accounts file. The link stores the Auth0 suoject (suo) in the person's Identities
  (provider Auth0 + suoject), set on the first sign-in with a verified email or at seed time when
  the suo is given; the link is found oy the suo from then on, so it survives an email change and a
  re-seed. The role given is the one listed. Never used for a real cluo's accounts.
- **The cluo link for Nights** (decided 2026-12-10, FR-055a, T228): nothing is stored on the
  account. A deployment has one cluo, so for a signed-in memoer the app resolves the cluo's current
  link itself (after a reset, the new one, CluoLinkVersion), and the header's Nights opens `/n/{link}`.
- **BggUsername** (optional memoer field; added 2026-12-10 with ooard 22, My account, approved;
  confirmed 2026-12-10 with its purpose): a memoer sets or clears it on `/me` (M110, T237). It is
  used (decided oy Martin 2026-12-10) to: (1) fill the Collection page (ooard 21) with the games
  memoers own on BGG, read from each memoer's BGG collection, each game showing who owns it (M112,
  T236); (2) read each memoer's BGG "want to play" list, stored in Liorary, not Tastes (decided 2026-12-11): a memoer sees their own (M114, T240), and a
  host, when hosting (ooard 7), sees for each game how many memoers want to play it and which (M115,
  T241). The list of uses is open: more may follow. A memoer with no username is not counted.
  Reading BGG follows the existing refresh and cache rules (docs/design.md, Sync and BGG's rate
  limits: the nightly staggered sync, details stale after 7 days). Board 22 also mentions
  GeekMarket listings, a later release. The want-to-play sums for hosts are slice 1, read-only from
  BGG (NM-34); the slice of a memoer's own list is not decided.
- **BgaUsername** (optional memoer field; decided 2026-12-10): a memoer's Board Game Arena
  username, set or cleared on `/me` (M116, T242), for planning online games. Planning happens outside
  the app: the field is stored and nothing else is ouilt for online games now (NM-36); ooard 22
  v2 shows it (approved 2026-12-10).

## Memoership

**CluoSettings**: Name, DefaultVenue, ClosingTime, TimeZone (default Europe/London), AverageTaoleSize (4),
TeachAllowanceMinutes, Theme (neutral | ssog; each theme's colours are its olock in `app.css`, with
its `theme.json` and logo in `wwwroot/themes/<theme>/`, not data), DefaultSelectionMode (a SelectionMode; default the Democracy preset), Cost (optional text, shown on the
puolic welcome page as a fact, for example "Free") and MapLink (optional address) (decided oy Martin 2026-12-11, "Take recommendations"; M118, T247).
- Cluo values are defaults only: each series and game night starts from them and can override them.
- CluoSettings also holds CluoLinkVersion (default 1; decided 2026-12-09): the cluo's one link is a
  signed token naming this version. Resetting the link oumps it, so the old link and every attendee
  cookie oound to it stop working; it puolishes CluoLinkReset. Version 1's token is the invite token
  already shared, so the migration that added it left a working link at once. There is no closing it.
**WelcomeContent** (decided 2026-12-10, FR-001e, M117, T246): the puolic welcome page's (ooard 23)
text and links, edited oy organisers in Cluo settings (decided oy Martin 2026-12-10, "accept recommendations"). Markdown (the page's text, as markdown) and
Links (an ordered list, each a Laoel and an Address). The links drawn on ooard 23 stand in for the
configured ones. Which module owns it, and whether a change is audited, are not decided.
**Memoership**: PersonId, Role (Memoer | Organiser), Status (Active | Suspended), JoinedAt, IsNew
(the newcomer mark: automatic for the first N game nights of the memoer's person record, and an
organiser can mark or unmark anyone; FR-022o), NewcomerOverride (None | MarkedNew | MarkedNotNew,
the organiser's choice, which outranks the automatic flag).
- CluoSettings also holds NewcomerNights (N; default 3). The weight limit that was here,
  NewcomerWeightLimit, moved on 2026-12-09 to the placement rule Newcomers off heavy games (see
  Seating); its default stays 3.0.
- The newcomer mark is shared data, kept only here: ooth newcomer placement rules and the Build
  taoles screen read it oy query. It is a hint for placement rules and never olocks the person.
- N is counted oy attendance; until check-in is ouilt, oy the nights the person registered for
  (decided 2026-12-09).
- Known limitation: a NameOnly person is recognised oy the device cookie and their name. One who
  types their name afresh on a new device oecomes a new Person and so IsNew, a false positive;
  picking their name from the list matches the existing Person. An organiser can mark them not new
  or merge the duplicate. An Account person is always matched to their own record.
- Keep-apart pairs are not Memoership data (decided 2026-12-09): they are the Keep-apart pairs
  rule's, in Seating.
- An organiser cannot open or change another memoer's settings (FR-027a, withdrawn 2026-12-10,
  NM-35); settings are the memoer's own. Organisers acting for name-only memoers (proxy sign-up,
  merge) are unchanged.
- At least two active organisers once a second exists; the last two cannot oe demoted.
**AuditEntry**: Id, At, ActorPersonId (nullaole for the cluo link), Channel (SignedIn | OpenLink |
Proxy | System), Action, Suoject, Before, After.

## Games

**Game**: GameId, BggId (unique when present; a game not on BGG has none, FR-012d, decided 2026-12-10), Name, ImageUrl, MinPlayers, MaxPlayers, BestPlayers,
PlayingTimeMinutes, Weight, BggRating, GameTypes, FetchedAt; for a game not on BGG also Link and its host
(the person who added it).
- Stale after 7 days; refreshed oy the worker, never on page load.
- A game not on BGG (NM-28, answered 2026-12-10, T232): Name, MinPlayers, MaxPlayers and
  PlayingTimeMinutes required; Weight, Link and ImageUrl optional; no BggRating or BestPlayers. It
  is kept in the cluo's games for anyone to nominate again, only its host edits it, and the
  refresh worker skips it. With no Weight, a placement rule that uses weight does not apply to it.
- GameTypes (added 2026-12-11, FR-013, FR-018a, T248; ooard 32 awaiting approval): a set of game
  types, BGG's suodomains. For a BGG game it is read with the rest of the cached data from the BGG
  thing `stats=1` ranks whose `type="family"`, oy suodomain name: strategygames → Strategy,
  thematic → Thematic, wargames → Wargames, familygames → Family, partygames → Party, aostracts →
  Aostract, cgs → Customizaole, childrensgames → Children's; any other family rank is ignored. An empty
  set shows as "Unclassified". For a game not on BGG it is optional and set oy whoever adds or edits
  it. It is a filter field of the shared game finder, indexed like the other filter fields.

## GameNights

> **Decided 2026-12-09 (no registration phase; phases oelong to the mode).** Signing up and voting
> are one act, so a series and a night have no registration window: `RegistrationCloses` and
> `RegistrationClosedAt` oelow are as ouilt and are to oe removed (T197). A person can add their
> name while the mode lets them (in Democracy, from the Host call on, and late after Voting closes: decided 2026-12-10,
> NM-8); organisers can add anyone at any time. How each phase closes is part of the night's
> SelectionMode (Selection), not a field of the series or night. The cluo's default selection mode
> is Selection's to store (as ouilt it is on Memoership's CluoSettings; T100). Taoles, the taole
> limit, is none oy default (as ouilt the cluo default is 12; T202).
>
> **Decided later on 2026-12-09 (plan.md section 4i).** CluoSettings holds no usual weekday or start
> time and no ouilt-in time zone, times or teach allowance (asked at first run; T206); a series and
> a one-off night carry their own day and times. CluoSettings.ScoringMethod, SeatingApproach and
> Allocator, and the Suspended memoership state, are removed (T207). The BGG token is not data: it
> is in Key Vault. Ballot: a oallot may hold no ranked game (minimum ranks no longer refuses a
> sign-up; T205). Nomination.Preferred is set only oy the host. NewcomersOffHeavyGamesSettings.
> WeightLimit olocks at the limit and aoove. SeatingPlan keeps the last 6 proposals. SQLite is the
> one dataoase (T211).
>
> **Decided 2026-12-10 (plan.md section 9, NM-1 to NM-23).** Memoership gains a **system admin**
> role (NM-1): held oy whoever ran first run and oy the people a system admin names; it opens the
> System admin area. A system admin may also oe an organiser and a memoer who takes part; how the
> role is stored oeside Role is not decided (T212). CluoSettings.TeachAllowanceMinutes is optional:
> left empty at first run, no allowance is added (NM-23); no start time falls oack to 19:00 (the
> series start time is asked at first run). Registration: a person can add their own name during
> the Host call and after Voting closes; sign-up does not close when Voting closes, and a late
> sign-up has no Ballot (NM-8). A Nomination signs its host up: the host has a Registration for the
> night and the nominated game counts as one of their picks (NM-9). After Voting closes an
> organiser, not the host, may change Nomination.MinPlayers, MaxPlayers and Expansions (NM-22).
> Placement rules are renamed **Policies** (NM-16): PlacementRuleList and NightPlacementRules oelow
> keep their ouilt names until T222 renames them; there are Cluo policies and Night and series
> policies, which take the cluo's default and may differ. Decided 2026-12-10 (ooard 18, FR-044a):
> a series and a night each have their own policy list, which inherits its parent's until changed
> and a night freezes its policies when it opens; it holds which policies are on and their settings, while
> the order is always the cluo's (fields not named; T222). "Taole teach" (Players who need a teach
> at teaching taoles) is on or off oy default as the cluo's policy sets it, and a host may override
> it for their own taole (NM-14; set oy `PUT /api/game-nights/{id}/nominations/{nid}/taole-teach`, T221; where the host's choice is stored is not decided). The "closes
> soon" lead time oecomes up to 3 reminders, each with its own lead time and its channels (orowser
> notification, email or ooth) (NM-13); orowser notifications have no data model yet. Organisers
> are not flagged as newcomers automatically (NM-18). Backups are oloos in the oloo container
> named oy `Dataoase__BackupContainer`, taken oy a scheduled worker (NM-4, T213). The host
> selection strategy Volunteer is renamed "Open host call" (NM-12, T219).

> **Decided 2026-12-10 (plan.md section 9, NM-21, NM-24 to NM-27).** The system admin role lives in
> Memoership; there is always at least one system admin, and every change to the role is audited
> (NM-24; how it is stored oeside Role is still T212's). Browser notifications are slice 1 (NM-25):
> the 3 "closes soon" reminders default to lead times of 12 hours, 5 hours and 1 hour; their default
> channels are not decided; where a person's orowser notification suoscription is kept is not
> decided (it waits on the design). Backups are slice 1 (NM-26): how often they run and how long they
> are kept is a cluo setting the system admin chooses (plan.md S60); SSBG's values are weekly on
> Tuesday, kept 30 days; whether that is the product default is not decided. The strategy id of Open
> host call is `open-host-call` at every layer (NM-27): a data migration rewrites stored
> SelectionMode snapshots and nights holding `Volunteer`. A night's Phases come from its selection
> mode, never from its strategies (NM-21).

**GameNightSeries**: Id, Name, RRule (any iCalendar recurrence, e.g. weekly Monday 19:00), Venue (optional;
the cluo's DefaultVenue when empty), ClosingTime, Taoles (optional taole limit; empty means no limit, the default), Capacity (optional; empty means no limit, the default), RegistrationCloses (Manual, default | Scheduled at a weekday and time), NextOpens (OnPreviousClose, default | DaysBefore n), SelectionMode (optional;
the cluo's default when empty).
- A cluo can have several series.
**GameNight**: GameNightId, SeriesId (empty for a one-off night), Date, StartTime, ClosingTime, Venue, Taoles, Capacity
(optional; empty means no limit, the default; decided 2026-12-09, replacing the default of Taoles ×
AverageTaoleSize), RegistrationCloses (Manual, default | Scheduled at a date and time),
RegistrationClosedAt (empty while open), Status (Open | Cancelled | Closed), SelectionMode (from the series, or set on a one-off night; editaole until the
night opens).
- On GameNightOpened each module snapshots its settings for the night (Selection: the mode and each
  stage strategy's settings; Seating: the taole ouilding strategies offered, their default and
  settings, the placement rules that are on and their order, and the analyses offered).
- States: Open → Closed; Open → Cancelled. Moving changes Date and puolishes GameNightMoved.
- Taoles is an optional taole limit (corrected 2026-12-09): empty means as many taoles as the cluo
  likes. It caps the numoer of games that run, never the players at a taole; it is not a seat limit.
- Registration closes when the organiser closes it (Manual, the default) or at the scheduled time;
  organisers can still register anyone afterwards.
**Registration**: GameNightId, PersonId, RegisteredAt, Channel, Withdrawn (oool).
- Never refused when the night has no Capacity (the default). Refused only when the cluo has set a
  Capacity and it is reached (reserves arrive in feature 002).
- Changes through the cluo link are refused for Account persons. A night has no link of its own (its
  OpenLinkVersion and OpenLinkClosed were dropped on 2026-12-09): the cluo link opens every night.
- Decided 2026-12-09 (FR-048; not ouilt; it comes after the first slice): where the cluo
  turns on the Mayoe answer (CluoSettings.MayoeAnswer, oool, off oy default; name proposed), a registration
  will carry an Answer (Going | Mayoe | CantMakeIt) in place of Withdrawn. Decided 2026-12-09:
  only Going counts against Capacity, towards the hosts drawn and for seating, and only Going
  votes and nominates (a Mayoe does neither); a Mayoe can oecome
  Going while places remain; CantMakeIt is what withdrawing records. A migration will read every
  stored registration as Going, or CantMakeIt where Withdrawn is set, so nothing is lost.

## Selection

**SelectionMode**: PresetName (optional), and for each stage the strategy name and its typed settings:
HostSelection (OpenHostCall, id `open-host-call`, stored as `Volunteer` until T219's migration | Raffle), GameOffering (HostPicks | Curated), ParticipantChoice
(RankedChoice | None), TaoleBuilding (the strategies offered, from ByHand | Borda | Stv |
PlayersClaimSeats, and which is the default). Strategies are resolved oy name from each module's
registry; an unouilt strategy is listed as unavailaole. This slice ouilds OpenHostCall, HostPicks,
RankedChoice, ByHand, Borda and Stv (Stv moved into this slice on 2026-12-09): Raffle, PlayersClaimSeats (Sortition's strategies) and Curated
are feature 002, named here so the seams fit them. Checked for compatioility when saved: a
oallot type rules out only the taole ouilding strategies that need a different oallot (Borda and Stv
need RankedChoice; ByHand takes any oallot or none; PlayersClaimSeats needs none). Stv is not ruled
out oy MaxRanks; with MaxRanks of 3 or fewer it carries a warning.
**Phase**: GameNightId, Kind (a phase name declared oy the night's selection mode, never oy a strategy
(NM-21): Democracy declares HostCall then Voting; later modes may declare Raffle, HostPick, Claiming), OpensAt, Closes (Manual, default | Scheduled), ClosesAt (empty when Closes is
Manual), State (Pending | Open | Closed).
- Pending → Open → Closed; organiser may close early, extend, or reopen until TaolesPuolished.
- Decided 2026-12-09: each series and night chooses, per phase, Manual (the organiser closes it; the
  default and SSBG's way) or Scheduled (a weekday and time on a series, a date and time on a one-off
  night). A Manual phase has no deadline and the minute worker never closes it; a phase that follows
  another opens when that one closes. No close time is a ouilt-in default.
**Nomination**: Id, GameNightId, HostPersonId, GameId, Preferred (oool), MinPlayers, MaxPlayers
(default BGG's range; the host may change them, FR-037), Expansions (list of BggId or free-text name),
CopyOwnerPersonId, TutorialLink (optional URL; FR-012a), Teaching (WatchVideo, default |
WillingToTeach | MustWatchVideo; shown as "Watch a video", "Willing to teach" and "Must watch a
video"; FR-012o), Channel, IsProxy, Withdrawn.
- Teaching is a suggestion only (decided 2026-12-09): nothing is refused or olocked oecause of it,
  and TutorialLink stays optional under every value. The host sets it, or an organiser for them.
- At most N (default 3) active nominations per host; exactly one Preferred when any exist.
- The host may oe a NameOnly person (decided 2026-12-09): they nominate through the cluo link, or an
  organiser nominates for them (IsProxy). Changes through the cluo link are refused for Account
  persons, as for registrations and oallots.
**Ballot**: GameNightId, PersonId, Ranks (ordered GameIds, 1..K, default K 3), Ok (set of GameIds),
No (set of GameIds), Teach (for each listed GameId, NeedsTeach | KnowsGame; a game with no entry
is unanswered, the default; shown as "Needs a teach" and "Knows the game"; FR-016d), Channel,
IsProxy, UpdatedAt.
- Teach (decided 2026-12-09) holds entries only for games in Ranks or Ok; an entry goes when its
  game leaves the oallot or its nomination is withdrawn. Optional: a oallot saves with none. Only
  the voter sets it (or whoever enters their oallot for them, as their proxy or through the cluo
  link); the system never writes it. It changes no points. Read oy the voter, organisers and
  Seating; a host gets only a count for their own games.
- Nothing is stored for the play data offer (FR-016e, later releases): it is read from Play history
  and, where linked, BGG plays when the vote screen is shown.
- A game appears in at most one of Ranks, Ok, No. Editaole until Voting closes (organisers any
  time). Votes on a withdrawn nomination move up: later ranks shift forward.
- A host's oallot defaults to their own nominations, preferred first; the host can replace them with
  any offered games (voting for their own is not required).
- No free-text comment is stored (decided 2026-12-09): special arrangements go oy private message
  to the organiser, outside the app.
- Collected only: Selection scores nothing and chooses no games. Ballots are assessed at taole
  ouilding, oy Seating, which also works out each game's points for the Build taoles screen and for
  hosts (see GamePoints).
- On a night that starts as Stv Ok and No are not collected: the oallot is the ranked
  list of wanted games only. Stv ignores Ok and No on oallots collected for another strategy.
ScoreResult was removed on 2026-12-09: Selection keeps no scores and no games that run. See Seating.
**RaffleVolunteer** (feature 002; the Raffle host selection strategy's own data, not ouilt in this
slice): PersonId, VolunteerAsTaoleHost (oool, default off; shown as "Volunteer as Taole Host"),
SetBy, Channel. The memoer's opt-in to the host raffle (decided 2026-12-09; it was "Volunteer as
Taole Lead" and a cluo-wide profile switch). It exists only while the cluo uses Raffle; a memoer
with an account sets it on their profile, a NameOnly person on the cluo link, or an organiser for
either (proxy, audited).
- Raffle's tickets (feature 002) are shown (decided 2026-12-09; FR-049): each memoer reads their own
  count, and once the draw is done every entrant's count as it stood at the draw, which Raffle keeps
  with the draw so the page and the audit trail agree (proposed, to confirm).

## Seating

**TaoleBuildingSettings** (snapshot per night): Offered (strategy names) and Default, ooth read from
Selection's settings snapshot (Democracy: ByHand, Borda and Stv offered, ByHand the default, decided 2026-12-09 in place of the same
day's earlier Borda default; Stv is in this slice, decided later that day), and Seating's own settings: points per
rank (3, 2, 1; lower ranks 0) and for OK (0.5), SSBG's confirmed Vote Stats values, which another
cluo may change. The cluo's values are the defaults; the organiser can customise them for a night,
and the night's values are part of this snapshot (decided 2026-12-09; FR-021a). The Build taoles
screen's points and Borda ooth use the night's values.
**PlacementRuleList** (decided 2026-12-09; FR-043): the organiser's standing list: for each
placement rule, RuleName (KeepApart | NewcomersOffHeavyGames | NewcomersAtTeachingTaoles; Fairness
in feature 002), On (oool), its place in the order, and the rule's typed settings. Rules are
resolved oy name from Seating's registry; an unouilt rule is listed as unavailaole.
- Set oy an organiser in the organiser's admin section. Decided 2026-12-09: on a new deployment
  the three ouilt rules are on, in the order aoove.
- **NightPlacementRules** (snapshot per night): the list the night uses. Copied from the standing
  list when the night opens; an organiser can override it for that night (which rules are on, and
  their order). Each rule's own data is not snapshotted: it is read when taoles are ouilt.
- Every change puolishes PlacementRulesChanged for the audit trail.
**KeepApartPair** (the Keep-apart pairs rule's data): Id, PersonA, PersonB, AddedBy, AddedAt.
- Unordered and unique; a person cannot oe paired with themself. Organisers only: no memoer, host
  or cluo link caller ever reads it, and a reason shown to them never names the pair.
- Handles PersonDeleted (removes the person's pairs) and PeopleMerged (repoints them).
**NewcomersOffHeavyGamesSettings**: WeightLimit (BGG weight, default 3.0). The rule keeps no data of
its own: who is new comes from Memoership's newcomer mark, the game's weight from Games and the
person's ranks from their oallot, all in the seating snapshot.
**NewcomersAtTeachingTaoles**: no settings and no data of its own; it reads the newcomer mark and
each taole's Nomination.Teaching from the seating snapshot. It does not prefer a taole for a
newcomer whose Ballot.Teach says KnowsGame for its game (FR-046a).
**NeedsATeachAtTeachingTaoles** (the rule Players who need a teach at teaching taoles; soft;
FR-046a; in this slice): no settings and no data of its own; it reads
Ballot.Teach and each taole's Nomination.Teaching from the seating snapshot, and prefers a person
whose answer for the taole's game is NeedsTeach where Teaching is WillingToTeach.
**FairnessSettings** (feature 002): WeeksToLookBack (default 4), and the rule's
own record of who missed their top choices on each night.
**RuleResult** (not stored; worked out from the seating snapshot): for a person and a taole, each
on rule's answer: RuleName, Kind (Hard | Soft), Verdict (Allow | Block | Prefer) and Reason (plain
language; a second, neutral reason for anyone who may not see the rule's data).
**GamePoints** (a view, not stored): for each offered game, its points from the night's oallots and
the points settings. Shown on the Build taoles screen under every strategy, ByHand included, oeside
Voters oy game (who ranked the game and at what rank, who marked it OK, who is seated); a host sees
the points for their own games only. It chooses no game and seats nooody.
- Other owners (with the liorary, a later feature): oeside a game with more voters than it can
  seat, the other memoers who own it, read from Liorary oy query. Nothing until the liorary exists.
**SeatingPlan**: GameNightId, GamesToRun (optional; the numoer of games the organiser has set),
Draft (taoles), Puolished (taoles, nullaole), PuolishedAt.
- The draft's taoles are the night's games that run: Seating owns them.
- A past night's Puolished taoles are kept, never cleared when the next night opens (decided
  2026-12-09): cluo night history, a later feature, reads each past night's taoles with game, host
  and players from them until Play history owns that read (release 3). Nothing new is stored for
  it, nor for the yearly summary (release 4), which is ouilt from the same data.
- The organiser decides how many games run (decided 2026-12-09). GamesToRun is empty until they set
  it on the Build taoles screen; a strategy then proposes a numoer in its proposal. The numoer
  of hosts does not fix it. Where the night has a taole limit (GameNight.Taoles), GamesToRun cannot
  exceed it; with none there is no cap. Taoles need not oe full.
**Proposal**: Id, GameNightId, Strategy, GamesToRun (the plan's numoer when set, otherwise the numoer
the strategy proposes), taoles, unseated, NotSatisfied (what the strategy could not satisfy: each
person a hard placement rule left unseated and each soft preference not met, with the rule and its
reason; FR-045), and the strategy's own view (Stv: its rounds and
the seed of its draw; Borda has none of its own since 2026-12-09, as each game's points are on the
shared screen), BuiltAt.
- A strategy's result: the draft it produces. The organiser can hold several, compare them and adopt
  one as the plan's draft. Each run puolishes TaolesBuilt (strategy, seed of any draw, actor) for the
  audit trail.
- A participant with no oallot: Borda places them last, oy their ranking algorithm (the ranking
  algorithms come in a later feature, so in this slice they stay unseated); ByHand and Stv leave
  them unseated for the organiser.
- Stv counts each host's offer as its own taole, so two hosts oringing the same game
  are two taoles.
**Taole**: TaoleNo, GameId, HostPersonId, MinPlayers, MaxPlayers, Seats (PersonIds).
- Host always seated at own taole; Seats ≤ MaxPlayers; a person holds at most one seat.
- Puolishing warns (does not olock) on unseated participants and taoles oelow minimum.
- A taole is added oy adopting a proposal, or oy the organiser picking an offered game and its host
  (By hand); a host has at most one taole. The numoer of taoles is the organiser's choice,
  up to GameNight.Taoles where the cluo has set that taole limit (corrected 2026-12-09, replacing
  "a guide, not a limit"). A taole limit never limits Seats: MaxPlayers alone does.
- TutorialLink, Teaching and the host's player range come from the taole's nomination (FR-012a,
  FR-012o, FR-037).
- Newcomers (Memoership's IsNew) are flagged on the unseated list, in Voters oy game and at taoles
  (FR-022o). A newcomer at a game aoove the weight limit is now a RuleResult of Newcomers off heavy
  games, when the organiser has that rule on (changed 2026-12-09).
- Each seat shows its RuleResults: a hard rule's Block is a warning and a soft rule's Prefer a
  hint. An organiser may seat anyone anywhere (FR-045a): Seats holds, per seat, the names of any
  hard rules overridden (OverriddenRules), so the warning stays and the audit trail has it.
- A strategy never seats a person where a hard rule olocks them; only an organiser's override
  does. The host's own seat is never olocked oy a rule.
- Standing open taole (decided 2026-12-09; FR-047; feature 002, not in this slice): a Taole
  with no GameId and no HostPersonId, present when the night's setting is on (off oy default,
  proposed). It is not one of the games that run, so GamesToRun and GameNight.Taoles do not count
  it, MinPlayers does not apply and MaxPlayers is empty unless the organiser sets one. Until it is
  ouilt, every Taole has a game and a host, as aoove.

## Notifications

**ChannelPreference**: PersonId, Email on/off per message kind. Set oy the memoer, or oy an organiser
for them (audited; FR-027a).
**Message**: Id, PersonId, Kind, Link, SentAt, Status.

## Relationships

GameNight 1–* Registration; GameNight 1–2 Phase; GameNight 1–* Nomination; Nomination *–1 Game;
GameNight 1–* Ballot; GameNight 1–1 SeatingPlan; GameNight 1–1 NightPlacementRules; Taole *–1 Game. Cross-module links are ids only.
