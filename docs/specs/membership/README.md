# membership

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Membership/` ([README](../../../src/Membership/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- The club's details, settings and theme, and its venue, times and limits for new nights.
- Home's content.
- Members and their roles, system admins, and the organisers' newcomer marks.
- The club link.
- The audit trail.
- Backups, and the Import, Export and System admins pages. The import and export themselves are composed in the API
  across systems.

The selection mode, the phase schedule, the table building strategy, the points per rank and the newcomer nights [belong
to other systems](../architecture.md#data), and Membership keeps a copy that no other system reads. Nothing writes its
copy of the phase schedule.

A member can't be suspended or removed, leave the club, mark themself away, or export or delete their own data.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Home | `/` (in the Web host) | Everyone |
| Members | `/organiser/members` | Organisers |
| Club settings | `/organiser/club` (in the Web host) | Organisers |
| Audit trail | `/organiser/audit` | Organisers |
| Theme | `/admin/theme` (in the Web host) | System admins |
| Import | `/admin/import` | System admins |
| Export | `/admin/export` | System admins |
| Backups | `/admin/backups` | System admins |
| System admins | `/admin/people` | System admins |

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| See, copy and reset the club link | club link operations; `POST /api/club-link/reset` | `get_club_link`, `reset_club_link` |
| Open Nights with the club's current link | my club link read | `get_my_club_link` |
| See the members; add a name-only member | `GET /api/members`; member operations | `list_members`, `add_name_only_member` |
| Merge a name-only member into an account | merge | `merge_name_only_member` |
| Make someone an organiser; step down | role operations | `make_organiser`, `step_down_organiser` |
| Mark someone new or not new | `PUT /api/members/{personId}/new` | `mark_newcomer` (in Seating's tools) |
| See and change the club's defaults, including the phase schedule (`phaseSchedule`, required, with a tables out by time) | `GET`, `PUT /api/club/defaults` | `get_club_defaults`, `set_club_defaults` |
| Read and edit Home's content | `GET`, `PUT /api/club/welcome` | `get_welcome_content`, `set_welcome_content` |
| See the audit trail | `GET /api/audit` (`kind`, one of the five, and `action`) | `get_audit_log` (same parameters) |
| Choose the club's theme | `GET /api/club/themes`, `PUT /api/club/theme` | `get_club_themes`, `set_club_theme` |
| Import club data | `POST /api/import`, `GET /api/import/last` | `import_club_data`, `get_last_club_import` |
| Export the club's data | `GET /api/admin/export`, `GET /api/admin/export/club.json` | `export_club_data` |
| See, take and restore backups | `GET`, `POST /api/admin/backups`, `POST /api/admin/backups/{id}/restore` | `list_backups`, `take_backup`, `restore_backup` |
| Follow a restore | `GET /api/admin/backups/restores/{restoreId}` | `get_restore_status` |
| Set the backup schedule | `GET`, `PUT /api/admin/backups/schedule` | `get_backup_schedule`, `set_backup_schedule` |
| See, add and remove system admins | `GET /api/admin/system-admins`, `PUT`, `DELETE …/{personId}` | `list_system_admins`, `add_system_admin`, `remove_system_admin` |

Tools that change things for someone else need `confirm`. System admin operations refuse anyone else with 403
`not-system-admin`.

### What the queries give

- **`GetRolesAsync`** gives each person's role and whether they are a system admin, for one person or many, from the one
  membership row. The sign-in check reads both with it.
- **`CountSystemAdminsAsync`** counts the system admins.
- **The members read** (`MemberView`) gives each account the names merged into it (`mergedNames`: `id`, `name`,
  `claimed`, whether the member claimed it or an organiser merged it, and `canUndo`). It gives each name-only member
  their matching account (`matchingAccount`: `id`, `name`) and last night (`lastCame`, a date). The match is
  Membership's rule, from People's names (`IMembershipQueries.GetMatchingAccountsAsync`).

Given only when asked:

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| Home's content | `includeCurrentNight` | The current night's date (`currentNightDate`, from the port `IClubCurrentNight`) | `get_welcome_content` |
| The audit trail | `includeChoices` | The kinds, nights and people to filter by | The Audit trail page, once, in the call that fills its first page; `get_audit_log`, always |

### What an export and an import answer

**Kinds in a club data file.** An export and an import count by one list, `ClubFileKind`, in the API client's screen
views: `members`, `accounts`, `nameOnlyMembers`, `bggUsernames`, `games`, `offeredGames`, `series`, `nights` (every
night in the file, once each), `pastNights`, `pastTables`, `pastOfferedGames`, `pastBallots`, `activeNights`,
`oneOffNights`, `nominations`, `registrations` and `ballots`. The pages turn a kind into the words they show.
`offeredGames` counts a game once for each night it was offered at, however many hosts offered it, and
`pastOfferedGames` does the same for past nights. A game not on BGG isn't in the file, so it isn't counted.

**An export's answer** (`ClubExportSummaryView`) gives its `counts`, each an `ExportCountView` with its `kind` and
`count`. It counts `members`, `accounts`, `nameOnlyMembers`, `nights`, `series` and `offeredGames`. `members` is the
next two together. `accounts`, `nameOnlyMembers` and `offeredGames` are counted by an export only.

**An import's answer** (`ImportSummaryView`) gives:

- what the file holds of each kind (`inFile` on `ImportCountView`)
- what differs from what is here (`conflicts`, each an `ImportConflictView` with its `kind`, its `name`, the value here,
  `valueHere`, and the value in the file, `valueInFile`)
- the active nights it added to (`activeNights`, each an `id` and a `date`).

The caller names its run (`importRunId`, sent with `POST /api/import`, optional on `import_club_data`, and on
`ImportRunView`), so it knows the run before the answer comes and a dropped connection never shows another run's result.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Backups | Azure Blob; a local folder when no blob storage is set | `src/Membership/Backups/` |

## Related

- Rules: [Roles, Audit, Data safety](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (System admin area; Members, roles and privacy; Club
  page; Layout and club theme).
