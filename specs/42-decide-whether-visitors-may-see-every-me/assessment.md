# Bug Assessment: Club link shows every name-only member's full name

- **Slug**: 42-decide-whether-visitors-may-see-every-me
- **Created**: 2026-12-15
- **Source**: pasted text (issue #42, UX-0009); also `specs/42-decide-whether-visitors-may-see-every-me/item.md`
- **Verdict**: valid
- **Severity**: medium

## Report (verbatim)

> **Finding:** UX-0009 (Medium, privacy)
> Without signing in, the "Pick your name" list shows 273 full names.
> Acceptance criteria: the decision is recorded in the spec; if names stay visible, the welcome text says so.

Filed as a decision question, but the code contradicts `docs/specs/rules.md:166` (people on the club link show by first name), so it is also a defect.

## Symptom

Anyone holding only the club link (no sign-in) gets name-only members' full names ("Bella Kirk") in the "Pick your name" list and registered list. Expected: first name, plus surname initial only on a clash (rules.md:166, constitution VIII, members guide line 102).

## Reproduction

1. On the deployed test site, with no sign-in, `GET /api/n/{club link}/nights`.
2. `knownNames` holds 273 entries, all with a surname, none an account holder (counted, not recorded; per item.md).
3. The same view feeds the club-link page, the API and the MCP tools (`get_night`, `list_upcoming_nights`).

## Suspected Code Paths

- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs:433-434` `LinkView` — shortens account holders to the first name but passes a name-only member's `DisplayName` through whole.
- `OpenLinkScreen.cs:411-428` `ShortNames` — the existing first-name-plus-initial rule; not applied to `knownNames`/`registeredPeople`.
- `OpenLinkScreen.cs:357` — the "account-holder" refusal names the account holder by `DisplayName` (full).
- `OpenLinkScreen.cs:430` `ToView` — full `DisplayName`, used by other callers.
- `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/GameNightPage.razor:206`, `NightsListPage.razor:54` — the "Pick your name" markup; it needs no change if the view carries short names.

## Root Cause Hypothesis

The first-name rule is applied by kind of person (accounts only), not as one policy for everything the club link shows. Name-only members were assumed to have typed what they want shown. Confidence: high (code read plus the item's reproduction on the test site; I did not re-run the request).

## Proposed Remediation (revised)

**Revision**: Martin's direction after the build: "Your name" is the only name the app uses for a person. It is already unique in the club (`docs/specs/people/README.md:26`), and My account already says it is "How you show on nights and tables". The shortening rule overrode it, and the top menu showed the sign-in service's name instead. What changed: the shortening is removed; everyone shows by "Your name" exactly as typed; the club link's name box says what is shown; the menu shows "Your name".

**Preferred**:
- Wherever the app names a person (club link nights list and night page, published tables, past nights, the person returned by add and register, the account-holder refusal), show their "Your name" (`DisplayName`) exactly as stored. Remove `ShortNames` and the first-name cut (`FirstName`) from these views. One view feeds the screen, the API and MCP, so parity holds in one commit.
- A person's "Your name" starts as the name they were imported or added with (for example "Hannah Hughes"). Once they change it (for example to "MrHinsh"), only the new name represents them anywhere in the app: pages, the menu, tables, past nights, the API and MCP. No other name text (the sign-in service's name, the old name) is shown for them.
- The top menu (`MainLayout.razor:41`) shows the signed-in person's "Your name", not the sign-in service's name (`User.Identity.Name`).
- The club link's "Your name" box gets a hint with the same meaning as My account's: "How you show to everyone with the club link. Use a first name or nickname if you'd rather not show your surname." Text only; no layout change.
- Record the rule in `rules.md`, `members.md` and constitution VIII (wording below).

**Alternatives**:
- Keep shortening (the approved first version). Rejected by Martin: it overrides the name each person chose.

**Files likely to change**:
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`, `SeatingScreen.cs`, `PastNightsScreen.cs`/`PastNightsViews.cs`
- `src/Hosts/GameKnights.Web/Shared/MainLayout.razor`
- `src/GameNights/GameKnights.GameNights.Razor/Pages/OpenLink/GameNightPage.razor`, `NightsListPage.razor` (hint text)
- `docs/specs/rules.md`, `docs/guides/members.md`, `.specify/memory/constitution.md`
- Tests: `tests/Api/GameNights/**`, `tests/Integration/PrivacyTests.cs`, the affected E2E tests

**Tests to add or update**:
- API: club-link reads, tables and past nights return each person's "Your name" as stored; a renamed account holder shows by the new name.
- E2E: the menu shows "Your name" after a rename; the club link shows names as typed at phone and desktop.
- MCP: `get_night` returns the same names.
- `PrivacyTests`: replace the surname checks with "shows exactly the stored name".

## Risks & Considerations

- Names already typed in full (273 on the test site) show in full to anyone with the link. That is each person's chosen name; an organiser or the person can rename it.
- Two people can have very similar names; the uniqueness check already refuses an exact match.
- Past nights' host full name and the organiser full names follow-up are settled by this rule (one name everywhere).

## Rule wording (for approval)

`docs/specs/rules.md:166`:

> **Your name.** People show everywhere by their "Your name", exactly as they typed it. It is unique in the club. Use a first name or nickname if you'd rather not show your surname.

`docs/guides/members.md:102`:

> Everyone sees you by your "Your name", exactly as you typed it. Use a first name or nickname if you'd rather not show your surname.

Constitution VIII, first sentence:

> Picks are open, shown with each person's "Your name".

## Decisions

- Welcome text: unchanged. The welcome page shows no names; the club link's name box carries the hint instead.
- The issue's acceptance criterion ("if names stay visible, the welcome text says so") is met by the name box's hint, where the name is typed.
## Assumptions
- "Your name" is the stored `DisplayName`, and My account changes it. Validated: `PeopleApplication.cs:398-408` renames `me` and checks uniqueness.
- The layout can read the signed-in person's name. Validated: `MainLayout.razor:3` injects `IClubApi`, which has `GetMyAccount`-style reads (`who_am_i` returns `name`).

- Every reader of `knownNames`/`registeredPeople` picks by id, not by name text. Validated: `NightsListPage.razor:275`, `PicksPage.razor:82`, `GameNightPage.razor:191,210` all match on `Id`.
- The MCP club-link reads return the same `OpenLinkView`. Validated: `NightTools.cs:30` returns `OpenLinkView`.
- No E2E test selects a name by its full-name label. Not validated: checked by Fable's read only; the merge-queue E2E run will show it.

## Permanent names

- API and MCP field `name` (was `firstName`) on who's coming (`ParticipantView`) and who picked a game (`PickerView`).
- API and MCP fields `names` and `hostName` (were `firstNames` and `hostFirstName`) on published tables (`PublicTableView`).
Approved by Martin in this session ("Accept as written").