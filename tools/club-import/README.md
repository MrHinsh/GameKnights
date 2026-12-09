# Club import (tools)

## Why it exists

A club that already runs its nights in a Google Sheet has years of history: who hosted, which games ran and who played them. These scripts turn those sheets into one club data file. The anonymised file is the test and demo scenario; the file with real names is what a club imports when it goes live.

## What it allows

- Developers and testers get a realistic club, with its full history, that names nobody.
- A club brings its history with it when it moves to the app.

## How it works

1. `Export-ClubSheets.ps1` downloads each sheet tab as CSV into `private/club-import/raw/`. Which sheets and tabs come from `private/club-import/sources.json` (copy [sources.example.json](sources.example.json)). The sheets must be readable by anyone with the link.
2. `Build-ClubData.ps1` reads the CSVs and writes the club data file:
   - People are matched ignoring case, punctuation and spacing; the sheet's own merges (Stat Check, "Combine with?") join two spellings of one person.
   - Each game gets a BGG id from the club's own sheets (that year's first), then from `Resolve-BggGames.ps1`, which searches BGG and fetches each game's details. Its cache (`private/club-import/bgg-cache.json`) means only new games go to BGG. Needs `$env:BGG_API_KEY`.
   - With `-Anonymise`, people become "Person NN", the club becomes "Test Club" at "Test Venue", and this week comes from an existing scenario (`-CurrentFrom`), keeping its numbering. Without it, the file keeps real names and refuses to be written outside `private/`.

```powershell
./Export-ClubSheets.ps1
./Build-ClubData.ps1 -Anonymise -CurrentFrom ../../tests/assets/test-senario-1.json -Out ../../tests/assets/senario-democracy-01.json
./Build-ClubData.ps1 -Out ../../private/club-import/club-data.json
```

The file has `club` (settings), `members`, `games` (BGG details), `history` (nights, each with tables: game, BGG id, host, players) and, for a scenario, `current` (this week's hosts, their games and ballots by BGG id). The Sheet seed (`Seed:Club` = Sheet) loads it, with the organiser as the only account and everyone else a name-only member; see `src/Hosts/GameKnights.Host/Persistence/SheetClub.cs`.

## What's left

- Importing the real-names file into a live club. The seed only runs with development sign-in, so go-live needs an "Import club history" use case (with its API operation and MCP tool) that adds people as name-only members.
- Tables whose game has no BGG id ("Random Games", "Party Night") are left out.
