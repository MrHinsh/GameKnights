# Data Model: First Slice

**Acceptance baseline (14 December 2026):** [the unified design](../../docs/archive/design.md) and [specification](spec.md) contain the approved requirements. The [decision ledger](decisions-2026-12-13.md) is provenance; the [completion plan](completion-plan.md) tracks delivery. R01/R02 visuals are approved; R03–R24/C01 remain pending. Planned requirements are not implementation or acceptance claims.

One club per deployment, so no entity carries a club id. Each entity belongs to exactly one module.

## People

Current planned field contracts (not implementation claims; migrations preserve existing data):

| Entity.field | Owner / invariant | Implementing task |
|---|---|---|
| Person.PendingNotificationsEmail | People; optional pending destination; never active before confirmation; replacing/clearing invalidates its tokens. Active Person.NotificationsEmail remains until confirmation/explicit removal. | T261 |
| NotificationEmailConfirmation.TokenHash | People; hash only, single-use, bound to PersonId and pending address/version; never exposed in audit. Expiry/resend values are design details to specify before implementation, not invented limits. | T261 |


**Person**: PersonId, DisplayName (unique, case-insensitive, trimmed, 1–40 chars), Kind
(NameOnly | Account), Email (Account only, verified; empty for an account whose provider didn't verify it, CA-C1), Identities (provider + subject), CreatedAt.
- **SignInIdentity and NotificationsEmail** (decided by Martin 2026-12-11, FR-027b, M120, T251): an
  Account is identified by its SignInIdentity (the Auth0 provider and subject, in Identities), never
  by email; MCP tokens carry no email. The sign-in is shown read-only on `/me` and never changed on
  the site. **NotificationsEmail** (optional) is where emails go, separate from the SignInIdentity;
  the member sees and changes it on `/me` (`PUT /api/me/notifications-email`). It defaults to the
  verified email Auth0 gives at first sign-in, if any; the Email above is optional sign-in display
  and default-address provenance, never an account-matching or automatic identity-linking key.
  The explicit test-only verified-email prelink exception is FR-038d, below.
  **NotificationsEmailConfirmed** (bool) records whether the address was confirmed
  by a link (Q05, approved 2026-12-13); the first-sign-in address verified by Auth0 counts as confirmed.
  NotificationsEmail is the active confirmed destination. A pending replacement does not overwrite it.
  Without SMTP, replacement remains pending. Organisers see status only, not either address (Q06).
  Imported addresses remain unconfirmed. Notifications reads only the active confirmed destination.
- A NameOnly person requires only DisplayName for identity/participation. Approved optional profile/import data can also be held without account ownership. Imported contact addresses are pending and private: no normal email or automatic confirmation send occurs. Normal sign-in/explicit claim must establish an account owner before they can request confirmation/activate that address; possession of an email confirmation never creates sign-in ownership. Imported preferences grant no device subscription or account access. Merge (organiser): NameOnly → Account keeps the Account's
  PersonId and publishes PeopleMerged so every module repoints its rows.
- **Self-merge** (decided 2026-12-10, FR-006a, T234): a signed-in member may merge one NameOnly
  person into their own Account, once, by the same rules (the account's entries win; audited, the
  member as actor); only a NameOnly person can be claimed. Whether the account has had the step
  ("linked", or "None of these, I'm new") is kept on the Account: `ClaimStepDoneAt` (when it answered),
  `ClaimedPersonId` (the NameOnly person it claimed, cleared by an undo) and `ClaimNoticeDismissed` (an
  organiser took the dashboard line away). A self-merge records `NameClaimed`; an organiser's undo records `NameClaimUndone`,
  both in the audit trail like the organiser merge (NM-29). Undo is full (option A, decided 2026-12-10, "At
  no time lose anything"): every module that changes data on `PeopleMerged` keeps a **MergeRecord** in its
  own schema (`Id`, `Kind` (which handler), `From`, `To`, `Payload` (JSON), `At`, `UndoneAt`): a snapshot
  of every entry it moved and of every entry that lost a clash to the account's own, so `NameClaimUndone`
  puts everything back exactly as it was. GameNights keeps both people's registrations per night;
  Membership the ended membership and whether the account joined by the merge; Selection the moved
  ballots, the losing ballots whole and the repointed nominations; Seating each touched table's host and
  seats, and the Keep-apart and newcomer values as they were. A person claims one name only; any other name-only entries of theirs are merged by an organiser from Members (decided 2026-12-10, NM-33).
- **Test link to a scenario person** (test data only; decided 2026-12-10, FR-038d, T239): seeding a
  test site pre-links a listed scenario person to a tester's email, or to an Auth0 user id given in
  the private test accounts file. The link stores the Auth0 subject (sub) in the person's Identities
  (provider Auth0 + subject), set on the first sign-in with a verified email or at seed time when
  the sub is given; the link is found by the sub from then on, so it survives an email change and a
  re-seed. The role given is the one listed. Never used for a real club's accounts.
- **The club link for Nights** (decided 2026-12-10, FR-055a, T228): nothing is stored on the
  account. A deployment has one club, so for a signed-in member the app resolves the club's current
  link itself (after a reset, the new one, ClubLinkVersion), and the header's Nights opens `/n/{link}`.
- **BggUsername** (optional member field; added 2026-12-10 with board 22, My account, approved;
  confirmed 2026-12-10 with its purpose): a member sets or clears it on `/me` (M110, T237). It is
  used (decided by Martin 2026-12-10) to: (1) fill the Collection page (board 21) with the games
  members own on BGG, read from each member's BGG collection, each game showing who owns it (M112,
  T236); (2) read each member's BGG "want to play" list, stored in Library, not Tastes (decided 2026-12-11): a member sees their own (M114, T240), and a
  host, when hosting (board 7), sees for each game how many members want to play it and which (M115,
  T241). The list of uses is open: more may follow. A member with no username is not counted.
  Reading BGG follows the existing refresh and cache rules (docs/archive/design.md, Sync and BGG's rate
  limits: the nightly staggered sync, details stale after 7 days). Board 22 also mentions
  GeekMarket listings, a later release. The want-to-play sums for hosts are slice 1, read-only from
  BGG (NM-34); Q11 defers the member's own list to later scope; it requires a BGG username. Optional own username entry is Slice 1; host counts remain Slice 1.
- **BgaUsername** (optional member field; decided 2026-12-10): a member's Board Game Arena
  username, set or cleared on `/me` (M116, T242), for planning online games. Planning happens outside
  the app: the field is stored and nothing else is built for online games now (NM-36); board 22
  v2 shows it (approved 2026-12-10).

## Membership

Portable export and full recovery have distinct shapes: full backups retain account bindings, subscriptions and durable state excluded from portable JSON. Unsaved theme preview is browser state; sign-in readiness and authorised tool catalogue expose no credentials.


Current planned field contracts (not implementation claims; migrations preserve existing data):

| Entity.field | Owner / invariant | Implementing task |
|---|---|---|
| BackupSchedule.Frequency / Day / LocalTime / TimeZone / KeepDays | Membership; default Weekly/Tuesday/03:00/club time zone/30; existing retention constraint 1–365 retained. Calculate due instant through timezone/DST rules without duplicate runs. | T264 |
| RecoveryRun.Id / State / PreRestoreBackupId / Readiness / Result | Membership recovery workflow with host ports; Id is the returned restoreId. Status journal must survive replacement of the restored store through a driven recovery adapter, remain operator-authorised, and prove post-restore access in preflight. Preflight→backup→maintenance→restore→verify→ready or recoverable failure; no normal writes during restore. Complete app files/database plus external recovery manifest/procedure; secrets remain in approved stores. | T264 |
| PortableClubDocument.FormatVersion / ExportedAt | Export composition; versioned JSON, UTC timestamp/filename; game references support BGG/custom and historical/current links. Profiles/contact/preferences portable; identities/subscriptions/secrets excluded. Additive import preserves existing values/settings and makes imported addresses pending. | T257 |
| AuditEntry.Origin / Before / After / Visibility | Membership projection from owning facts; readable screen/API/MCP origin alongside existing actor channel (OpenLink/Proxy/System etc.). Redacted contact/secrets; keep-apart names only behind organiser detail authorisation. Origin is not inferred by rewriting existing actor Channel values. | T263 |


**ClubSettings**: Name, DefaultVenue, ClosingTime, TimeZone (default Europe/London), AverageTableSize (4),
TeachAllowanceMinutes, Theme (neutral | ssbg; each theme's colours are its block in `app.css`, with
its `theme.json` and logo in `wwwroot/themes/<theme>/`, not data), DefaultSelectionMode (a SelectionMode; default the Democracy preset), Cost (optional text, shown on the
public welcome page as a fact, for example "Free") and MapLink (optional address) (decided by Martin 2026-12-11, "Take recommendations"; M118, T247).
- Club values are defaults only: each series and game night starts from them and can override them.
- ClubSettings also holds ClubLinkVersion (default 1; decided 2026-12-09): the club's one link is a
  signed token naming this version. Resetting the link bumps it, so the old link and every attendee
  cookie bound to it stop working; it publishes ClubLinkReset. Version 1's token is the invite token
  already shared, so the migration that added it left a working link at once. There is no closing it.
**WelcomeContent** (decided 2026-12-10, FR-001e, M117, T246): the public welcome page's (board 23)
text and links, edited by organisers in Club settings (decided by Martin 2026-12-10, "accept recommendations"). Markdown (the page's text, as markdown) and
Links (an ordered list, each a Label and an Address). The links drawn on board 23 stand in for the
configured ones. Built (T246): Membership owns it, on the club settings (`WelcomeMarkdown`, and `WelcomeLinks` stored one per line as the label, a tab and the address); empty Markdown shows the starting text. `Cost` (up to 80 characters, one line) and `MapLink` (an `https:` or `http:` address) are optional, empty when not set (migration `WelcomeCostAndMapLink`, 2026-12-11). An Address is `https:`, `http:` or `mailto:`; at most 20 links, labels up to 80 characters, Markdown up to 8,000. A change is saved like any club settings change; whether it is audited is not decided.
**Membership**: PersonId, Role (Member | Organiser), Status (Active | Suspended), JoinedAt, IsNew
(the newcomer mark: automatic for the first N game nights of the member's person record, and an
organiser can mark or unmark anyone; FR-022b), NewcomerOverride (None | MarkedNew | MarkedNotNew,
the organiser's choice, which outranks the automatic flag).
- ClubSettings also holds NewcomerNights (N; default 3). The weight limit that was here,
  NewcomerWeightLimit, moved on 2026-12-09 to the placement rule Newcomers off heavy games (see
  Seating); its default stays 3.0.
- The newcomer mark is shared data, kept only here: both newcomer placement rules and the Build
  tables screen read it by query. It is a hint for placement rules and never blocks the person.
- N is counted by attendance; until check-in is built, by the nights the person registered for
  (decided 2026-12-09).
- Known limitation: a NameOnly person is recognised by the device cookie and their name. One who
  types their name afresh on a new device becomes a new Person and so IsNew, a false positive;
  picking their name from the list matches the existing Person. An organiser can mark them not new
  or merge the duplicate. An Account person is always matched to their own record.
- Keep-apart pairs are not Membership data (decided 2026-12-09): they are the Keep-apart pairs
  rule's, in Seating.
- An organiser cannot open or change another member's settings (FR-027a, withdrawn 2026-12-10,
  NM-35; removed in T243); settings are the member's own. Organisers acting for name-only members
  (proxy sign-up, merge) are unchanged.
- At least two active organisers once a second exists; the last two cannot be demoted.
**AuditEntry**: Id, At, ActorPersonId (nullable for the club link), Channel (SignedIn | OpenLink |
Proxy | System), Action, Subject, Before, After.

## Games

**Game**: GameId, BggId (unique when present; a game not on BGG has none, FR-012d, decided 2026-12-10), Name, ImageUrl, MinPlayers, MaxPlayers, BestPlayers,
PlayingTimeMinutes, Weight, BggRating, GameTypes, FetchedAt; for a game not on BGG also Link and its host
(the person who added it).
- Stale after 7 days; refreshed by the worker, never on page load.
- A game not on BGG (NM-28, answered 2026-12-10, T232): Name, MinPlayers, MaxPlayers and
  PlayingTimeMinutes required; Weight, Link and ImageUrl optional; no BggRating or BestPlayers. It
  is kept in the club's games for anyone to nominate again, only its host edits it, and the
  refresh worker skips it. With no Weight, a placement rule that uses weight does not apply to it.
- GameTypes (added 2026-12-11, FR-013, FR-018a, T248; boards 32 and 32b approved 2026-12-11): a set of game
  types, BGG's subdomains. For a BGG game it is read with the rest of the cached data from the BGG
  thing `stats=1` ranks whose `type="family"`, by subdomain name: strategygames → Strategy,
  thematic → Thematic, wargames → Wargames, familygames → Family, partygames → Party, abstracts →
  Abstract, cgs → Customizable, childrensgames → Children's; any other family rank is ignored. An empty
  set shows as "Unclassified". For a game not on BGG it is optional and set by whoever adds or edits
  it. It is a filter field of the shared game finder, indexed like the other filter fields. As built
  (f6f8f32): Library's `Game.GameTypes`, values Strategy, Thematic, Wargames, Family, Party, Abstract,
  Customizable, ChildrensGames, stored as JSON in one column (migration `20261211115914_GameTypes`, which
  makes every cached BGG game due for a refresh) and filtered in memory, not indexed (plan.md, open questions).

## GameNights

**NightView.EstimatedTableSize** (derived, not stored; Q44; T267) is the optional positive numeric estimate shared by existing HTTP night responses and `get_night`. Omit/null when no meaningful estimate is supported by attendance/applicable game and night configuration; captured target-four is a soft input, not a seat promise. API read composition combines owning query projections without reversing module dependencies. R24 demonstrates low/populated states.


> **Decided 2026-12-09 (no registration phase; phases belong to the mode).** Signing up and voting
> are one act, so a series and a night have no registration window: `RegistrationCloses` and
> `RegistrationClosedAt` below are as built and are to be removed (T197). A person can add their
> name while the mode lets them (in Democracy, from the Host call on, and late after Voting closes: decided 2026-12-10,
> NM-8); organisers can add anyone at any time. How each phase closes is part of the night's
> SelectionMode (Selection), not a field of the series or night. The club's default selection mode
> is Selection's to store (as built it is on Membership's ClubSettings; T100). Tables, the table
> limit, is none by default (as built the club default is 12; T202).
>
> **Decided later on 2026-12-09 (plan.md section 4i).** ClubSettings holds no usual weekday or start
> time and no built-in time zone, times or teach allowance (asked at first run; T206); a series and
> a one-off night carry their own day and times. Overridden in part (Martin, 2026-12-10, overriding T206): ClubSettings has an optional MeetingDay and StartTime again (none by default; migration ClubUsualNightAndStartTime), the starting day and time for a new series or one-off night. ClubSettings.ScoringMethod, SeatingApproach and
> Allocator, and the Suspended membership state, are removed (T207). The BGG token is not data: it
> is in Key Vault. Ballot: a ballot may hold no ranked game (minimum ranks no longer refuses a
> sign-up; T205). Nomination.Preferred is set only by the host. NewcomersOffHeavyGamesSettings.
> WeightLimit blocks at the limit and above. SeatingPlan keeps the last 6 proposals. SQLite is the
> one database (T211).
>
> **Decided 2026-12-10 (plan.md section 9, NM-1 to NM-23).** Membership gains a **system admin**
> role (NM-1): held by whoever ran first run and by the people a system admin names; it opens the
> System admin area. A system admin may also be an organiser and a member who takes part; how the
> role is stored beside Role is not decided (T212). ClubSettings.TeachAllowanceMinutes is optional:
> left empty at first run, no allowance is added (NM-23); no start time falls back to 19:00 (the
> series start time is asked at first run). Registration: a person can add their own name during
> the Host call and after Voting closes; sign-up does not close when Voting closes, and a late
> sign-up has no Ballot (NM-8). A Nomination signs its host up: the host has a Registration for the
> night and the nominated game counts as one of their picks (NM-9). After Voting closes an
> organiser, not the host, may change Nomination.MinPlayers, MaxPlayers and Expansions (NM-22).
> Placement rules are renamed **Policies** (NM-16): PlacementRuleList and NightPlacementRules below
> keep their built names until T222 renames them; there are Club policies and Night and series
> policies, which take the club's default and may differ. Decided 2026-12-10 (board 18, FR-044a):
> a series and a night each have their own policy list, which inherits its parent's until changed
> and a night freezes its policies when it opens; it holds which policies are on and their settings, while
> Q01 now freezes the opened night's policy order and settings (rule-owned data is captured when a proposal is built); organisers may explicitly change that night (T258). "Table teach" (Players who need a teach
> at teaching tables) is on or off by default as the club's policy sets it, and a host may override
> it for their own table (NM-14; set by `PUT /api/game-nights/{id}/nominations/{nid}/table-teach`, T221; stored on the nomination as TableTeach, null following the club's policy). The "closes
> soon" lead time becomes up to 3 reminders, each with its own lead time and its channels (browser
> notification, email or both) (NM-13); browser subscriptions and channel preferences are implemented (see Notifications below); Q03 approves name-only per-browser opt-in without granting account identity; revised contract/design implementation remains pending. Organisers
> are not flagged as newcomers automatically (NM-18). Backups are blobs in the blob container
> named by `Database__BackupContainer`, taken by a scheduled worker (NM-4, T213), named `backup-<UTC time>-<scheduled|taken|before-restore>[-<person id>].db`; the schedule is `schedule.json` beside them (T195). No table holds them. The host
> selection strategy Volunteer is renamed "Open host call" (NM-12, T219).

