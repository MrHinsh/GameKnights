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
   - Without `-Anonymise`, this week comes from the "Sign Up Here" tab (`raw/signup.csv`, read by [ClubSignUp.ps1](ClubSignUp.ps1)): each host and their games, and a ballot for everyone signed up (their 1st to 3rd choices as `top`, the games in their comment as `happy`, empty if they didn't vote). `-Organiser` names the organiser (the first host if left out) and `-CurrentDate` dates the night. Reserves, and any game or vote that has no BGG id or matches no game offered, have no place in the file: the run lists them instead. `-BggCache` writes BGG lookups to another cache file.
   - `Set-ScenarioCurrent.ps1` puts that week into an existing scenario under its own Person NN names, pairing people by their place in history (both files must come from the same sheets); anyone new gets the next number. It refuses to write if any name is not a placeholder.
   - With `-Anonymise`, people become "Person NN", the club becomes "Test Club" at "Test Venue", and this week comes from an existing scenario (`-CurrentFrom`), keeping its numbering. Without it, the file keeps real names and refuses to be written outside `private/`.
3. `Rename-ScenarioPeople.ps1` runs last on a scenario: each Person NN gets a fixed made-up name, and `-Keep` lets someone appear as themselves. The other scripts need the Person NN placeholders, so rebuild from them before renaming again.

```powershell
./Export-ClubSheets.ps1
./Build-ClubData.ps1 -Anonymise -CurrentFrom ../../tests/assets/test-senario-1.json -Out ../../tests/assets/senario-democracy-01.json
./Rename-ScenarioPeople.ps1 -Path ../../tests/assets/senario-democracy-01.json -Keep @{ 'Person 08' = 'MrHinsh'; 'Person 51' = 'Jordan' }
./Build-ClubData.ps1 -Out ../../private/club-import/club-data.json
```

The file has `club` (settings), `members`, `games` (BGG details), `history` (nights, each with tables: game, BGG id, host, players) and, for a scenario, `current` (this week's hosts, their games and ballots by BGG id). The Sheet seed (`Seed:Club` = Sheet) loads it, with the organiser as the only account and everyone else a name-only member; see `src/Hosts/GameKnights.Host/Persistence/SheetClub.cs`. The seed and the club import write `history` the same way (`PastNightsHistory`): each night is a closed past night with its tables published, so Past nights lists them all. Both are safe to run again: a seed on a club already set up, or a second import, adds only the nights and tables still missing, and fills in the tables of a night that has none published.

## What's left

- Importing the real-names file into a live club. The seed only runs with development sign-in, so go-live needs an "Import club history" use case (with its API operation and MCP tool) that adds people as name-only members.
- Tables whose game has no BGG id ("Random Games", "Party Night") are left out.
