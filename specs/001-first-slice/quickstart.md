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
| 1 | Open the game night's open link on a phone-sized window; type a new name; Register; rank 3 games | Done in under 60 s; registration and ballot appear for the organiser (Story 1) |
| 2 | Register again with an existing name | Refused until an initial or nickname is added (FR-001a) |
| 3 | Through the open link, edit a seeded account holder's votes | Refused (FR-003) |
| 4 | Sign in as a member; nominate 3 games by name; try a 4th | 4th refused; games show BGG details (Story 3) |
| 5 | Advance the clock past voting close | Phase closes; open-link vote changes refused |
| 6 | As organiser, open Build tables; open a game in Voters by game; build tables with Borda | Nothing is scored before this; Voters by game lists everyone who voted for the game; Borda's points match the worked example in the Borda unit tests; a draft of games and seats appears |
| 7 | Build tables By hand: pick the games that run, seat everyone with drag and with buttons; leave one unseated; Publish | Warning shown, publish allowed; SMTP catcher shows "tables published" emails |
| 8 | Move one person; Publish again | Only that person is emailed |
| 9 | Open the tables link signed out | First names only |
| 10 | Copy the WhatsApp reminder; export CSV and print view | Reminder contains the open link; exports list every participant and table |
| 11 | Check the audit trail | Every open-link change, proxy vote and override is listed with its channel |

## Automated

```powershell
./Build.ps1 -Target Test
./Build.ps1 -Target IntegrationTest
./Build.ps1 -Target E2E
```

All must pass (Definition of done).
