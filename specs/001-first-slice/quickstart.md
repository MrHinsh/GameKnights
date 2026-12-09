# Quickstart: Validate the First Slice

## Prerequisites

.NET 10 SDK, WSL Containers (WSL 3.0.4 or later) with Aspire CLI 17 or later, PowerShell 7, and Playwright's Chromium for the end-to-end tests.

## Run

```powershell
./Build.ps1 -Target Run
```

Aspire starts the app with SQL Server, an SMTP catcher, the recorded BGG stub and the development
sign-in, seeded with a sample club, two organisers and ten members.

## Validate

| # | Scenario | Expected |
|---|---|---|
| 1 | Open the club link on a phone-sized window and choose the game night; type a new name; Register; rank 3 games | Done in under 60 s; registration and ballot appear for the organiser (Story 1) |
| 2 | Register again with an existing name | Refused until an initial or nickname is added (FR-001a) |
| 3 | Through the open link, edit a seeded account holder's votes | Refused (FR-003) |
| 4 | Sign in as a member; nominate 3 games by name; try a 4th | 4th refused; games show BGG details (Story 3) |
| 4a | Through the open link, as a name-only member, nominate a game and add a tutorial link; as organiser, nominate for another member | Both saved with no sign-in asked; audited as "open link" and "proxy"; a feature that needs an account shows locked, marked "Login required" (FR-001b, FR-012, FR-012a) |
| 5 | As organiser, close the host call, then close voting (the default: phases close when the organiser decides); on a night set to a scheduled close, advance the clock past it | Each phase closes only on the organiser's click, however far the clock moves; the scheduled one closes within a minute; open-link vote changes refused after either |
| 5a | Open the help on each screen | Plain-language help appears, with no account needed (FR-033a) |
| 6 | As organiser, open Build tables; open a game in Voters by game; build tables with Borda | No game is chosen before this; the screen shows each game's points and Voters by game before any strategy is run, with By hand as the default; Voters by game lists everyone who voted for the game; the points match the worked example in the Borda unit tests; a draft of games and seats appears |
| 7 | Build tables By hand: pick the games that run, seat everyone with drag and with buttons; leave one unseated; Publish | Warning shown, publish allowed; a member marked new is flagged, with a warning at a game heavier than the newcomer weight limit; SMTP catcher shows "tables published" emails |
| 8 | Move one person; Publish again | Only that person is emailed |
| 9 | Open the club link on the night, signed out | First names only; the tutorial link shows on its table |
| 10 | Copy the WhatsApp reminder; export CSV and print view | Reminder contains the club link, opened on the night; exports list every participant and table |
| 11 | Check the audit trail | Every open-link change, proxy vote and override is listed with its channel |
| 12 | As organiser, change a signed-in member's message settings for them | Saved; listed in the audit trail with the organiser as actor (FR-027a) |

## Automated

```powershell
./Build.ps1 -Target Test
./Build.ps1 -Target IntegrationTest
./Build.ps1 -Target E2E
```

All must pass (Definition of done).
