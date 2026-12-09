# Domain Events: First Slice

Published through each module's outbox, handled idempotently. Every auditable event carries
`actor` and `channel` (SignedIn | OpenLink, the club link | Proxy | System); Membership writes them to the audit
trail.

| Event | Publisher | Payload | Handlers |
|---|---|---|---|
| NameOnlyMemberAdded | People | personId, displayName | Membership |
| PeopleMerged | People | fromPersonId, toPersonId | all modules holding person ids |
| RoleChanged, ClubSettingsChanged | Membership | changed values | Notifications (audit only) |
| GameNightOpened | GameNights | gameNightId, seriesId (empty if one-off), date, closing time, venue, tables (the table limit; empty when the night has none, the default), capacity (empty when the night has no limit, the default), how each phase closes (manual, or its scheduled time), selection mode | Selection (settings snapshot, phases from its stage strategies), Seating (settings snapshot: the table building strategies offered and their default), Notifications |
| RegistrationChanged | GameNights | gameNightId, personId, registered/withdrawn | Selection, Seating |
| GameNightCancelled, GameNightMoved | GameNights | gameNightId, new date | Selection, Seating, Notifications |
| ClubLinkReset | Membership | the link's new version, actor (an organiser) | audit |
| GameNightReminderDue | GameNights | gameNightId, kind | Notifications |
| PhaseOpened, PhaseClosed, PhaseClosingSoon, PhaseExtended | Selection | gameNightId, phase, at, actor (the organiser for a manual close, the default; System for a scheduled one). PhaseClosingSoon and PhaseExtended only for a scheduled close | Notifications |
| GamesOffered, NominationWithdrawn | Selection | gameNightId, nominations (each with its tutorial link, if any), actor, channel (a name-only host nominates through the open link; an organiser by proxy) | Seating, Notifications, audit |
| RegistrationClosed, RegistrationReopened | GameNights | gameNightId, actor (the organiser, or System for a scheduled close) | Notifications, audit |
| MemberSettingsChanged | the module that owns the setting | personId, what changed, actor (an organiser acting for the member), channel Proxy | audit |
| VotesChanged | Selection | gameNightId, personId, channel | audit, live counts |
| TablesBuilt | Seating | gameNightId, strategy, seed of any draw, actor | audit |
| TablesPublished | Seating | gameNightId, changed personIds | GameNights, Selection (lock phases), Notifications |
| SeatChanged | Seating | gameNightId, personId | audit |

No event carries the games that run between modules. Seating decides them at table building,
together with the seats, and reads ballots and offered games from Selection by query. The event
Selection used to publish for them was removed on 2026-12-09.
