# Club Import File: First Slice

**Contract baseline:** [Approved decisions](../decisions-2026-12-13.md) and the contracts below express the unified design/specification. Existing “Built” rows describe historical code only. New/changed operations are not implemented by this documentation change. R01/R02 are visually approved; other changed layouts remain individually approval-gated.

One JSON file carries a club's settings, its people, the games it plays, its past nights and, optionally,
this week. `tools/club-import` builds it from a club's sheets.

**One import (decided 2026-12-09; FR-052).** The "Import club history" use case reads this file, and
there is one import: the Import page of the System admin area (docs/archive/design.md, System admin area),
its API operation and its MCP tool, and the build-time import (`Build.ps1`, the seed) all use it.
The test scenarios use the same file.

- **As built.** On 2026-12-09 only the development seed reads the file, with its own
  reader (`src/Hosts/GameKnights.Host/Persistence/SheetClub.cs`, chosen with `SeedClub=Sheet`);
  `Build.ps1` runs no import. Built 2026-12-10 (T193): the Import page `/admin/import`, the
  operation `POST /api/import` (`?dryRun=`, with `GET /api/import/last`) and the tools
  `import_club_data` and `get_last_club_import`, all through `Hosts/GameKnights.Api/Screens/ClubImport.cs`.
- **Names (decided 2026-12-10, NM-3).** The page is `/admin/import`, the tool `import_club_history`
  and the API operation `ImportClubHistory` (its path, first written as `POST /api/import`, is not
  confirmed). As built the tool is `import_club_data` on `POST /api/import`. Q10 now requires canonical `import_club_history` with the old name retained temporarily as a deprecated alias. `/organiser/import` no longer holds.
- **Access (settled 2026-12-11, NM-38).** System admins may import or export whether or not they
  are organisers. The earlier additional organiser-role requirement is superseded.
- **Who and when (decided 2026-12-10, NM-1, NM-2, NM-26).** Only a system admin may import. Import
  is slice 1 (first put in a later slice; moved by NM-26 so end-to-end test scenarios can be run).
- **Export uses this shape (decided 2026-12-10, NM-4).** Export (`export_club_data`, FR-053) gives
  the whole club's data as one JSON file in the same shape as this file.
  The current `GameData` and nomination/ballot references below require BGG integer IDs and cannot
  represent custom non-BGG games. Extending those references without losing existing data is
  required delivery work for FR-012d/FR-053, not a decision to narrow whole-club export. The
  current format/download implementation must not be described as complete round-trip coverage.

