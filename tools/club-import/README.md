# Club import (tools)

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

A club that already runs its nights in a Google Sheet has years of history: who hosted, which games ran and who played them. These scripts turn those sheets into one club data file. The file with real names is what a club imports when it goes live; the anonymised file made from it is the test and demo scenario.

## What it allows

- Developers and testers get a realistic club, with its full history, that names nobody, and whose people keep the same made-up names from one refresh to the next.
- A club brings its history, its members' BGG usernames, its series and its one-off nights with it when it moves to the app.

## How it works

One command refreshes everything:

```powershell
./Update-ClubData.ps1                 # export the sheets, rebuild both files
./Update-ClubData.ps1 -SkipExport     # rebuild from the CSVs already exported
./Save-WeeklySignUp.ps1               # keep this week's sign-up snapshot (below)
./Test-GoLive.ps1                     # rehearse going live: import the real file into a fresh local database
```

1. `Export-ClubSheets.ps1` downloads each sheet tab as CSV into `private/club-import/raw/`, the "Members' BGG Lists" tab (`bgg-lists.csv`) included. Which sheets and tabs come from `private/club-import/sources.json` (copy [sources.example.json](sources.example.json)). It uses the sheet's gviz CSV export by tab name, because a tab's gid in the sheet's own links can point at another tab. The sheets must be readable by anyone with the link.
2. `Build-ClubData.ps1` reads the CSVs and writes the real-names file, `private/ssbg-import-current.json` (it refuses to write outside `private/`):
   - People are matched ignoring case, punctuation and spacing; the sheet's own merges (Stat Check, "Combine with?") join two spellings of one person.
   - Each game gets a BGG id from the club's own sheets (that year's first), then from `Resolve-BggGames.ps1`, which searches BGG and fetches each game's details. Its cache (`bggCache` in sources.json) means only new games go to BGG. Needs `$env:BGG_API_KEY`. A name in `private/club-import/game-ids.json` (`"name": id`, or `null` for none) has its id fixed by hand, so a later BGG search can't change a game the file already has.
   - This week comes from the "Sign Up Here" tab (`raw/signup.csv`, read by [ClubSignUp.ps1](ClubSignUp.ps1)): each host and their games, and a ballot for everyone signed up (their 1st to 3rd choices as `top`, the games in their comment as `happy`, empty if they didn't vote). The organiser is `signUp.organiser` in sources.json (or `-Organiser`), and the night is the next meeting day (or `-CurrentDate`). Reserves, and any game or vote that has no BGG id or matches no game offered, have no place in the file: the run counts them.
   - Past weeks' nominations and ballots come from the weekly snapshots in `private/club-import/weekly/` (below): each night before this week's that has one gains `nominations` (host, games) and `ballots` (voter, top, happy; only those with votes), parsed as this week is ([ClubSignUp.ps1](ClubSignUp.ps1), `ConvertTo-PastWeek`). This week stays in `current`. With no snapshots the file is byte for byte as before.
   - `series` and `oneOffs` come from sources.json, since the sheets don't hold them.
   - `bggUsernames` maps members to the username in their BGG Lists link (a collection or profile link; a geeklist or another site gives none). A list two people share goes to the first named; a row naming nobody in the club is counted and left out.
   - The run prints counts, never a person's name.
3. `ConvertTo-ClubScenario.ps1` writes `tests/assets/senario-democracy-01.json` from the real-names file through the people map, `private/club-import/people-map.json`: each real person has a fixed number and the made-up name it gives ([ClubPeople.ps1](ClubPeople.ps1)). The map only ever grows: someone new gets the next number, and someone the sheets no longer name keeps theirs. The scenario holds every person in the map, the previous scenario's games (new ones after), and the real file's club, series, one-offs, history and this week, with the club as "Test Club" at "Test Venue" and no BGG usernames. It refuses to write if a real name would reach it. The test accounts and BGG usernames files (`private/test-accounts.json`, `private/test-bgg-usernames.json`) are keyed by made-up name, so they keep working.

### Weekly sign-up snapshots

The "Sign Up Here" tab holds only this week, so each week's sign-ups are kept before the sheet moves on:

```powershell
./Save-WeeklySignUp.ps1               # keep this week's snapshot up to date
```

It downloads the tab (the same gviz export by tab name, [ClubSheets.ps1](ClubSheets.ps1)) into `private/club-import/weekly/<night date>/signup.csv`, the night being the meeting date the tab is for (the next meeting day, today included, as the build takes it). There is exactly one snapshot per club night:

- While the sheet still shows that night, each run replaces its snapshot with the latest sheet, so it stays up to date through voting. The copy it replaces goes first to `private/backups/club-import/weekly/<night date>/`, with the time in its name.
- Once the sheet moves on to the next night, the old night's snapshot is final: the script only writes the night the sheet shows now, and refuses any other (`-NightDate`).
- It never writes a snapshot with fewer sign-ups or ballots than the one it would replace (a sheet reset mid-week must not wipe a good one): it says so and stops, unless `-Force` is given.
- A `week.json` beside `signup.csv` (`{ week, hosts[{ name, games[], comment }], attendees[{ name, reserve?, votes[3], comment }], tables }`, the tab already read) is used in its place. A host's comment is free text and is not imported (the contract has no field for it); an attendee's comment is the games they'd also play, their OK marks.
- Every game text in the weekly sheets is matched once and kept in `private/club-import/game-map.json` (`{ "games": { "<text>": { bggId, expansions[], auto? , check?, unresolved?, candidates?, notOnBgg?, name? } } }`): the map is read first, a new text is matched automatically (the club's ids, the BGG cache, then one BGG search, taken only when the name is the same game) and added with `auto: true`, or added as `unresolved` with up to three BGG candidates. `check: true` marks a match by a shortened name. A recurring offering not on BGG ("Random Games", "Team games (...)") is one club game, `notOnBgg: true` with one `name` for all its spellings. An entry without `auto` is a hand answer and always wins; the map only grows. What the weeks left out (votes matching no game offered, games with no id) is listed, with real names, in `private/club-import/weekly-unmatched.json`.
- A night recovered some other way may be kept as `signup.json` in the file's own shape (`{ "nominations": [{ "host", "games" }], "ballots": [{ "voter", "top", "happy" }] }`, BGG ids, real names); the build reads either, never both.

It prints counts only. Run it on a schedule through each week (not set up yet), and `Update-ClubData.ps1` merges the past weeks when it rebuilds.

Before a private file is replaced, a copy goes to `private/backups/club-import/` with the time in its name (raw CSVs under `raw/`).

With no new sheet data, a refresh leaves the scenario exactly as it was. The map was first seeded from the scenario as it stood on 2026-12-12 (`-SeedFrom`, pairing people by their place in history and this week), so everyone kept their name; two members of that scenario that no table or sign-up names (Person 16 and Person 33, from an earlier week's sign-ups) are kept with no real person.

`Rename-ScenarioPeople.ps1` gives a scenario that still holds "Person NN" placeholders the same made-up names; `Build-ClubData.ps1 -Anonymise` and `Set-ScenarioCurrent.ps1` are the older way of building a scenario and are no longer needed.

The file has `club` (settings), `series`, `oneOffs`, `members`, `games` (BGG details), `history` (nights, each with tables: game, BGG id, host, players; and, where a snapshot was kept, nominations and ballots, which the import writes to the night so the stats count them and the export writes back), `current` (this week's hosts, their games and ballots by BGG id) and, in the real file, `bggUsernames`; see [docs/archive/001-first-slice/contracts/club-import.md](../../docs/archive/001-first-slice/contracts/club-import.md). Admin → Import (its API operation and MCP tool) and the Sheet seed read it the same way. Both are safe to run again: they add only the nights, tables and people still missing, and a member who already has a BGG username keeps it.

`Test-GoLive.ps1` runs the go-live rehearsal test (`tests/E2E/GoLiveImportTests.cs`) with `GK_GOLIVE_FILE` set: a fresh SQLite database with no seed, its first account sets the club up, and the real file goes through the import tool, a dry run first. It prints the counts (people, nights, tables, nominations, usernames) and keeps them in `private/club-import/golive-report.json`.

Tests: `Invoke-Pester tools/club-import/tests` (made-up data only).

## Going live

How a club moves from its sheet to its live site:

1. Refresh the club's file: `./tools/club-import/Update-ClubData.ps1`. Rehearse first with
   `./tools/club-import/Test-GoLive.ps1`, which imports it into a fresh local database and prints counts only.
2. Back up the site's database, then clear it: stop the site, remove `/home/data/club.db`, start it. The first
   person to open the setup link (`Organiser:SetupToken`) signs in, sets the club up, and is its organiser and
   system admin.
3. Import the real file on Admin › Import: preview, then import. It brings in the members (as name-only
   members), their BGG usernames (each queuing a collection sync; never shown back), the games, the weekly
   series, past nights with their tables (and, where a weekly snapshot was kept, their nominations and ballots,
   which the stats count), one-off nights and this week's nominations, registrations and ballots. The file never
   goes in the repository.
4. Organisers give the other organisers and hosts their roles on the Members page.
5. Members sign in and answer "Is this you?" with their name from the list, which joins their history and
   BGG username to their account.
6. Sign out and check what an anonymous visitor sees: the club link's pages, and no names or usernames where
   none should show.

## What's left

- Nights before 2026-12-14 have no snapshot: the sheet kept no past weeks, and the database backup of 2026-12-11 holds almost nothing for 2026-12-07 (one nomination, by an account holder, and no ballots), so none was written for it.
- The weekly snapshot is not on a schedule yet.

- Tables whose game has no BGG id ("Random Games", "Party Night") are left out.
- Organiser roles are not in the file: organisers give them in the app after the import.
