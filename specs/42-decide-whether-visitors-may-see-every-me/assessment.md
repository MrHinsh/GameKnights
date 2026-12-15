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

## Proposed Remediation

**Preferred**: In `OpenLinkScreen`, build one `ShortNames` clash set per page covering name-only members, registered people and hosts. Use it for `KnownNames`, `RegisteredPeople` and the person returned by add and register, and in the "account-holder" refusal. Lengthen the surname initial ("Bella Ki." / "Bella Ko.") only where first name and initial still clash. Stored names stay unchanged. One change covers screen, API and MCP, so parity holds in one commit. Record the clash rule in `rules.md` and the members guide (exact wording below). The welcome text is unchanged: names do not stay visible, so the issue's second criterion does not apply, and the welcome page shows no names.

**Alternatives**:
- Keep full names for name-only members and say so in the welcome text. This is the issue's second branch, but it contradicts rules.md and the members guide and leaves accounts and name-only members treated differently.
- Make the list searchable (type to find) instead of listed. A larger change that needs a design, and it still exposes names.

**Files likely to change**:
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`
- `docs/specs/rules.md`, `docs/guides/members.md`, and the reconciled spec, plan and contracts (per AGENTS.md)
- `tests/Api/GameNights/**`, `tests/Integration/PrivacyTests.cs`

**Tests to add or update**:
- API: both club-link reads (nights list, night) contain no name-only member's full name.
- Clash and lengthened-initial cases; one person reads the same in every list on a club-link page (published tables keep their own clash set in `SeatingScreen`, out of scope).
- `PrivacyTests` extended to name-only members; a parity test covering the MCP tools.

## Risks & Considerations

- A name-only member who typed only a first name, or a single-word name, stays as typed.
- Picking is by id, so shortening cannot change who is picked. On a clash, "Bella K." must stay distinguishable for the person choosing.
- Past nights shows the host's full name to members (`PastNightsViews.cs:33-39`) and Q24 allows organiser full names; both are out of scope and proposed as follow-ups.
- Screen, API and MCP must change in the same commit (AGENTS.md parity rule).

## Rule wording (for approval)

`docs/specs/rules.md:166`, and the same sentence in `docs/guides/members.md:102`, become:

> **First names.** On the club link and published tables, people show by first name, with their surname's initial only when someone else on the same page shares the first name; where the initial is shared too, enough of the surname to tell them apart.

## Decisions

- Welcome text: unchanged. Names no longer stay visible on the club link; the welcome page shows none. Settled by: the issue's acceptance criteria and `docs/specs/membership/behaviour.md`.
- Organisers on the club link: first names like everyone. The club link is the anonymous audience and does not know who holds it; Q24's organiser full names apply to organiser views, which are out of scope. Settled by: `rules.md:166`.

## Assumptions

- Every reader of `knownNames`/`registeredPeople` picks by id, not by name text. Validated: `NightsListPage.razor:275`, `PicksPage.razor:82`, `GameNightPage.razor:191,210` all match on `Id`.
- The MCP club-link reads return the same `OpenLinkView`. Validated: `NightTools.cs:30` returns `OpenLinkView`.
- No E2E test selects a name by its full-name label. Not validated: checked by Fable's read only; the merge-queue E2E run will show it.

## Permanent names

None.