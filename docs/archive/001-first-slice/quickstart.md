# Quickstart: Validate the First Slice

## Prerequisites

.NET 10 SDK, WSL Containers (WSL 3.0.4 or later) with Aspire CLI 17 or later, PowerShell 7, and Playwright's Chromium for the end-to-end tests.

## Run

```powershell
./Build.ps1 -Target Run
```

**Required baseline:** SQLite everywhere. The current AppHost still starts SQL Server; this is
the recorded F11/T255 delivery gap, not the approved local architecture. T255 must align the normal
Run workflow and integration fixtures, then re-run these scenarios. Local audit used an isolated
SQLite Host, recorded BGG stub, development sign-in and anonymised scenario; it did not establish
normal Aspire readiness or real-service delivery.

## Validate

| # | Scenario | Expected |
| --- | --- | --- |
| 1 | Open the club link on a phone-sized window and choose the game night; type a new name; Register; rank 3 games | Done in under 60 s; registration and ballot appear for the organiser (Story 1) |
| 2 | Register again with an existing name | Refused until an initial or nickname is added (FR-001a) |
| 3 | Through the club link, edit a seeded account holder's votes | Refused (FR-003) |
| 4 | Sign in as a member; nominate 3 games by name; try a 4th | 4th refused; games show BGG details (Story 3) |
| 4a | Through the club link, as a name-only member, nominate a game and add a tutorial link; as organiser, nominate for another member | Both saved with no sign-in asked; audited with the channels "open link" (the club link) and "proxy"; a feature that needs an account shows locked, marked "Login required" (FR-001b, FR-012, FR-012a) |
| 5 | As organiser, close the host call, then close voting (the default: phases close when the organiser decides); on a night set to a scheduled close, advance the clock past it | Each phase closes only on the organiser's click, however far the clock moves; the scheduled one closes within a minute; vote changes through the club link refused after either |
| 5a | Open the help on each screen | Plain-language help appears, with no account needed (FR-033a) |
| 6 | As organiser, open Build tables; open a game in Voters by game; build tables with Borda | No game is chosen before this; the screen shows each game's points and Voters by game before any strategy is run, with By hand as the default; Voters by game lists everyone who voted for the game; the points match the worked example in the Borda unit tests; a draft of games and seats appears |
| 7 | Build tables By hand: pick the games that run, seat everyone with drag and with buttons; leave one unseated; Publish | Warning shown, publish allowed; a member marked new is flagged, with a warning at a game heavier than the newcomer weight limit; SMTP catcher shows "tables published" emails |
| 7a | As organiser, open the placement rules admin page: turn on Keep-apart pairs and add a pair; build tables with Borda; then By hand seat the pair at one table | Borda never seats the pair together, and anyone it could not seat is listed on the draft with the reason; By hand shows a warning on the seat, the organiser may leave it, and the audit trail lists the override (FR-043 to FR-046) |
| 7b | Turn on Newcomers off heavy games and Newcomers at teaching tables; set a nomination to "Willing to teach"; build with Borda with a newcomer among the voters | The newcomer is not put at a game above the weight limit unless they ranked it; the teaching table shows a hint for them; turning a rule off for this night removes its effect (FR-043, FR-046) |
| 7c | As a host, leave a nomination's teaching choice alone, then set "Must watch a video" | "Watch a video" shows by default, then "Must watch a video", on the vote screen, the game night page, Build tables and the published tables on the club link; nothing is blocked (FR-012b) |
| 7d | As a voter on the club link, rank a game and save; then choose "Needs a teach" for it; as its host, open the host call; as organiser, open the game in Voters by game | The ballot saves with no answer; the answer saves and can be changed; the host sees a count of likely players who need a teach, with no names; Voters by game shows each voter's answer; nothing is filled in for the voter (FR-016d) |
| 8 | Move one person; Publish again | Only that person is emailed |
| 9 | Open the club link on the night, signed out | First names, with surname initials only for collisions (Q24); the tutorial link shows on its table |
| 10 | Copy the WhatsApp reminder; export CSV and print view | Reminder contains the club link, opened on the night; exports list every participant and table |
| 11 | Check the audit trail | Every change through the club link, proxy vote and override is listed with its channel |
| 12 | As organiser, look for a member's settings on Members; try to open a signed-in member's settings | No Settings link; `/organiser/members/{id}/settings` is not found; not possible: settings are the member's own, on `/me` (FR-027a, withdrawn 2026-12-10, plan NM-35) |
| 13 | Signed out, in a browser that has never opened the club link, open the bare site address | The public home page: the club's logo (SSBG theme) and name, "Sign up for game night and pick the games you'd like to play. No account needed.", the three steps (Find the link, Add your name, Find your table), the message to get the link from an organiser and "Sign in"; no game nights (FR-001c, FR-001d) |
| 14 | As organiser, reset the club link on Members; open the old link, then "Sign in instead" on it; open an address that doesn't exist; signed out, open `/organiser` | The old link no longer works; `/join/` on it lands on the "link not valid" notice; "Page not found" (404); straight to sign-in (`/sign-in`), then back to `/organiser` once signed in; every one in the club's layout and theme (FR-004, FR-038a, FR-038b) |
| 15 | As system admin, switch the club's theme between neutral and SSBG | Neutral: light, the club's initials in the header, no logo. SSBG: dark, with the logo in the header, on the home page and on the centred pages; OK, warning and error messages keep their hues, in lighter tints on the dark theme (FR-038) |
| 16 | Change notification email, confirm replacement, clear it and try stale token | Pending replacement does not replace active confirmed address until confirmed; clear stops delivery and invalidates pending token; organisers see status only (Q05/Q06, FR-027c). No SMTP means pending remains unconfirmed. |

