# Bug Assessment: Pages fail WCAG 2.2 AA checks, and phone layouts clip or hide controls

- **Slug**: 52-pages-fail-wcag-2-2-aa-checks-and-phone
- **Created**: 2026-12-15
- **Source**: GitHub issue #52 (read with `gh issue view 52`; no URL fetched)
- **Verdict**: valid
- **Severity**: high

## Report (summarized)

Issue #52. `tests/E2E/AccessibilityTests.cs` skips pages whose only axe violations are three recorded in `KnownProductBugs` (lines 116-121):

- `color-contrast`: the shared help note's "Help:", the night eyebrow and date, game facts.
- `label-content-name-mismatch`: buttons whose aria-label lacks their visible text ("Move up", "Close now", "Open now").
- `aria-valid-attr-value`: Stats tabs name an `aria-controls` panel that is not in the page.

It also lists phone and readability defects from the 13 December audit (completion-plan.md F07, V01 to V11, revision `97d33a7`, not re-checked since). They are the picks page, system admin pages, the Stats tooltip, Notifications and Dashboard, and policy links.

Done when `KnownProductBugs` is empty, the axe tests pass with no skip, and each audit item is fixed or closed as not reproducible, on phone and desktop, in both themes.

## Symptom

Pages break WCAG 2.2 AA on three axe rules, and several phone layouts clip or hide controls or are unreadable. Expected: no axe violations at desktop and phone widths, and usable controls in both themes.

## Reproduction

1. `dotnet test tests/E2E --filter FullyQualifiedName~AccessibilityTests`, run locally on 2026-12-15 on this branch (based on `main`): 84 cases, 10 passed, 74 skipped as "Product bug", 0 failed.
   - `color-contrast`: accent `#2e5aac` on bar `#23262d` is 2.28:1 ("Help:", the night eyebrow, the date, the hero link). Game facts in the success role `#2d7a3e` on `#ecece8` are 4.47:1 (4.5:1 needed).
   - `label-content-name-mismatch`: Close now, Open now, Move up, Move down, and "Open this night" on the club link page (`aria-label="Open <date> · <name>"`).
   - `aria-valid-attr-value`: the Stats tabs.
2. Phone audit items: each is opened at 375px in both themes on `main` before it is fixed. Any that doesn't reproduce is closed with that evidence.

## Suspected Code Paths

- `src/Stats/GameKnights.Stats.Razor/Pages/Stats.razor:33-35,60,199,305` — three tabs always have `aria-controls`, but the page renders only the active panel (`panel-club`, `panel-me`, `panel-col`), so the other two point at missing ids.
- `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Nights.razor:107,116` — visible "Close now" / "Open now" with aria-labels "Close {phase} now" / "Open {phase} now". The visible text is not a contiguous substring of the label.
- `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/PlacementRules.razor:68` — visible "Move up" with aria-label "Move {name} up".
- `src/Hosts/GameKnights.Web/Pages/Organiser/ClubSettings.razor:154-156` — visible "Up", "Down" and "Remove" with aria-labels "Move link n up" and so on. Not in the issue, but the same rule (visible text "Up" is not in the label).
- `src/Hosts/GameKnights.Web/wwwroot/app.css:328-329` — `.help` uses `var(--accent)` on `var(--bar)` for "Help:", which is likely below 4.5:1.
- `src/Hosts/GameKnights.Web/wwwroot/app.css:330,901,930,965` — `.eyebrow` colours (`--link`, `--accent`, `--accent-2`) on varying backgrounds.
- `src/Hosts/GameKnights.Web/wwwroot/app.css:205-206,942` — `.facts span` and `.chip`: `--surface-2` background, and `.not-on-bgg` uses `--warn` on `--warn-bg`.
- The picks page (`PicksPage.razor`), system admin pages, the Stats tooltip, Notifications, Dashboard and the policy pages cover the audit items. Design fixes R01 and R02 are approved. R03/R05/R06/R19 are pending visual approval (completion-plan.md:22-32).

## Root Cause Hypothesis

- **ARIA:** two mechanical defects. Tabs reference panels that are not rendered, and aria-labels override visible text without containing it. Confidence: high.
- **Contrast:** theme-role colour pairs in app.css fall below 4.5:1 (or 3:1 for large text) in one or both themes. Which tokens fail needs the axe output per theme. Confidence: medium.
- **Phone layout and the other audit items:** unverified. They come from the 13 December audit and several depend on designs not yet approved. Confidence: low.