> **Decided 2026-12-10 (plan.md section 9, NM-21, NM-24 to NM-27).** The system admin role lives in
> Membership; there is always at least one system admin, and every change to the role is audited
> (NM-24; how it is stored beside Role is still T212's). Browser notifications are slice 1 (NM-25):
> the 3 "closes soon" reminders default to lead times of 12 hours, 5 hours and 1 hour; Q02 defaults each to email and browser, respecting preferences; subscriptions are held by Notifications and associated with the eligible account or name-only participant;
> the approved board 19 controls device opt-in. Q03 now approves accountless per-browser opt-in; implementation remains pending. Backups are slice 1 (NM-26): how often they run and how long they
> are kept is a club setting the system admin chooses (plan.md S60); SSBG's values are weekly on
> Tuesday, kept 30 days; Q04 now makes Weekly Tuesday03:00 club-local/30days the configurable product default. As built (2026-12-10,
> T212, T227): the role is **Membership.IsSystemAdmin** (bool, beside Role; migrations
> `SystemAdminAndOptionalTeachAllowance` and `FirstRunPersonIsSystemAdmin`, which marks the first-run
> person), changed through `IManageSystemAdmins` and audited as **SystemAdminChanged** (PersonId,
> IsSystemAdmin, Actor); only a member with an account can hold it, and the last one cannot be
> removed. Each club export download is audited as **ClubDataExported** (Actor, FileName); the
> export itself stores nothing (T194). The strategy id of Open
> host call is `open-host-call` at every layer (NM-27): a data migration rewrites stored
> SelectionMode snapshots and nights holding `Volunteer`. A night's Phases come from its selection
> mode, never from its strategies (NM-21).

**GameNightSeries**: Id, Name, RRule (any iCalendar recurrence, e.g. weekly Monday 19:00; as built every 1 to 8 weeks on a weekday, or monthly on a weekday: WeekOfMonth 1 to 4, or -1 for the last), SkippedDates (each with an optional Reason, e.g. "Christmas week"; as built `Skipped` and `SkipReasons`), Venue (optional;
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
  settings, the placement rules that are on and their order, and the analyses offered).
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
- Decided 2026-12-09 (FR-048; not built; it comes after the first slice): where the club
  turns on the Maybe answer (ClubSettings.MaybeAnswer, bool, off by default; name proposed), a registration
  will carry an Answer (Going | Maybe | CantMakeIt) in place of Withdrawn. Decided 2026-12-09:
  only Going counts against Capacity, towards the hosts drawn and for seating, and only Going
  votes and nominates (a Maybe does neither); a Maybe can become
  Going while places remain; CantMakeIt is what withdrawing records. A migration will read every
  stored registration as Going, or CantMakeIt where Withdrawn is set, so nothing is lost.

## Selection

Ballot.Ranks is the persisted ordered list for R01. Unsaved reorder/cancel and filter visibility are client state; no extra domain fields or opening-time snapshot are introduced.


Current planned field contracts (not implementation claims; migrations preserve existing data):

| Entity.field | Owner / invariant | Implementing task |
|---|---|---|
| PhaseReminder.MinutesBefore / Channels | Selection mode configuration; up to three independently configured positive lead times using existing schedule validation; defaults 720/300/60, Email+Browser each. No manual-close reminders. Snapshot for the night. | T259 |


**SelectionMode**: PresetName (optional), and for each stage the strategy name and its typed settings:
HostSelection (OpenHostCall, id `open-host-call`, stored as `Volunteer` until T219's migration | Raffle), GameOffering (HostPicks | Curated), ParticipantChoice
(RankedChoice | None), TableBuilding (the strategies offered, from ByHand | Borda | Stv |
PlayersClaimSeats, and which is the default). Strategies are resolved by name from each module's
registry; an unbuilt strategy is listed as unavailable. This slice builds OpenHostCall, HostPicks,
RankedChoice, ByHand, Borda and Stv (Stv moved into this slice on 2026-12-09): Raffle, PlayersClaimSeats (Sortition's strategies) and Curated
are feature 002, named here so the seams fit them. Checked for compatibility when saved: a
ballot type rules out only the table building strategies that need a different ballot (Borda and Stv
need RankedChoice; ByHand takes any ballot or none; PlayersClaimSeats needs none). Stv is not ruled
out by MaxRanks; with MaxRanks of 3 or fewer it carries a warning.
**Phase**: GameNightId, Kind (a phase name declared by the night's selection mode, never by a strategy
(NM-21): Democracy declares HostCall then Voting; later modes may declare Raffle, HostPick, Claiming), OpensAt, Closes (Manual, default | Scheduled), ClosesAt (empty when Closes is
Manual), State (Pending | Open | Closed).
- Pending → Open → Closed; organiser may close early, extend, or reopen until TablesPublished.
- Decided 2026-12-09: each series and night chooses, per phase, Manual (the organiser closes it; the
  default and SSBG's way) or Scheduled (a weekday and time on a series, a date and time on a one-off
  night). A Manual phase has no deadline and the minute worker never closes it; a phase that follows
  another opens when that one closes. No close time is a built-in default.
**Nomination**: Id, GameNightId, HostPersonId, GameId, Preferred (bool), MinPlayers, MaxPlayers
(default BGG's range; the host may change them, FR-037), Expansions (list of BggId or free-text name),
CopyOwnerPersonId, TutorialLink (optional URL; FR-012a), Teaching (WatchVideo, default |
WillingToTeach | MustWatchVideo; shown as "Watch a video", "Willing to teach" and "Must watch a
video"; FR-012b), Channel, IsProxy, Withdrawn.
- Teaching is a suggestion only (decided 2026-12-09): nothing is refused or blocked because of it,
  and TutorialLink stays optional under every value. The host sets it, or an organiser for them.
- At most N (default 3) active nominations per host; exactly one Preferred when any exist.
- The host may be a NameOnly person (decided 2026-12-09): they nominate through the club link, or an
  organiser nominates for them (IsProxy). Changes through the club link are refused for Account
  persons, as for registrations and ballots.
**Ballot**: GameNightId, PersonId, Ranks (ordered GameIds, 1..K, default K 3), Ok (set of GameIds),
No (set of GameIds), Teach (for each listed GameId, NeedsTeach | KnowsGame; a game with no entry
is unanswered, the default; shown as "Needs a teach" and "Knows the game"; FR-016d), Channel,
IsProxy, UpdatedAt.
- Teach (decided 2026-12-09) holds entries only for games in Ranks or Ok; an entry goes when its
  game leaves the ballot or its nomination is withdrawn. Optional: a ballot saves with none. Only
  the voter sets it (or whoever enters their ballot for them, as their proxy or through the club
  link); the system never writes it. It changes no points. Read by the voter, organisers and
  Seating; a host gets only a count for their own games.
- Nothing is stored for the play data offer (FR-016e, later releases): it is read from Play history
  and, where linked, BGG plays when the vote screen is shown.
- A game appears in at most one of Ranks, Ok, No. Editable until Voting closes (organisers any
  time). Votes on a withdrawn nomination move up: later ranks shift forward.
- A host's ballot defaults to their own nominations, preferred first; the host can replace them with
  any offered games (voting for their own is not required).
- No free-text comment is stored (decided 2026-12-09): special arrangements go by private message
  to the organiser, outside the app.
- Collected only: Selection scores nothing and chooses no games. Ballots are assessed at table
  building, by Seating, which also works out each game's points for the Build tables screen and for
  hosts (see GamePoints).
- On a night that starts as Stv Ok and No are not collected: the ballot is the ranked
  list of wanted games only. On ballots collected for another strategy, Stv ignores No and counts Ok as an equal choice after the ranked ones, split equally across the Ok games still running (FR-019b, decided 2026-12-14).
ScoreResult was removed on 2026-12-09: Selection keeps no scores and no games that run. See Seating.
**RaffleVolunteer** (feature 002; the Raffle host selection strategy's own data, not built in this
slice): PersonId, VolunteerAsTableHost (bool, default off; shown as "Volunteer as Table Host"),
SetBy, Channel. The member's opt-in to the host raffle (decided 2026-12-09; it was "Volunteer as
Table Lead" and a club-wide profile switch). It exists only while the club uses Raffle; a member
with an account sets it on their profile, a NameOnly person on the club link, or an organiser for
either (proxy, audited).
- Raffle's tickets (feature 002) are shown (decided 2026-12-09; FR-049): each member reads their own
  count, and once the draw is done every entrant's count as it stood at the draw, which Raffle keeps
  with the draw so the page and the audit trail agree (proposed, to confirm).

## Seating

**SeatingSnapshot.RuleData** is owned by Seating and captured from rule-owned data when a proposal is built (T157/T258), not frozen when the night opens. Keep-apart pair edits may therefore affect a newly built proposal, never mutate an existing immutable proposal input. This preserves design.md Scope; Q01 changes policy order timing only. Frozen night policy settings are distinct from those live-at-build facts.


Current planned field contracts (not implementation claims; migrations preserve existing data):

| Entity.field | Owner / invariant | Implementing task |
|---|---|---|
| NightPlacementRules.Order / Settings | Seating; freeze enabled list/order/settings at opening, not live club-settings fallback. Explicit night overrides/reset behaviour audited; Q01 protects order from parent reordering. | T258 |
| PreferTableSizeSettings.TargetPlayers / On / Order | Later release, not slice 1 (2026-12-14): the optional "prefer tables of at least N" soft policy; TargetPlayers is the minimum N set by the club, host counted once, configurable/snapshotted. Supported/recommended game counts, host ranges and stronger policies outrank it; organiser may override. Existing ClubSettings.AverageTableSize alone is not this policy. | T268 |


**TableBuildingSettings** (snapshot per night): Offered (strategy names) and Default, both read from
Selection's settings snapshot (Democracy: ByHand, Borda and Stv offered, ByHand the default, decided 2026-12-09 in place of the same
day's earlier Borda default; Stv is in this slice, decided later that day), and Seating's own settings: points per
rank (3, 2, 1; lower ranks 0) and for OK (0.5), SSBG's confirmed Vote Stats values, which another
club may change. The club's values are the defaults; the organiser can customise them for a night,
and the night's values are part of this snapshot (decided 2026-12-09; FR-021a). The Build tables
screen's points and Borda both use the night's values.
**TablesBuild** (Build tables History, T280, M138; approved 2026-12-14): Id, NightId, At, By (person), Method (ByHand | Borda | Stv | Restore), SeatedCount, ProblemCount, Draft (the full draft: tables, games, seats, unseated), RestoredFrom (TablesBuild Id, when Method is Restore).
- A new TablesBuild is written each time a method is run, the draft is cleared, or a build is restored; restore makes its Draft the current draft and is audited. Every TablesBuild is kept forever, never purged or expired, and survives every deployment (NM-42; Martin, 2026-12-14: "Once live at no time through deployments is the history to be lost"). Restore is allowed after publishing and needs a re-publish; each restore writes a new TablesBuild.
**PlacementRuleList** (decided 2026-12-09; FR-043): the organiser's standing list: for each
placement rule, RuleName (KeepApart | NewcomersOffHeavyGames | NewcomersAtTeachingTables; Fairness
in feature 002), On (bool), its place in the order, and the rule's typed settings. Rules are
resolved by name from Seating's registry; an unbuilt rule is listed as unavailable.
- Set by an organiser in the organiser's admin section. Decided 2026-12-09: on a new deployment
  the three built rules are on, in the order above.
- **NightPlacementRules** (snapshot per night): the list the night uses. Copied from the standing
  list when the night opens; an organiser can override it for that night (which rules are on, and
  their order). Each rule's own data is not snapshotted: it is read when tables are built.
- Every change publishes PlacementRulesChanged for the audit trail.
**KeepApartPair** (the Keep-apart pairs rule's data): Id, PersonA, PersonB, AddedBy, AddedAt.
- Unordered and unique; a person cannot be paired with themself. Organisers only: no member, host
  or club link caller ever reads it, and a reason shown to them never names the pair.
- Handles PersonDeleted (removes the person's pairs) and PeopleMerged (repoints them).
**NewcomersOffHeavyGamesSettings**: WeightLimit (BGG weight, default 3.0). The rule keeps no data of
its own: who is new comes from Membership's newcomer mark, the game's weight from Games and the
person's ranks from their ballot, all in the seating snapshot.
**NewcomersAtTeachingTables**: no settings and no data of its own; it reads the newcomer mark and
each table's Nomination.Teaching from the seating snapshot. It does not prefer a table for a
newcomer whose Ballot.Teach says KnowsGame for its game (FR-046a).
**NeedsATeachAtTeachingTables** (the rule Players who need a teach at teaching tables; soft;
FR-046a; in this slice): no settings and no data of its own; it reads
Ballot.Teach and each table's Nomination.Teaching from the seating snapshot, and prefers a person
whose answer for the table's game is NeedsTeach where Teaching is WillingToTeach.
**FairnessSettings** (feature 002): WeeksToLookBack (default 4), and the rule's
own record of who missed their top choices on each night.
**RuleResult** (not stored; worked out from the seating snapshot): for a person and a table, each
on rule's answer: RuleName, Kind (Hard | Soft), Verdict (Allow | Block | Prefer) and Reason (plain
language; a second, neutral reason for anyone who may not see the rule's data).
**GamePoints** (a view, not stored): for each offered game, its points from the night's ballots and
the points settings. Shown on the Build tables screen under every strategy, ByHand included, beside
Voters by game (who ranked the game and at what rank, who marked it OK, who is seated); a host sees
the points for their own games only. It chooses no game and seats nobody.
- Other owners (with the library, a later feature): beside a game with more voters than it can
  seat, the other members who own it, read from Library by query. Nothing until the library exists.
**SeatingPlan**: GameNightId, GamesToRun (optional; the number of games the organiser has set),
Draft (tables), Published (tables, nullable), PublishedAt.
- The draft's tables are the night's games that run: Seating owns them.
- A past night's Published tables are kept, never cleared when the next night opens (decided
  2026-12-09): club night history, a later feature, reads each past night's tables with game, host
  and players from them until Play history owns that read (release 3). Nothing new is stored for
  it, nor for the yearly summary (release 4), which is built from the same data. The past night
  page (`/past-nights/{date}`, decided 2026-12-11, T235) reads the same tables.
- **Stats** (decided 2026-12-11, T249): club stats and each member's stats are stored per year and
  for all time, and recomputed when what they depend on changes (tables published or republished, a
  night imported, people merged or a merge undone, a night cancelled); a finished year is recomputed
  only when one of those touches it, and reads never compute. Each stored set keeps when it was last
  updated. Which module owns the store is not decided.
  - Your weight (approved 2026-12-11, T249): needs the weight (Game.Weight) of every game run and
    each member's tables (published seats), per year and all time; stored per member are the
    average weight, the monthly averages and the percentile among members, with the club's average.
    A game with no weight is left out.
  - My collection stats (decided 2026-12-11, T253): stored per member, per year and all time, from
    the member's BGG collection, published tables, nominations and ballots, and the want-to-play
    lists; also recomputed when a BGG collection or want-to-play list is read again. What the model
    has and lacks for them:
    - Per-member want-to-play marks: in the model (BggUsername use 2, stored in Library; T240, T241).
    - Vote points per nomination: in the model as the GamePoints view over each night's stored
      Ballots; nights imported without ballots have none.
    - Game requests: open. Nothing in the model records a member asking for a game.
    - Host games accepting a pre-filled game: open. No route, field or operation opens Host games
      with a game filled in.
- The organiser decides how many games run (decided 2026-12-09). GamesToRun is empty until they set
  it on the Build tables screen; a strategy then proposes a number in its proposal. The number
  of hosts does not fix it. Where the night has a table limit (GameNight.Tables), GamesToRun cannot
  exceed it; with none there is no cap. Tables need not be full.
**Proposal**: Id, GameNightId, Strategy, GamesToRun (the plan's number when set, otherwise the number
the strategy proposes), tables, unseated, NotSatisfied (what the strategy could not satisfy: each
person a hard placement rule left unseated and each soft preference not met, with the rule and its
reason; FR-045), and the strategy's own view (Stv: its rounds and
the seed of its draw; Borda has none of its own since 2026-12-09, as each game's points are on the
shared screen), BuiltAt.
- A strategy's result: the draft it produces. The organiser can hold several, compare them and adopt
  one as the plan's draft. Each run publishes TablesBuilt (strategy, seed of any draw, actor) for the
  audit trail.
- A participant with no ballot: Borda places them last, by their ranking algorithm (the ranking
  algorithms come in a later feature, so in this slice they stay unseated); ByHand and Stv leave
  them unseated for the organiser.
- Stv counts each host's offer as its own table, so two hosts bringing the same game
  are two tables.
**Table**: TableNo, GameId, HostPersonId, MinPlayers, MaxPlayers, Seats (PersonIds).
- Host always seated at own table; Seats ≤ MaxPlayers; a person holds at most one seat.
- A table's player count always includes its host, once, never twice (decided 2026-12-11): the host
  and 3 others is 4 players. Every view of a table, seat count or player range counts this way.
- Publishing warns (does not block) on unseated participants and tables below minimum.
- A table is added by adopting a proposal, or by the organiser picking an offered game and its host
  (By hand); a host has at most one table. The number of tables is the organiser's choice,
  up to GameNight.Tables where the club has set that table limit (corrected 2026-12-09, replacing
  "a guide, not a limit"). A table limit never limits Seats: MaxPlayers alone does.
- TutorialLink, Teaching and the host's player range come from the table's nomination (FR-012a,
  FR-012b, FR-037).
- Newcomers (Membership's IsNew) are flagged on the unseated list, in Voters by game and at tables
  (FR-022b). A newcomer at a game above the weight limit is now a RuleResult of Newcomers off heavy
  games, when the organiser has that rule on (changed 2026-12-09).
- Each seat shows its RuleResults: a hard rule's Block is a warning and a soft rule's Prefer a
  hint. An organiser may seat anyone anywhere (FR-045a): Seats holds, per seat, the names of any
  hard rules overridden (OverriddenRules), so the warning stays and the audit trail has it.
- A strategy never seats a person where a hard rule blocks them; only an organiser's override
  does. The host's own seat is never blocked by a rule.
- Standing open table (decided 2026-12-09; FR-047; feature 002, not in this slice): a Table
  with no GameId and no HostPersonId, present when the night's setting is on (off by default,
  proposed). It is not one of the games that run, so GamesToRun and GameNight.Tables do not count
  it, MinPlayers does not apply and MaxPlayers is empty unless the organiser sets one. Until it is
  built, every Table has a game and a host, as above.

## Notifications

Current planned field contracts (not implementation claims; migrations preserve existing data):

| Entity.field | Owner / invariant | Implementing task |
|---|---|---|
| PushSubscription.PersonId / BrowserId / RevokedAt | Notifications; many active subscriptions per account or NameOnly person. BrowserId identifies the subscription/device, not sign-in ownership. Validated attendee capability required for name-only changes; only current browser revoked on sign-out. | T260 |
| OrganiserMessage.Subject / BodyMarkdown / Audience | Notifications; plain-text subject, safe Markdown body, no attachments; audience kind AllMembers, NightAttendees or Individuals with relevant night/person IDs. Server validates actor/audience. Input limits and supported Markdown subset require explicit contract values before implementation. | T262 |
| OrganiserMessage.Id / PreviewVersion / Actor / CreatedAt | Notifications; explicit reviewed send, stale-audience handling and idempotency; audit does not disclose contact addresses. | T262 |
| MessageDelivery.MessageId / PersonId / Channel / SubscriptionId / Status | Notifications; durable outcome and deduplication per logical recipient/channel/device, multiple browsers independent. Recovery/retry cannot silently repeat sends. | T262, T264 |


**ChannelPreference**: PersonId, Email on/off per message kind, and the kinds wanted as a browser notification (BrowserOn; none by default). **PushSubscription**: Id, PersonId, Endpoint, P256dh, Auth, CreatedAt: one per browser a member turned notifications on in; removed when the push service says it is gone. The "closes soon" reminder is three kinds, one per reminder (VotingClosesSoon, VotingClosesSoon2, VotingClosesSoon3). Set by the member only (audited;
FR-027b; organisers cannot edit personal preferences). Emails go only to the member's People NotificationsEmail (FR-027b); with none, no email is sent.
**Message**: Id, PersonId, Kind, Link, SentAt, Status.

## Relationships

GameNight 1–* Registration; GameNight 1–2 Phase; GameNight 1–* Nomination; Nomination *–1 Game;
GameNight 1–* Ballot; GameNight 1–1 SeatingPlan; GameNight 1–1 NightPlacementRules; Table *–1 Game. Cross-module links are ids only.
