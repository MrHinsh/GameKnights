---
purpose: Everyone is shown by their "Your name", exactly as stored, everywhere in the app (club link, tables, past nights, the Me menu), through the screen, the API and the MCP tools alike; the club link's name box says so.
paths:
  - src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs
  - src/Hosts/GameKnights.Api/Screens/SeatingScreen.cs
  - src/Hosts/GameKnights.Api/Screens/PastNightsScreen.cs
  - src/Hosts/GameKnights.Web/Shared/MainLayout.razor
  - src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/**
  - src/Seating/README.md
  - docs/guides/**
  - docs/specs/seating/behaviour.md
  - tests/**
  - src/Hosts/GameKnights.Web/wwwroot/app.css
  - tests/Api/GameNights/**
  - tests/Integration/PrivacyTests.cs
  - tests/E2E/AttendeeWithoutAccountJourneyTests.cs
  - tests/E2E/SameFirstNameTests.cs
  - tests/E2E/McpJourneyTests.cs
  - .specify/memory/constitution.md
  - docs/specs/rules.md
  - docs/guides/members.md
  - specs/42-decide-whether-visitors-may-see-every-me/**
---

# #42 Decide whether visitors may see every member's full name

Run: 62698837

## Sources read
- `docs/specs/lexicon.md`: a **Visitor** is someone on the public welcome page who is not a member; the **Club link** gives anyone holding it every upcoming night with no account. They are two different audiences, and the title only names the first.
- `docs/specs/rules.md` (Privacy and visibility): "First names. On the club link and published tables, people show by first name, with their surname's initial only when someone else on the same page shares the first name." "A visitor sees no nights, only the next night's date on the welcome page."
- `docs/specs/membership/behaviour.md` (Welcome page): a visitor sees only "Next night: <date>", no link, no other nights, so a visitor sees no member name at all today.
- `docs/specs/game-nights/README.md` and `behaviour.md`: Past nights and One past night are for club members only (the club link does not open them).
- `.specify/memory/constitution.md` VIII: picks are open, shown with first names, a surname initial only on a collision.
- `docs/guides/members.md:102`: members are told "Others see your first name, with your surname's initial only if someone else shares your first name."
- Code, as it stands: `OpenLinkScreen.cs:430-434` (club link shows an account holder by first name, a name-only member by the full name typed); `OpenLinkScreen.ShortNames` (first name plus initial on collision); `PastNightsViews.cs:33-39` (past night shows the host's full name, other players by first name); `PastNightsScreen.cs` (members only).
- Shared lexicon (`spec/lexicon.md` in nkda-speckit): not readable here (`../nkda-speckit` is absent from the worktree), so the repo's own lexicon was used alone.
- Prior decision: Q24 in `docs/archive/001-first-slice/decisions-2026-12-13.md`: public views use first names, organiser views may show full names. It said nothing about members-only pages.

## Reproduction

1. On the deployed test site, with no sign-in, `GET /api/n/{club link}/nights`.
2. `knownNames` holds 273 entries, all with a surname, none an account holder (counted, not recorded; per item.md).
3. The same view feeds the club-link page, the API and the MCP tools (`get_night`, `list_upcoming_nights`).

## Scope
- In (revised, D-2): every place the app names a person shows their "Your name" as stored: club link reads (`KnownNames`, `RegisteredPeople`, participants, picks, the person returned by add and register, the account-holder refusal), published tables, past nights and the Me menu; the club link's name box says how the name is shown. Screen, API and MCP read the same views.
- Out: the R23 claim-card redesign (pending design); the welcome page (shows no names).

## Rubber duck
Today a visitor sees no name at all, only the next night's date, so nothing is exposed to a visitor and the question looks answered: no. What the title may be reaching for is the next audience up, and there the app is inconsistent:
1. The club link shows account holders by first name, but name-only members by the whole name they were typed in as ("Bella Kirk"), because the rule is applied by kind of person, not as one policy. Yet `rules.md` says everyone shows by first name.
2. Past nights are members-only, yet show the host's full name while players show by first name. Members are told only that "others see your first name".
3. Q24 allowed full names in organiser views, which is not written into `rules.md`.
So the gaps: (a) the item does not say whether "visitor" means the welcome page or the club link; (b) whether a member-only page may use full names; (c) whether name-only members are covered by the first-name rule (they chose their own text, and may have typed only a first name); (d) who may see the full name of whom: the person themselves, organisers, other members; (e) hosts have a full name shown in Past nights but a first name on the club link for the same game night.

## Intent and outcome
A member can be told, and rely on, exactly who can see their full name. Hypothesis: one rule per audience (visitor, club link, member, organiser) removes today's inconsistencies. Signal: `rules.md`, the member guide and the screens, API and MCP tools agree, and a test per audience proves it.

## Vertical slice
### Step 1: Everyone is shown by their "Your name", everywhere
- Shows: a person reads exactly as their "Your name" on the club link ("Pick your name", who's coming, picks), the published tables, past nights and the Me menu; after a rename ("Hannah Hughes" to "MrHinsh") only the new name shows.
- Screen: club link pages unchanged in layout, with one hint under the name box (existing `note` style); the Me menu (`MainLayout.razor`) shows "Your name".
- API: club-link, seating and past-night reads return the stored name (`OpenLinkScreen.ShownNames`/`ToView`).
- MCP: `get_night` returns the same `OpenLinkView`.
- Data: not needed: "Your name" is the stored `DisplayName`.
- Tests: `ClubLinkNameTests` (names as typed), `PrivacyTests` (stored names shown, no emails), `MyPagesTests` (menu follows a rename, phone and desktop), `SameFirstNameTests`, `McpJourneyTests`.

## Permanent names
- API and MCP fields `name`, `names` and `hostName` (were `firstName`, `firstNames`, `hostFirstName`); approved by Martin, recorded in assessment.md.

## Decisions
- D-1 The word "visitor" in this item means the lexicon's Visitor (welcome page, not a member); the club link audience is treated as a separate case. Settled by: the lexicon definition.
- D-2 (revision, Martin): "Your name" is the only name that represents a person anywhere; no shortening. Approved with the revised assessment ("Accept as written").

## Questions
- Q-1 Is the question about the club link audience as well as the welcome-page visitor? settled: yes. Settled by: the issue's finding and `docs/specs/membership/behaviour.md`.
- Q-2 How are people named on the club link? settled: by "Your name" as typed (D-2).
- Q-3 Past nights' host full name: settled by D-2 (one name everywhere).
- Q-4 Organiser full names: settled by D-2.

## Proposed follow-ups
None.

## Architecture check
- VIII: reworded with Martin's approval to "shown with each person's "Your name"".
- IX Parity: screen, API and MCP read one view; the menu reads `GetMyAccountAsync`, the same operation as My account and `who_am_i`.
- Modular Monolith / Hexagonal: the display rule is one function, `OpenLinkScreen.ShownNames`, used by the seating and past-night screens; not copied.
Open findings: 0

## Principles check
- I No Harder Than the Sheet: holds (people pick the name they typed).
- II Rules, Not AI: not affected.
- III Organisers Have the Final Say: holds (organisers can rename a member).
- IV Keep Data Small, Keep It Fixable: holds (no new data).
- V Named After the Club's Work: not affected.
- VI Help on Every Screen: holds (the name box now says how the name is shown).
- VII Login Required Is Shown, Not Hidden: not affected.
- VIII Open Votes, Private Reasons: holds with the approved wording.
- IX Parity: holds.
- X Two Working Options at Every Extension Point: not affected.
- XI One Club per Deployment: not affected.
- XII Accessible on Phone and Desktop: holds (menu test at both widths).
- XIII No Design, No Page: not affected (no new page or layout; one line of help text in the existing style).
- XIV The App Carries the Workflow: not affected.
- XV Free and Open Source: not affected.

## Spec

Working spec: `specs/42-decide-whether-visitors-may-see-every-me/assessment.md` (revised; approved by Martin).

## Cause

Cause: The app had two names for a person besides "Your name": a shortened first name on public pages (applied only to account holders), and the sign-in service's name in the Me menu. "Your name" is what My account promises "How you show on nights and tables", and it is already unique. Confidence: high (code read: `OpenLinkScreen.ShortNames`, `MainLayout.razor:41`).

## Proposed fix

Fix: Show the stored "Your name" everywhere (`OpenLinkScreen.ShownNames`/`ToView`, used by the seating and past-night screens), the Me menu reads "Your name" from `GetMyAccountAsync`, the club link's name box gets a hint, and rules.md, the guides, the seating behaviour spec, the Seating README and constitution VIII say the same.

## End-to-end scenarios
- `MyPagesTests.The_Me_menu_names_you_by_Your_name_and_follows_a_rename` at phone and desktop.
- `SameFirstNameTests`: two people sharing a first name show by their own names, at 375 and 1280.
- `AttendeeWithoutAccountJourneyTests`: "You're Sasha Newcomer on this device."
- `McpJourneyTests`: `get_night` returns names as typed.

Design approved: not needed: no new page or layout; one help line in the existing `note` style, the menu shows a different name in the same place, and the filter choice list is capped at 22rem (was 34rem) so longer names stay on screen at 1280 wide; Martin approved this change in this session ("Accept as written").

## Code check
Checked against main at 2acd111.
- Public pages shorten names (`OpenLinkScreen.ShortNames`): to change.
- Me menu shows `User.Identity.Name` (`MainLayout.razor:41`): to change.

Slice reached: Step 1 Shows: true by `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs` (`ShownNames`/`ToView`; proven by `tests/Api/GameNights/ClubLinkNameTests.cs`) and `src/Hosts/GameKnights.Web/Shared/MainLayout.razor` (proven by `tests/E2E/MyPagesTests.cs`). Screen: `MainLayout.razor`, `GameNightPage.razor`, `NightsListPage.razor`. API: `OpenLinkScreen.cs`, `SeatingScreen.cs`, `PastNightsScreen.cs`. MCP: not needed: `NightTools.cs` returns the same `OpenLinkView`. Data: not needed: "Your name" is the stored `DisplayName`.

## Docs reconciled
- docs/specs/: `docs/specs/rules.md` (Your name), `docs/specs/seating/behaviour.md` (players by their "Your name").
- docs/guides/: `members.md`, `hosts.md`.
- src/ READMEs: `src/Seating/README.md` (tables show each person by their "Your name").
- root README.md: not needed: it does not describe name display.
- Constitution VIII: approved wording.
- `/speckit-analyze`: not applicable: a Bug has an assessment, not a spec, plan, data model, contracts or tasks.

## Docs updated
- people: `docs/specs/rules.md`: People show everywhere by their "Your name", exactly as they typed it
- people: `docs/guides/members.md`: Everyone sees you by your "Your name", exactly as you typed it
- seating: `docs/specs/seating/behaviour.md`: players by their "Your name"
- library: `docs/specs/library/behaviour.md`: each person shows by their "Your name", exactly as stored
- hosts: `docs/specs/hosts/README.md`: the person's "Your name" as a Me menu
- game-nights: `docs/specs/game-nights/behaviour.md`: shows by their "Your name", exactly as stored
- selection: `docs/specs/selection/behaviour.md`: headed with the person's "Your name"

## Output done evidence

Checked by hand on the test site (ssbg, version 0.0.672-agent-funny-sinoussi-930d00.22+3560375) in Martin's browser, signed in as Martin, with the club's real data:
- Desktop, club-link night page: the one attendee shows as "MrHinsh" (the stored "Your name"), and the Me menu reads "MrHinsh". The page doesn't scroll sideways.
- Phone (375px frame), same page: the bottom tab reads "Me". The sign-in service's name appears nowhere, and the page doesn't scroll sideways.
- Desktop, past night of 2026-12-07 (9 tables): every player and host shows by their full "Your name", for example "Hosted by MrHinsh". The help reads "Each person by their "Your name".", and the past-nights API returns `names` and `hostName`.
- Phone (375px frame), same past night: the tables show the same names, and the page doesn't scroll sideways.
- Visitor (no sign-in), club-link nights list and night page: the hint "How you show to everyone with the club link…" is under the name box. No email address is in the page.
No test data was created.


Confidence: 90%
Reasons:
- The automated proof passed on 3560375, the blind review found 0 open findings, and the hand check on the deployed site matched the spec on desktop and phone.
- Not covered by hand: renaming an account on the live site, which was left out so as not to change real data. MyPagesTests covers it end to end.


## Feature check

Confidence: 90%
Reasons:
- Every screen #42 changes was checked on the deployed site with real data, on desktop and a 375px phone frame, and matched the spec.
- A rename is covered end to end by MyPagesTests, not done by hand on live data.