- **Anonymised** (tests, demos): `tests/assets/senario-*.json`. People are `Person NN`, and the club is
  `Test Club` at `Test Venue`.
  A scenario file holds no emails and no sign-in ids. Testers are linked to scenario people by a
  side file, `private/test-accounts.json` (git-ignored; on a deployed test site the same values come
  from Key Vault), keyed by the scenario person's name: `{"Person 08": {"email": "...", "role":
  "organiser"}}`, or `"sub"` (the Auth0 user id) in place of `"email"`. Roles: `member`, `host`,
  `organiser`, `system admin`. Test data only (FR-038d); it never touches a real club's accounts.
- **Real names** (going live): only ever under `private/`, never committed.

Property names are camelCase. Unknown properties are ignored. Dates are `yyyy-MM-dd` and times are
`HH:mm`, both in the club's time zone.

## Top level

| Field | Required | Meaning |
|---|---|---|
| `formatVersion` | no | The file format (T257, built 2026-12-14): the export writes `2`. A file without it is format 1 and loads as before; a format newer than the site reads is refused with 400 `file-format-unsupported` before anything is added. |
| `exportedAt` | no | When the export was made, in UTC to the second (T257); the export's file name is `<club>-YYYY-MM-DD-HHmmssZ.json` from it. Ignored by the import. |
| `club` | yes | The source club settings for portable description. Q40: history import preserves the target's existing club settings; it never applies these as an overwrite switch. |
| `members` | no | Everyone the file names, once each. A name used anywhere else in the file but not listed here is still imported. |
| `games` | no | BGG details for every `bggId` the file uses. A game not listed here is looked up through the game reference (BGG). |
| `history` | no | Past nights, oldest first. |
| `current` | no | This week, with its `date` (the night's date, yyyy-MM-dd): hosts, their games and ballots. Present in test scenarios, and in a real-names export whenever the sheet's "Sign Up Here" tab has entries: the export builds it from that tab (hosts, their games, sign-ups and votes). Corrected 2026-12-10: it read "absent in a real-names export", and the 14 December 2026 entries were left out. |
| `series` | no | Weekly series (below). A file without it loads as before. |
| `oneOffs` | no | One-off nights outside any series (below). |
| `bggUsernames` | no | `{ "member name": "BGG username" }`, real-names files only (a scenario never carries one). Each named member gets the username as if set on My account (J30): the same `BggUsernameChanged` event, so their collection sync is queued. A member who already has a username keeps it; a name nobody in the club has, or a username BoardGameGeek would not accept, is left out with a warning that gives a count. The import report counts them ("BGG usernames") and never shows a username. Added 2026-12-12. |

## `series[]`: a weekly series

| Field | Required | Notes |
|---|---|---|
| `name` | yes | A series with this name already in the club (ignoring case) is kept as it is. |
| `weekday` | yes | `Monday` … `Sunday`. Every `history` night and this week's night on this weekday become the series' nights. |
| `start`, `close` | yes | `HH:mm`. |
| `venue` | no | Empty uses the club's. |

The series starts on the first `history` date on its weekday (or the next such day) and repeats every week;
its next night opens as it is created (the series use case), and this week's night is that night.

## `oneOffs[]`: a one-off night

| Field | Required | Notes |
|---|---|---|
| `date` | yes | Today or later; an earlier one is left out with a warning. A date that already has a night is skipped. |
| `name` | no | |
| `start` | yes | `HH:mm`. |
| `close`, `venue` | no | Empty uses the club's. |

## `club`

| Field | Required | Type | Notes |
|---|---|---|---|
| `name`, `venue` | yes | string | |
| `meetingDay` | yes | `Monday` … `Sunday` | |
| `start`, `close` | yes | `HH:mm` | |
| `timeZone` | yes | IANA or Windows id | e.g. `Europe/London` |
| `tables` | yes | int | The venue's table limit. |
| `averageTableSize` | no | int | |
| `selectionMode` | no | string | `Democracy` (the only mode built). |
| `scoringMethod` | no | `Borda` \| `Stv` | |
| `borda` | no | `{ first, second, third, ok }` decimals | For reference: settings cannot change the weights yet (the default is 3/2/1/0.5). |
| `maxNominationsPerHost`, `maxRanks` | no | int | |

## People

A person is identified by their display name. Matching ignores case. The exporter has already applied
the club's own name merges, so two spellings of one person arrive as one name. On import, a name that
matches an existing member is reused; any other name is added as a name-only member.

## `games[]`

| Field | Required | Notes |
|---|---|---|
| `bggId` | yes | BGG thing id: the game's identity everywhere in the file. |
| `name` | yes | BGG primary name. |
| `imageUrl` | no | |
| `minPlayers`, `maxPlayers`, `playingTimeMinutes` | yes | ints; 0 when BGG gives none. |
| `bestPlayers` | no | BGG's most-voted best player count. |
| `weight`, `bggRating` | yes | decimals, 2 and 1 places. |

## `history[]`: one past night

| Field | Required | Notes |
|---|---|---|
| `date` | yes | One entry per date. |
| `attendees`, `cancelled` | no | Counts from the sheet; null when not recorded (2025). |
| `tables[]` | yes | The tables that ran. |
| `nominations[]` | no | `{ host, games: [bggId…] }`: what each host offered that night, the first game their preferred one. Added 2026-12-12. |
| `ballots[]` | no | `{ voter, top: [bggId…], happy: [bggId…] }`, as in `current`: how each person voted that night. Only ballots with votes are written; an empty one is ignored. Added 2026-12-12. |

`tables[]`:

| Field | Required | Notes |
|---|---|---|
| `game` | yes | The name as the club wrote it, kept for display and checking (it may include "+ expansion"). |
| `bggId` | no | Null when the club's sheets and BGG have no match ("Random Games", "Party Night"). Such a table has no game to record. |
| `host` | no | A person's name; null when the sheet names nobody. |
| `players` | yes | Names of everyone seated, possibly empty (2025 recorded hosts only). Usually includes the host. |

Id rules:

- A table's `bggId` comes from the club's own records for the night's year first, then other years, then a
  BGG search. So one name can map to different editions in different years (e.g. "Container" is 26990 in
  2025 and 453740 in 2026).
- One night can have two tables of the same game with different hosts.

How a history night comes in (the club import and the Sheet seed alike, as built): each date before today
becomes a closed night with its tables published (host first, then everyone seated), through GameNights'
`IRecordPastNights` and Seating's `IRecordPastTables`. A table's host is `host`, or its first player when
`host` is null; a table with no `bggId` is left out. Running it again adds nothing twice: a date that already
has a night keeps it, and that night gets the file's tables only when it has none published (a night its
series opened, or one left unpublished). Past nights (board 20) then lists every history night.

A history night's `nominations` and `ballots` (added 2026-12-12) are written to that night through Selection's
`IRecordPastSelection`, straight as they stood: no phase, policy or notification is involved, and the import
report counts them as "Past nominations" and "Past ballots". Only what is missing is added: a host's nomination of a
game already there, or a ballot for someone who already has one that night, is kept as it is. A ballot keeps only
the games nominated that night (`top` as its ranks, `happy` as its OK marks). The stats then count them as any
night's offers and votes (most wanted, most nominated, never run by vote points, hidden gems, got their pick). The export writes
each past night's nominations and cast ballots (a host's untouched default ballot is not one), so a round trip keeps
them. `tools/club-import` fills them from the weekly sign-up snapshots (`private/club-import/weekly/`).

## `current`: this week

| Field | Required | Notes |
|---|---|---|
| `organiser` | yes | A person's name. In a test scenario, the dev account that sets up the club. |
| `hosts[]` | yes | `{ name, games: [bggId…] }`; the first game is the host's preferred one. |
| `ballots[]` | no | `{ voter, top: [bggId…], happy: [bggId…] }`. `top` is ranked first to third, `happy` is "would play". An empty ballot is someone who signed up without voting: register them, cast nothing. An id that isn't offered this week is ignored. |

## Example

```json
{
  "club": { "name": "Test Club", "venue": "Test Venue", "meetingDay": "Monday", "start": "18:30", "close": "22:30",
            "timeZone": "Europe/London", "tables": 14, "averageTableSize": 4, "selectionMode": "Democracy",
            "scoringMethod": "Borda", "borda": { "first": 3, "second": 2, "third": 1, "ok": 0.5 },
            "maxNominationsPerHost": 3, "maxRanks": 3 },
  "members": ["Person 01", "Person 02"],
  "games": [{ "bggId": 258779, "name": "Planet Unknown", "imageUrl": null, "minPlayers": 1, "maxPlayers": 6,
              "bestPlayers": 4, "playingTimeMinutes": 80, "weight": 2.26, "bggRating": 7.8 }],
  "history": [{ "date": "2026-01-05", "attendees": 30, "cancelled": 3,
                "tables": [{ "game": "Planet Unknown", "bggId": 258779, "host": "Person 01", "players": ["Person 01", "Person 02"] }] }],
  "current": { "organiser": "Person 01", "hosts": [{ "name": "Person 01", "games": [258779] }],
               "ballots": [{ "voter": "Person 02", "top": [258779], "happy": [] }] }
}
```

## Portable document contract (planned format)

Q25–Q30/Q40–Q42 settle the boundary. Portable JSON is **not** a backup. Of the fields below, only `formatVersion` (2) and `exportedAt` are built (T257, 2026-12-14; see Top level); the rest are planned. Format migration must read existing unversioned sheet/scenario files and explicitly version new output; reject unsupported future versions with a structured error rather than silently dropping fields.

| Planned field | Portable content / interpretation |
|---|---|
| `formatVersion`, `exportedAt` | Built (T257): version 2 and the UTC instant; filename `<club>-YYYY-MM-DD-HHmmssZ.json`; unversioned files read as format 1; newer formats refused. |
| `games[].key`, `bggId?`, custom details | Stable within-document key for **every** BGG/custom game, with name, range, timing, weight/type and other portable data. BGG ID is optional, not the primary reference for custom games. All current/historical nomination/ballot/table references must resolve; no custom-game omission. |
| `members[]` profile/contact/preferences | Name, approved optional profile fields, notification address and channel preferences. Exclude sign-in bindings, account roles/credentials, browser subscriptions and secrets. Import creates name-only member data, not ownership; imported addresses remain unconfirmed until normal confirmation. Do not copy source confirmation trust into target activation. |
| `series[]`, `oneOffs[]`, night settings | Preserve portable mode/strategy/capacity/table/phase/reminder-channel/policy override data, not only names and dates. History import preserves existing target values/settings and reports conflicts; no overwrite or restore switch. |
| `history[]`, `current` | All portable registrations, nominations, ballots, tables and game references retained; compare semantic values, not counts only. Privacy-sensitive visibility stays enforced after import. |

Existing values win; missing data may be added, conflicts are reported. Dry-run and apply share parsing/validation. Return grouped `errors` and `warnings` with section/record references and safe explanations: errors block apply, warnings explain skipped/preserved data. The UI makes **no anonymity claim**, including for example-looking names. Each download is audited and system-admin-only. Preview counts/sections come from the same frozen export document, preventing disagreement with its download.

Full recovery instead preserves the entire application database/files including identities, subscriptions, roles, audit and durable queues, with tested external Key Vault/authentication/storage/key dependency recovery. Restoring a backup does not run additive history import and does not reset all imported accounts to name-only. See FR-054b and T264.
