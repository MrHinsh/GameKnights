---
purpose: Anyone holding only the club link sees name-only members by first name (surname initial only on a clash), as rules.md already requires, in the "Pick your name" list and the registered list, through the screen, the API and the MCP tools alike.
paths:
  - src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs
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
- In: the club-link night and nights-list reads (`KnownNames`, `RegisteredPeople`, and the person returned when a name is added or registered) show every person by short name, using the existing `ShortNames` rule. One change in `OpenLinkScreen` covers the web page, the API operation and the MCP tools, which all read the same view.
- Out: Past nights' host name and organiser full names (Q-3, Q-4: members-only and organiser audiences, not the club link; proposed follow-up); the R23 claim-card redesign (pending design); the welcome page (already shows no names).

## Rubber duck
Today a visitor sees no name at all, only the next night's date, so nothing is exposed to a visitor and the question looks answered: no. What the title may be reaching for is the next audience up, and there the app is inconsistent:
1. The club link shows account holders by first name, but name-only members by the whole name they were typed in as ("Bella Kirk"), because the rule is applied by kind of person, not as one policy. Yet `rules.md` says everyone shows by first name.
2. Past nights are members-only, yet show the host's full name while players show by first name. Members are told only that "others see your first name".
3. Q24 allowed full names in organiser views, which is not written into `rules.md`.
So the gaps: (a) the item does not say whether "visitor" means the welcome page or the club link; (b) whether a member-only page may use full names; (c) whether name-only members are covered by the first-name rule (they chose their own text, and may have typed only a first name); (d) who may see the full name of whom: the person themselves, organisers, other members; (e) hosts have a full name shown in Past nights but a first name on the club link for the same game night.

## Intent and outcome
A member can be told, and rely on, exactly who can see their full name. Hypothesis: one rule per audience (visitor, club link, member, organiser) removes today's inconsistencies. Signal: `rules.md`, the member guide and the screens, API and MCP tools agree, and a test per audience proves it.

## Vertical slice
### Step 1: Someone holding only the club link sees name-only members by first name
- Shows: the club link's "Pick your name" list and registered list show "Bella" (or "Bella K." on a clash), never "Bella Kirk".
- Screen: club link nights list and night page, unchanged markup; names come from the view.
- API: `GET` club-link nights and night operations return short names in `knownNames`/`registeredPeople`.
- MCP: `get_night` and `list_upcoming_nights` (club-link reads) return the same view.
- Data: not needed: names are stored whole; only what is shown changes.
- Names: one clash set per page, everyone that page shows (name-only members, registered people and hosts), so one person reads the same in every list. Where two people share both the first name and the surname initial, the surname is lengthened until they differ ("Bella Ki." / "Bella Ko."); never the full surname unless that is the only difference left. The person returned by add and register carries the same short name the list shows. The "account-holder" refusal (`OpenLinkScreen.cs:357`) names the account holder by first name too.
- Tests: API tests assert the JSON of both club-link reads (nights list, night) contains no name-only member's full name; tests for the clash and lengthened-initial cases; `PrivacyTests` extended to name-only members.

## Permanent names
None.

## Decisions
- D-1 The word "visitor" in this item means the lexicon's Visitor (welcome page, not a member); the club link audience is treated as a separate case. Settled by: the lexicon definition.

## Questions
- Q-1 Is the question about the club link audience as well as the welcome-page visitor? settled: yes. The welcome page shows no names; the finding (UX-0009, 273 full names without signing in) is the club link's "Pick your name" list. Settled by: the issue's finding and `docs/specs/membership/behaviour.md`.
- Q-2 Should name-only members show by first name on the club link? settled: yes. Settled by: `docs/specs/rules.md:166` ("On the club link and published tables, people show by first name, with their surname's initial only when someone else on the same page shares the first name"), constitution VIII and `docs/guides/members.md:102`.
- Q-3 Past nights host full name: out of scope (members-only page, not the club link); proposed follow-up.
- Q-4 Organiser full names in `rules.md`: out of scope (organiser audience); proposed follow-up.

