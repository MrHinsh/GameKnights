# Membership

## Why it exists

A club has members, organisers and its own look. Membership holds who belongs and who may do what, and records changes so organisers can see who did what.

## What it owns

The club's details, settings and look (name, theme); the club's defaults for new nights (venue, end time, an optional table limit (none by default), an optional attendee limit and an optional phase schedule; with none, every phase closes by hand; the selection mode, table building default, points per rank and newcomer nights); members and roles; the club link; the audit trail. The club has no usual weekday or start time: each series and one-off night sets its own.

Projects: `GameKnights.Membership` (Domain/, Application/, Data/ and Api/), `GameKnights.Membership.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Membership.Razor` (screens).

## Extension points

None yet.

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): Members [board 10](../../docs/design-canvas/Members.dc.html); Club settings [board 11](../../docs/design-canvas/ClubDefaults.dc.html). A member's settings, Audit trail, Import and Theme have no board yet.

- Members (`/organiser/members`): the organiser's list of members, name-only members and the club link, with Copy and "Reset link" (after confirming; the old link and the browsers it remembered stop working). An organiser makes a member with an account an organiser, or steps an organiser down, themself included; a name-only member can't be one until they have an account. The club never has no organiser, and once it has two it keeps at least two. Each change is in the audit trail and takes effect on the person's next request. The person whose role another organiser changed gets an email saying so, unless they turned it off (sent by [Notifications](../Notifications/README.md)).
- A member's settings (`/organiser/members/{id}/settings`, organisers; reached from Members): an organiser changes a member's settings for them when they ask (FR-027a): their display name and, if they have an account, which emails they get. A name-only member has only a name to change. Their sign-in and email address stay theirs. Each change is in the audit trail with the organiser's name, as a change made for someone else. Read through `GET /api/members/{id}/settings`; changed through `PUT /api/members/{id}/name` and `PUT /api/members/{id}/emails`. The name is People's data and the email choices are Notifications'; the screen is here because it is reached from Members.
- Audit trail (`/organiser/audit`, organisers): who did what, when and how (signed in, the club link, for someone else, or the app), newest first, 50 to a page, filtered by night, person (who did it or whom it was about), kind and a date range in the club's local dates (FR-031). Read through `GET /api/audit`.
- Import (`/organiser/import`, organisers; the "Import club data" link at the foot of Club settings): a club data file (`specs/001-first-slice/contracts/club-import.md`) brought in through `POST /api/import`, a dry run (preview) first. It only adds: name-only members for names nobody has (matched ignoring case, account holders included), games from the details the file carries, past nights as closed nights with their tables (GameNights `IRecordPastNights`, Seating `IRecordPastTables`: nobody is told, no phase opens), and this week's night with the nominations, registrations and ballots of name-only people. Accounts, roles, the club link and the club's settings stay as they are: the file's club settings are never applied, and this week's night uses the file's weekday and start time. The file may be up to 20 MB. The same file twice adds nothing. Every addition is audited with the `Import` channel by the organiser who ran it. The composition is `Hosts/GameKnights.Api/Screens/ClubImport.cs`.
- The club link is the invite link (`/n/{link}`; "Sign in instead" is `/join/{link}`): no sign-in needed. The person types or picks their name and joins as a name-only member, landing on the club's list of game nights; "Sign in instead" joins them with an account, which only protects their own entries. Without the link (or the attendee cookie), the home page only says to get the link from an organiser.
- Club settings (`/organiser/club`, organisers; the page is in `GameKnights.Web`): the club's defaults for new nights, read and saved through `GET` and `PUT /api/club/defaults`. Nights already open keep what they opened with. The page also sets the selection mode, the table building strategy Build tables opens with, the points per rank, how many first nights someone counts as new (`NewcomerNights`, default 3) and, through Seating's placement-rules operations, which placement rules are on and their order (design board 11). The endpoints are a screen in `GameKnights.Api` (`ClubDefaultsScreen`), as they offer Selection's and Seating's options.
- Theme (`/organiser/theme`, organisers; the page is in `GameKnights.Web`; no screen links to it until the System admin area is built): the club's theme is chosen here, through `GET /api/club/themes` and `PUT /api/club/theme`. Decided 2026-12-09, not built: this page moves to the System admin area, which is separate from the organiser screens (FR-051; tasks T099 and T192; docs/design.md, System admin area). Who may use that area is to confirm. Decided 2026-12-10: the page moves to `/admin/theme`, for system admins only, a new role held by whoever ran first run and the people they name (tasks T192, T212); the contrast check on the page is removed (task T214).
- System admins (`/admin/people`; decided 2026-12-10, not built, waits on its design): a system admin names or removes system admins, picked from the club's members who have an account, through `PUT` and `DELETE /api/admin/system-admins/{personId}` and the tools `add_system_admin` and `remove_system_admin`. The role lives here; there is always at least one system admin; every change is audited; a caller who is not a system admin is refused with 403 `not-system-admin` (task T227).

## AI assistant tools (MCP)

`GameKnights.Membership.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../specs/001-first-slice/contracts/mcp-tools.md).

- Organisers: `get_club_link`, `reset_club_link`, `list_members`, `add_name_only_member`, `merge_name_only_member`, `make_organiser`, `step_down_organiser`, `set_club_theme`. Tools that change things for someone else need `confirm=true`. (`OrganiserTools`)
- Organisers: `get_member_settings`, `rename_member`, `set_member_email`: a member's display name and which emails they get, changed for them; the two that change need `confirm=true`. (`MemberSettingsTools`)
- Organisers: `get_audit_log`: the audit trail, with the same filters as the screen and the ids to filter by. (`AuditTools`)
- Organisers: `get_club_defaults`, `set_club_defaults`: the club's defaults for new nights, its selection mode, table building default, points per rank and newcomer nights. (`ClubDefaultsTools`)
- Organisers: `import_club_data`: the club import; a dry run unless `confirm` is true; it never applies the file's club settings. (`ImportTools`)