## Proposed Remediation

1. **ARIA.** Render all three Stats tab panels and hide the inactive ones with `hidden`, so every `aria-controls` id exists. Each aria-label starts with the visible text ("Close now: {phase}", "Move up: {name}", "Open this night: {date} · {name}", "Up: link n"). That covers `Nights.razor`, `PlacementRules.razor`, the club link page and `ClubSettings.razor`. `ClubSettings` breaks the same axe rule and would fail the test once the skip goes.
2. **Contrast.** Change theme roles in `app.css` and the theme definitions only, never per page. The roles are the accent used on the bar, and the success role used for game facts, which must reach 4.5:1. Both shipped themes (`neutral`, `ssbg`) are checked, matching `docs/specs/architecture.md:168`. The fix is a lighter accent role for text on the bar, at 4.5:1 or more against `--bar` in both themes. Martin chose this without waiting for the board (Q-1).
3. **Phone and audit items.** Each is re-checked first.
   - Picks follows R01, and System admins follows R02. Confirmed 2026-12-15 by the #51 Feature check: on `/admin/people` at 375px the system admins table is too narrow, and the email, the header and Remove wrap letter by letter. R02's cards replace the table, as the approved AdminSystemAdmins board shows.
   - The `Channels.razor:94` copy is corrected to match the rule "Organisers cannot open or change another member's settings".
   - Notifications (R03), Dashboard (R05/R06), the Stats tooltip (R19) and the Policies links are back in #52 (#64 removed). Each is re-checked on `main`, and each waits for Martin's design approval before its build. The Dashboard's missing action is found during that design, or the item is closed as not reproducible. If it turns out to be a new journey moment, it needs an API operation and an MCP tool.
4. **Test.** Empty `KnownProductBugs` and remove the skip branch.

Out of scope: a contrast guard in the theme editor. That would be new behaviour.

**Alternatives** (not taken):
- Emit `aria-controls` only on the selected tab: rejected, because rendering every panel also keeps each tab's panel reachable.
- Narrow the axe check instead of fixing the pages: rejected, because the issue requires an empty `KnownProductBugs`.

**Files likely to change**:
- `Stats.razor`, `Nights.razor`, `PlacementRules.razor`, `ClubSettings.razor`, the club link page and `Channels.razor`
- `app.css` and theme roles
- The Picks and System admin pages
- `tests/E2E/AccessibilityTests.cs`
- `docs/specs/` and READMEs as affected

**Tests to add or update**:
- The axe theory with no skip, phone and desktop.
- The theme AA unit test for both themes.
- Phone checks for Picks (Remove visible, list not covering games) and System admins.
- `HelpTests` and the parity test still pass.

## Assumptions

- The three axe rules account for every skipped case. Validated: all 74 skips in the 2026-12-15 run cite only those rule ids.
- Rendering hidden panels keeps the Stats page's data loads acceptable. Not validated: needs a timing check during the build.
- A theme-role change clears contrast on every page without per-page CSS. Validated: every failing element in the run takes its colour from `--accent` or `--success` (app.css:328-329, 205-206).
- The audit's phone defects still reproduce. Not validated: they are re-checked one by one in step 3, before any fix.

## Risks & Considerations

- Visual changes need Martin's design approval (AGENTS.md), so approved and unapproved items can't ship together.
- Contrast changes touch shared theme roles and affect every page and email. Club themes set by organisers (`/admin/theme`) could reintroduce failures. A theme-editor guard is out of scope.
- A fix that changes labels or markup may break existing E2E selectors that use the current accessible names.
- Done requires hand-checking on the deployed site, phone and desktop, in both themes.
- This is a user-facing accessibility defect and affects most pages, hence high severity.

## Decisions

- Q-1: Martin's answer, 2026-12-15: "make it so". The contrast fix takes a theme-role colour that passes AA in both themes, without waiting for the "lighter accent on bar" board. answered
- Q-2: Martin's answer, 2026-12-15: "split". Later reversed: #64 was handed back into #52 (manager relaying Martin, 2026-12-15). answered
- Q-3: Martin's answer, 2026-12-15: "no idea". The Dashboard's action is found during its design, or the item is closed as not reproducible. answered