## Blind review responses
- Constitution VIII: the first blind review found it out of step with rules.md. Martin approved the exact wording in this session ("Accept as written"): "a surname initial only when two names collide; where the initial is shared too, enough of the surname to tell them apart".
- Docs reconciliation: a Bug has an assessment, not a spec, plan, data model, contracts or tasks, so `/speckit-analyze` has nothing to compare. The assessment, rules.md, members.md and constitution VIII all carry the same wording. The READMEs need no change. The only one that mentions name display is `src/Seating/README.md:32` ("first names only"), and that is still true.
- Two people with the same full name: they cannot both exist, because a person's name is unique in the club (`docs/specs/people/README.md:26`).
- `list_upcoming_nights` returns no person names (`NightTools.NightSummary`), so only `get_night` has names to test; `McpJourneyTests` covers it.
- E2E pick list at phone and desktop: `SameFirstNameTests` runs at 375 and 1280 and checks the "Pick your name" rows show no full surname. `AttendeeWithoutAccountJourneyTests` checks the added name reads by first name only. The Integration `PrivacyTests` checks the club-link JSON.
- Nights list compared with the night page: the rule applies per page ("someone else on the same page", rules.md:166). The nights list names only name-only members, so it compares only them.

## Proposed follow-ups
- Past nights shows the host's full name to members while players show by first name (`PastNightsViews.cs:33-39`); and Q24's organiser full-name allowance is not written into `rules.md`.

## Architecture check
- Constitution VIII (Open Votes, Private Reasons): a full name on an open page would break the first-name wording; settled by Q-2 and Q-3. Today's name-only display and the host's full name on Past nights already differ from it.
- IX Parity: any display change needs the same policy in the screen, the API operation and the MCP tool, in one commit. Not broken by a decision-only item.
- Modular Monolith / Hexagonal: the display policy is `OpenLinkScreen.ShortNames`/`ToView` in the API host, while Past nights reuses it from another screen; a change should stay in one shared place and not be copied per module. Noted for the follow-up item, not broken by this one.
VIII is what this fix restores; IX parity holds because screen, API and MCP share the one view; the display policy stays in `OpenLinkScreen.ShortNames`, not copied.
Open findings: 0

## Principles check
- I No Harder Than the Sheet: holds (pick list still works; names stay distinguishable).
- II Rules, Not AI: not affected.
- III Organisers Have the Final Say: not affected.
- IV Keep Data Small, Keep It Fixable: holds (stored names unchanged).
- V Named After the Club's Work: not affected.
- VI Help on Every Screen: not affected.
- VII Login Required Is Shown, Not Hidden: not affected.
- VIII Open Votes, Private Reasons: holds (this fix restores first names on the club link).
- IX Parity: holds (screen, API and MCP read the one view).
- X Two Working Options at Every Extension Point: not affected.
- XI One Club per Deployment: not affected.
- XII Accessible on Phone and Desktop: not affected.
- XIII No Design, No Page: not affected (no markup change).
- XIV The App Carries the Workflow: not affected.
- XV Free and Open Source: not affected.
## Spec

Working spec: `specs/42-decide-whether-visitors-may-see-every-me/assessment.md` (the bug assessment the operator approves).

## Cause