## Automated

```powershell
./Build.ps1 -Target Test
./Build.ps1 -Target IntegrationTest
./Build.ps1 -Target E2E
```

All must pass (Definition of done).

## Amended acceptance scenarios — Q01–Q46

All are **not yet re-run against an implemented candidate**. T082/T271 must record revision, configuration, result and evidence for every original and added scenario; this document update is not a result.

| Scenario | Required outcome |
|---|---|
| Open night, then change parent mode/policy settings/order; build two proposals around a rule-data change | Night configuration stays frozen unless explicitly changed; each proposal captures current rule data without mutating older proposals. Stronger game/policy rules outrank target four. |
| Configure series through API/MCP, edit only name in web | Untouched mode/method/capacity/table/phase/reminder settings preserved. |
| Name-only participant selects existing name and enables phone + desktop | Both devices receive eligible selected kinds; no account/pairing needed. Sign-out stops only that browser, clears access and leaves other device working. |
| Change/import notification email | Pending replacement never active until confirmed; previous confirmed active until removed/replaced; organisers see status only, including audit. |
| Organiser sends all/night/individual message | Plain subject/safe Markdown preview and reachable counts; explicit idempotent send; correct authorised audience and per-device outcomes, no exposed addresses. |
| Add/remove system admin and concurrent last-admin removal | Confirm both; last remains atomically; self-removal loses Admin immediately. |
| Mixed custom/BGG export and old/new import | Every portable reference/config/contact/preference retained; existing target values/settings preserved; no account ownership created; structured errors/warnings; no anonymity claim. |
| Backup and recovery on copied local environment | Weekly Tuesday03:00 club-local/30 default and DST-safe due runs; complete app state and external dependency recovery; exact-name/pre-backup/maintenance/readiness/failure handling; no automatic broadcast/replayed sends. |
| Local visual candidate and print | Both themes, phone/desktop/breakpoints/large text, accessible rank controls, readable accent help/admin rows, viewport-clamped tooltip and actual paper/PDF pagination. |

Use approved private input only for the existing fresh-local-app `tools/club-import/Test-GoLive.ps1` rehearsal. Keep private files untouched except explicitly authorised entries; never commit input/contact data. Obtain Martin's built local preview approval before push; hosted real-service acceptance follows separately authorised deployment.
