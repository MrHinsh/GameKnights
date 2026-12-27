# membership

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Membership/` ([README](../../../src/Membership/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns today

The club's details, settings and theme; the club's defaults for new nights (the selection mode, phase schedule,
table building default, points per rank and newcomer nights are Selection's, GameNights' and Seating's since #117;
Membership keeps a copy no other module reads); Home's content; members
and their roles; system admins; the organisers' newcomer marks; the club link; the audit trail; and backups. The
Import, Export and System admins pages live here; the import and export themselves are composed in the API across
systems.

Not here: suspending or removing a member, leaving the club, marking yourself away, and a member's own data export
or deletion (Feature issues #3 and #29).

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
| See, copy and reset the club link | club link operations | `get_club_link`, `reset_club_link` |
| Open Nights with the club's current link | my club link read | `get_my_club_link` |
| See the members; add a name-only member | member operations | `list_members`, `add_name_only_member` |
| Merge a name-only member into an account | merge | `merge_name_only_member` |
| Make someone an organiser; step down | role operations | `make_organiser`, `step_down_organiser` |
| Mark someone new or not new | `PUT /api/members/{personId}/new` | `mark_newcomer` (in Seating's tools) |
| See and change the club's defaults, including the phase schedule (with #137, not built yet: required, with a tables out by time) | `GET`, `PUT /api/club/defaults` | `get_club_defaults`, `set_club_defaults` |
| Read and edit Home's content | `GET`, `PUT /api/club/welcome` | `get_welcome_content`, `set_welcome_content` |
| See the audit trail | `GET /api/audit` | `get_audit_log` |
| Choose the club's theme | `GET /api/club/themes`, `PUT /api/club/theme` | `get_club_themes`, `set_club_theme` |
| Import club data | `POST /api/import`, `GET /api/import/last` | `import_club_data`, `get_last_club_import` |
| Export the club's data | `GET /api/admin/export`, `GET /api/admin/export/club.json` | `export_club_data` |
| See, take and restore backups | `GET`, `POST /api/admin/backups`, `POST /api/admin/backups/{id}/restore` | `list_backups`, `take_backup`, `restore_backup` |
| Follow a restore | `GET /api/admin/backups/restores/{restoreId}` | `get_restore_status` |
| Set the backup schedule | `GET`, `PUT /api/admin/backups/schedule` | `get_backup_schedule`, `set_backup_schedule` |
| See, add and remove system admins | `GET /api/admin/system-admins`, `PUT`, `DELETE …/{personId}` | `list_system_admins`, `add_system_admin`, `remove_system_admin` |

With #45, not built yet: `GetRolesAsync` gives each person's role and whether they are a system admin, for one person or
many, from the one membership row; the sign-in check reads both with it. `CountSystemAdminsAsync` counts the system
admins. The welcome answer gives the current night's date (`currentNightDate`, from the port `IClubCurrentNight`) only when
asked (`includeCurrentNight`), as `get_welcome_content` does. The audit trail gives the kinds, nights and people to filter
by only when asked (`includeChoices`): the Audit page asks once, in the call that fills its first page, and `get_audit_log`
always asks. An import's answer gives the file's night as `fileNightId` and `fileNightDate`.

Tools that change things for someone else need `confirm`. System admin operations refuse anyone else with 403
(`not-system-admin`).

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Backups | Azure Blob; a local folder when no blob storage is set | `src/Membership/Backups/` |

## Related

- Rules: [Roles, Audit, Data safety](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (System admin area; Members, roles and privacy;
  Club page; Layout and club theme).