Cause: The first-name rule is applied by kind of person (accounts only), not as one policy for everything the club link shows. Name-only members were assumed to have typed what they want shown. Confidence: high (code read plus the item's reproduction on the test site; I did not re-run the request).

The first-name rule is applied by kind of person (accounts only), not as one policy for everything the club link shows. Name-only members were assumed to have typed what they want shown. Confidence: high (code read plus the item's reproduction on the test site; I did not re-run the request).


## Proposed fix

Fix: Preferred: In OpenLinkScreen, build one ShortNames clash set per page covering name-only members, registered people and hosts. Use it for KnownNames, RegisteredPeople and the person returned by add and register, and in the "account-holder" refusal. Lengthen the surname initial ("Bella Ki." / "Bella Ko.") only where first name and initial still clash. Stored names stay unchanged. One change covers screen, API and MCP, so parity holds in one commit. Record the decision in the spec (rules.md) and in the members guide; the welcome text stays unchanged (assessment.md, Decisions).

**Preferred**: In `OpenLinkScreen`, build one `ShortNames` clash set per page covering name-only members, registered people and hosts. Use it for `KnownNames`, `RegisteredPeople` and the person returned by add and register, and in the "account-holder" refusal. Lengthen the surname initial ("Bella Ki." / "Bella Ko.") only where first name and initial still clash. Stored names stay unchanged. One change covers screen, API and MCP, so parity holds in one commit. Record the decision in the spec (rules.md) and in the members guide; the welcome text stays unchanged (assessment.md, Decisions).

**Alternatives**:
- Keep full names for name-only members and say so in the welcome text. This is the issue's second branch, but it contradicts rules.md and the members guide and leaves accounts and name-only members treated differently.
- Make the list searchable (type to find) instead of listed. A larger change that needs a design, and it still exposes names.

**Files likely to change**:
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`
- `docs/specs/rules.md`, `docs/guides/members.md`, and the reconciled spec, plan and contracts (per AGENTS.md)
- `tests/Api/GameNights/**`, `tests/Integration/PrivacyTests.cs`

**Tests to add or update**:
- API: both club-link reads (nights list, night) contain no name-only member's full name.
- Clash and lengthened-initial cases; one person reads the same in every list on the page.
- `PrivacyTests` extended to name-only members; a parity test covering the MCP tools.

## End-to-end scenarios
- `OpenLinkJourneyTests` (club link, no sign-in): the "Pick your name" list and registered list show "Bella" or "Bella Ki."/"Bella Ko." on a clash, never a name-only member's full name.
- `PrivacyTests` (E2E): someone holding only the club link sees no full surname for a name-only member on the nights list or night page, at phone and desktop width.
- `SameFirstNameTests`: two people sharing a first name read the same short name in every list on the page, and the person returned by add and register matches the list.
- `McpJourneyTests`: `get_night` and `list_upcoming_nights` return the same short names as the club-link page and API.

Design approved: not needed: no markup or layout changes; only the name text the existing views carry changes.

## Code check
Checked against main at 2acd111.
- Club link shows name-only members by first name: not built (`OpenLinkScreen.cs` `LinkView` passes `DisplayName` whole).
- One clash set per club-link page, lengthened initial on a shared initial: not built (`ShortNames` gives identical labels on a shared initial).
- Returned person and account-holder refusal by short name: not built (`LinkView`; `OpenLinkScreen.cs` refusal uses `DisplayName`).
- Rule wording in rules.md and members guide: not built.

Slice reached: Step 1 Shows: true by `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs` (`LinkViews`/`ShortNames`; proven by `tests/Api/GameNights/ClubLinkNameTests.cs`). Screen: not needed: the club-link pages show the view's names unchanged in markup; their names change through `OpenLinkScreen.cs`. API: `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`. MCP: not needed: `NightTools.cs` returns the same `OpenLinkView`, changed in `OpenLinkScreen.cs`. Data: not needed: stored names unchanged.

## Docs reconciled
- docs/specs/: `docs/specs/rules.md` changed: First names now adds "where the initial is shared too, enough of the surname to tell them apart".
- docs/guides/: `docs/guides/members.md` changed: "if they share the initial too, enough of your surname to tell you apart".
- src/ READMEs: not needed: no src/ README describes name display (searched for "initial" in src/**/*.md).
- root README.md: not needed: it does not describe name display.

## Docs updated
- people: `docs/specs/rules.md`: where the initial is shared too, enough of the surname to tell them apart
- people: `docs/guides/members.md`: enough of your surname to tell you apart

## Output done evidence
- Automated: full suite on d553b0c: 1,555 tests; the only 3 failures were E2E expectations of the old full names, updated and re-run (E2E 0 failed); Architecture tests pass.
- Manual, local run of this branch (`Build.ps1 -Target Run`), signed out: added "Quinn Kirkwood", "Quinn Kowalski", "Rowan Tasker" through the club link. `knownNames` returned "Quinn Ki.", "Quinn Ko.", "Rowan"; no entry with a surname. The add call returned the short name.
Confidence: 92%
Reasons:
- Cause and fix proven by API, integration and E2E tests and by hand.
- Not yet seen on the deployed site (the gate after merge).

## Feature check
On d553b0c, run locally (`Build.ps1 -Target Run`), signed out:
- Club link nights list, desktop (1024): works; "Pick your name" shows "Quinn Ki.", "Quinn Ko.", "Rowan"; matches the design canvas (no markup change). Screenshot taken in the session.
- Club link night page, phone (375x812): works; "Who's coming" shows first names; "Been before? Pick your name" shows "Quinn Ki.", "Quinn Ko.", "Rowan"; matches the design canvas. Screenshot taken in the session.
- Other journeys: not affected by this change (only name text from `OpenLinkScreen`); covered by the E2E suite, 0 failed.
Confidence: 90%
Reasons:
- The two pages this change touches checked by hand at phone and desktop width.
- The rest of the journey list relies on the E2E run, not a hand check.