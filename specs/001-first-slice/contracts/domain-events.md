# Domain Events: First Slice

**Contract baseline:** [Approved decisions](../decisions-2026-12-13.md) and the contracts below express the unified design/specification. Existing “Built” rows describe historical code only. New/changed operations are not implemented by this documentation change. R01/R02 are visually approved; other changed layouts remain individually approval-gated.

Published through each module's outbox, handled idempotently. Every auditable event carries
`actor` and `channel` (SignedIn | OpenLink, the club link | Proxy | System); Membership writes them to the audit
trail.

Event requirements follow the [reconciled baseline](../reconciliation.md): account identity is
provider/subject (FR-027b), while FR-038d test prelinks remain an explicit exception. An obsolete
same-email production identity join must not be inferred from historical account events. Dated
implementation notes below describe their named revision, not present acceptance. Publication
locks Selection phases; it does not close registration or prevent late signup.

| Event | Publisher | Payload | Handlers |
| --- | --- | --- | --- |
| NameOnlyMemberAdded | People | personId, displayName | Membership |
| PeopleMerged | People | fromPersonId, toPersonId | all modules holding person ids |
| NameClaimed, NameClaimUndone (decided 2026-12-10, FR-006a, NM-29, T234) | People | a member's own self-merge (the member as actor), and an organiser's undo of it; both recorded in the audit trail like the organiser merge; NameClaimed gives organisers a dashboard line and an email through Notifications | all modules holding person ids; audit; organisers' notice |
| RoleChanged, ClubSettingsChanged | Membership | changed values | Notifications (audit only) |
| GameNightOpened | GameNights | gameNightId, seriesId (empty if one-off), date, closing time, venue, tables (the table limit; empty when the night has none, the default), capacity (empty when the night has no limit, the default), selection mode (how each of its phases closes is part of the mode since 2026-12-09; as built the event carries the phase schedule itself) | Selection (settings snapshot, phases from its selection mode, NM-21), Seating (settings snapshot: the table building strategies offered and their default), Notifications |
| RegistrationChanged | GameNights | gameNightId, personId, registered/withdrawn | Selection, Seating |
| GameNightCancelled, GameNightMoved | GameNights | gameNightId, new date | Selection, Seating, Notifications |
| ClubLinkReset | Membership | the link's new version, actor (an organiser) | audit |
| GameNightReminderDue | GameNights | gameNightId, kind | Notifications |
| PhaseOpened, PhaseClosed, PhaseClosingSoon, PhaseExtended | Selection | gameNightId, phase, at, actor (the organiser for a manual close, the default; System for a scheduled one). PhaseClosingSoon and PhaseExtended only for a scheduled close | Notifications |
| GamesOffered, NominationWithdrawn | Selection | gameNightId, nominations (each with its tutorial link, if any, and its teaching choice), actor, channel (a name-only host nominates through the club link, channel OpenLink; an organiser by proxy) | Seating, Notifications, audit |
| RegistrationClosed, RegistrationReopened | GameNights | **Historical, removed by T197**: there is no registration phase. Signup remains possible during Host call and after Voting closes, without a late ballot (NM-8). Earlier payload: gameNightId, actor | Historical Notifications/audit handlers, not an active phase contract |
| MemberSettingsChanged | the module that owns the setting | personId, what changed, actor (the member; organisers no longer change it for signed-in members: withdrawn 2026-12-10, plan NM-35, removed in T243; as first written an organiser acting for the member, channel Proxy) | audit |
| VotesChanged | Selection | gameNightId, personId, channel | audit, live counts |
| TablesBuilt | Seating | gameNightId, strategy, the placement rules applied (names, in order), seed of any draw, actor | audit |
| TablesPublished | Seating | gameNightId, changed personIds | GameNights, Selection (lock phases), Notifications |
| SeatChanged | Seating | gameNightId, personId, and the names of any hard placement rules the organiser overrode on that seat | audit |
| PlacementRulesChanged | Seating | what changed: the standing list or one night's (gameNightId), which rules are on and their order, a rule's settings, or a rule's own data (for Keep-apart pairs: pair added or removed), actor | audit |
| GamesThatRunSet | Seating | gameNightId, the offers that run, actor | audit |
| SelectionModeChanged | Selection | where it changed (the club's default, a series or a night), the mode before and after, actor. Not built (T100) | audit |
| GameNightEdited | GameNights | gameNightId, what changed (venue, closing time, capacity limit, table limit), actor. Not built (T144) | Seating, Notifications, audit |
| EmailSetupChanged | Notifications | what changed, never the password, actor | audit |
| GameUpdated | Library | gameId (BGG details fetched or refreshed) | none in this slice: the other modules read a game by query |
| MemberJoined | Membership | personId, role | none in this slice |
| NewcomerMarkChanged | Membership | personId, marked new, marked not new or back to automatic, actor (an organiser) | audit |

Placement rules (decided 2026-12-09) add no event between modules: Seating reads Membership's
newcomer marks and each nomination's teaching choice by query when it builds the seating snapshot.
Keep-apart pairs are Seating's own data, so Membership publishes no event for them.

Teach answers (decided 2026-12-09) add no event either: a voter's "Needs a teach" or "Knows the
game" is part of their ballot, so a change publishes VotesChanged as any ballot change does, and
Seating reads the answers with the ballots by query. The event carries no answer. Raffle's
"Volunteer as Table Host" opt-in (feature 002) will publish its own auditable event when it is
built; none exists in this slice.

No event carries the games that run between modules. Seating decides them at table building,
together with the seats, and reads ballots and offered games from Selection by query. The event
Selection used to publish for them was removed on 2026-12-09.

The one club link (decided 2026-12-09) removed GameNights' OpenLinkChanged: a night has no link of
its own, and Membership publishes ClubLinkReset when an organiser resets the club's link. The
channel is still named OpenLink in the code and the audit trail; it means the club link.

Decided 2026-12-09 for later, with no event in this slice: RegistrationChanged will carry the
answer (Going, Maybe or Can't make it; FR-048); joining or leaving the standing open table will be
a seat change like any other (FR-047); and Raffle's RaffleDrawn (feature 002) will carry every
entrant's ticket count at the draw, which the night page then shows (FR-049).

## In line with the plan (2026-12-09)

`plan.md` section 4 names, for each journey moment (M01 to M96), the events it raises and handles.
The phases of a Democracy night are `HostCall` and `Voting`; the Phase events carry no other kind
once T197 is done. No event exists for "offer to host", raffle tickets, host pick or claiming a
seat: those are Sortition's (feature 002). Unpublishing tables has no event: it comes later, not in slice 1 (decided
2026-12-10, NM-19); organisers can still move seats after publishing (SeatChanged).

## Decided 2026-12-10 (plan.md section 9)

- PhaseClosingSoon is raised up to 3 times before a scheduled close, once for each configured
  reminder; Notifications sends each by email, browser notification or
  both as that reminder is set (NM-13, T220). Browser notifications have no event of their own yet:
  their design is not decided.
- A nomination signs the host up for the night, so it leads to a RegistrationChanged; which event
  carries it between Selection and GameNights is for T216 to settle (NM-9).
- Giving or taking the system admin role is audited (decided 2026-12-10, NM-24); whether
  RoleChanged carries it is for T212 to settle.
- Stored selection modes and nights holding the host selection strategy `Volunteer` are rewritten
  to `open-host-call` by a data migration (NM-27, T219).
- PlacementRulesChanged keeps its built name until the rename to Policies reaches the code (NM-16,
  T222). Which event records a host's override of "table teach" is for T221 to settle (NM-14).

## Event ownership and delivery contracts (planned implementation)

No new events are implemented by this documentation change. Events carry IDs/necessary facts, never raw credentials or confirmation tokens. Each owning capability commits its state and outbox once; consumers keep deduplication and effects in their **own** transaction. Do not call another module's use case from a handler.

| Event / fact | Owner / consequence |
|---|---|
| NotificationEmailReplacementRequested / NotificationsEmailConfirmed / NotificationsEmailCleared | People records pending/active transition; only confirmed active destination is readable for delivery. Audit receives redacted status, not address/token; replacing pending invalidates older confirmation. |
| OrganiserMessageQueued / MessageDeliveryChanged | Notifications records reviewed audience/content intent and durable per-recipient/channel/device outcomes; retries deduplicate. Do not emit “delivered” merely on queue. |
| BrowserSubscriptionRevoked | Notifications revokes one proven-owned browser; sign-out composition clears that browser's access independently without clearing other devices. |
| GameNightOpened | Owning consumers freeze actual chosen mode/strategy/reminder configuration and policy order/settings. Later club reordering cannot silently mutate night state. |
| SeriesEnded / GameNightCancelled | GameNights previews/guards confirmed end behaviour, preserving any night concurrently signed up; audit the actual cancelled list. |
| SystemAdminChanged | Membership atomically preserves last-admin invariant and revokes effective access; actor/person/old/new facts support confirmed audit. |
| RecoveryCompleted / RecoveryFailed | Recovery workflow reports status after restoration/readiness; no automatic member broadcast. Persisted/outbox recovery must prevent accidental replayed external messages; verify explicitly during rehearsal. |

Readable audit origin (screen/API/MCP) is distinct from actor channel (signed-in/open-link/proxy/system); retain both rather than replacing one with the other. Keep-apart names are organiser-only expandable details, and source-owned rule facts must be redacted for public explanations.
