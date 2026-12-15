---
purpose: Every page passes the WCAG 2.2 AA axe checks at phone and desktop widths with no known-bug skip, and the phone and readability defects from the 13 December audit are fixed or closed as not reproducible.
paths:
  - src/Hosts/GameKnights.Web/wwwroot/app.css
  - src/Hosts/GameKnights.Web/Pages/**
  - src/Hosts/GameKnights.Web/Shared/**
  - src/GameNights/GameKnights.GameNights.Razor/**
  - src/Stats/GameKnights.Stats.Razor/**
  - src/Seating/GameKnights.Seating.Razor/**
  - src/Selection/ParticipantChoice/RankedChoice/GameKnights.Selection.ParticipantChoice.RankedChoice.Razor/**
  - src/Membership/GameKnights.Membership.Razor/**
  - src/Notifications/GameKnights.Notifications.Razor/**
  - tests/E2E/AccessibilityTests.cs
  - docs/specs/**
---

# #52 Pages fail WCAG 2.2 AA checks, and phone layouts clip or hide controls

Run: 56af2e2c

## Sources read
- `docs/specs/lexicon.md`: terms used here are Picks (what a participant sees their ballot called), Policy (the name people see for a placement rule), System admin, Organiser, Club link, Stats. The shared nkda-speckit lexicon is not in this checkout (`../nkda-speckit` is absent), so only the repo's lexicon was read.
- `docs/specs/rules.md`: "Every reorder has buttons" (Picks: drag, or Move up, Move down and Remove, with Save or Cancel; constitution XII). "Organisers cannot open or change another member's settings." Policies come in three levels (club, series, night).
- `docs/specs/architecture.md`: "Look and layout": every page uses the shared layout and theme roles in `app.css`, no page names a colour or font, and a unit test checks every theme against AA contrast. `HelpTests` and `ParityTests` run on every commit.
- `docs/specs/systems.md`: the systems and paths this touches.
- `.specify/memory/constitution.md`: XII (WCAG 2.2 AA, a button for every drag, no colour or font named in a page), XIII (no page built or changed in design before Martin approves it), IX (parity), VI (help on every screen).
- `tests/E2E/AccessibilityTests.cs:116-121`: `KnownProductBugs` lists the three axe rules to fix; a page whose only violations are those is skipped, not failed.
- `docs/archive/001-first-slice/completion-plan.md` (F07, V01 to V11) and `analysis-2026-12-14.md`: R01 (Picks) and R02 (System admins) are approved designs; R03, R05, R06 and R19 are named for the Notifications, Dashboard and Stats items and are not recorded as approved.

## Scope
- In, axe (the `KnownProductBugs` three):
  - `color-contrast`: the shared `.help` note's "Help:" (`.help strong { color: var(--accent) }` on `var(--bar)`, `app.css:328-329`), the night eyebrow and date (`.eyebrow`, `.gn-hero .eyebrow`, `.gn-hosting .eyebrow`, `.tables-hero .eyebrow`), and game facts (`.facts span`, `.pn-facts`, `.wl-facts .fact`, `.st-facts`). Fix by choosing a theme role that passes in both shipped themes (`neutral`, `ssbg`), never a literal colour.
  - `label-content-name-mismatch`: `aria-label` that does not contain the visible text on "Close now" and "Open now" (`Organiser/Nights.razor:107,116`), "Move up" and "Move down" (`Organiser/PlacementRules.razor:68-69`). The label must start with, or contain, the visible text.
  - `aria-valid-attr-value`: the three Stats tabs name `panel-club`, `panel-me`, `panel-col`, but only the selected panel is rendered (`Stats/Stats.razor:33-35, 60, 199, 305`).
- In, the audit items, each confirmed on `main` first and then fixed or closed as not reproducible, on phone and desktop, in both themes:
  - Picks on a phone: Remove clipped and the list covering games (`RankedChoice/EditPicks.razor`, `Pages/OpenLink/PicksPage.razor`); the teaching helper text at about 1:1 contrast (R01 approved).
  - System admin pages on a phone: email addresses and actions unreadable (`Admin/SystemAdmins.razor`, R02 approved).
  - Stats: the first tooltip clips at the left edge.
  - Notifications: no state for "no email set" (`Me/Channels.razor`); Dashboard lacks its intended action and carries copy saying organisers can edit members' settings.
  - Policies: no visible links from club to series to night policies.
- In: remove `KnownProductBugs` from `AccessibilityTests.cs` so the skip path goes; update `docs/specs/` pages the changes touch.
- Out: new pages or new journey moments; the unapproved designs R03 to R24 and C01 (a layout that needs one waits for Martin's approval); the Table-building drag work in `BuildTables`, apart from contrast and label fixes axe finds; any API or MCP change (nothing here adds or changes a journey moment, see Vertical slice).

## Reproduction

1. Run `tests/E2E/AccessibilityTests.cs`. Affected pages show as skipped with "Product bug (...)" and the axe detail.
2. Phone audit items: open each page at phone width in both themes. [NEEDS CLARIFICATION: the audit predates today and each item must be re-checked before fixing.]

## Rubber duck
A person on a phone, or using a screen reader, or with low vision, meets text they cannot read (the help note, night date and game facts), buttons whose spoken name differs from what is on them (voice control "click Close now" fails), and a tab strip that points at panels that are not there. The automated check knows this and skips those pages, so it protects nothing on them. This item fixes those three, then works through the phone defects from the audit, and takes away the skip, so a regression fails the build.

Gaps the explaining showed:
- The three axe rules touch many pages through shared CSS (`.help`, `.eyebrow`, `.facts`); a contrast fix is one change in `app.css`, but it changes how every page looks, and a page's look is covered by the approved design (XIII). Whether a role change that only darkens or lightens a text colour needs a new design approval is not settled (Q-1).
- The audit items are a second, larger piece of work from the first, and some depend on designs that are not approved (Notifications, Dashboard, Stats tooltip, Policies links). The issue says "Done when" all are fixed or closed (Q-2).
- `Channels.razor:94` says "An organiser can change these for you, and that is recorded." That contradicts the rule "Organisers cannot open or change another member's settings" and is the likely "copy saying organisers can edit members' settings". The Dashboard has no such text (a search of `Organiser/Dashboard.razor` found none), so "Dashboard lacks its intended action" is unclear: which Dashboard (the organiser dashboard, `Organiser/Dashboard.razor`) and which action (Q-3).
- "Policies: no visible links from club to series to night policies": `ClubSettings.razor`, `Organiser/PlacementRules.razor` (club), `/organiser/series/{series}/policies` and `/organiser/nights/{id}/policies` exist; which pages should link to which is a layout decision (Q-2).
- `KnownProductBugs` uses ids only, so the fix must prove every page at both widths, 36 signed-in and 8 public paths (`AccessibilityTests.cs:123-132`); a new violation the old skip hid may surface on a page not yet seen.

## Intent and outcome
Today a person using a phone, a screen reader, voice control or a low-vision setting cannot read some text or operate some controls, and the build does not tell us. Afterwards every page passes axe WCAG 2.2 AA at both widths in both themes, the skip is gone, and the phone defects are fixed or shown not to happen. Hypothesis: shared theme roles and a few labels cause nearly all the axe failures, so a small number of changes clears them. Signal: `AccessibilityTests` passes with no skipped case and `KnownProductBugs` is deleted.

## Vertical slice
### Step 1: Every page passes axe at both widths, with no skip
- Shows: all pages, phone and desktop, both themes.
- Screen: contrast roles in `app.css`; labels on Close now, Open now, Move up, Move down; Stats tab and panel association.
- API: not needed: nothing in the API changes.
- MCP: not needed: journey moments are unchanged, so tools are too.
- Data: not needed: stored data is unchanged.

### Step 2: The phone and readability defects from the audit are fixed or closed
- Shows: Picks, System admins, My account notifications, the organiser Dashboard, Stats and the Policies pages. Notifications (R03), Dashboard (R05/R06), the Stats tooltip (R19) and the Policies links each need Martin's design approval before they are built.
- Screen: each defect confirmed on `main`, then fixed to its approved design (R01, R02) or, where there is none, to the existing design; a defect that needs a new layout waits for approval.
- API: not needed: layout, copy and links only.
- MCP: not needed: journey moments are unchanged.
- Data: not needed: stored data is unchanged.

Step 2 may be split off by the operator (Q-2); Step 1 stands alone.

## Permanent names
None.

## Architecture check
- Constitution XII (WCAG 2.2 AA; no page names a colour or font): the contrast fix must use theme roles only, and a role that passes in one theme but not the other breaks the `neutral` or `ssbg` check; settle by testing both themes with the unit test that checks AA contrast.
- Constitution XIII (no design, no page): changing how shared text looks and moving or adding links changes approved pages; settle by Martin approving the changes, or by confirming a contrast-only change is not a design change (Q-1).
- Constitution VI (help on every screen): the `.help` note is the help; the fix must not remove or shorten it. `HelpTests` must still pass.
- Constitution IX (parity): no journey moment changes, so no API or MCP work; the parity test must still pass. If the Dashboard "intended action" is a new journey moment, it needs both (Q-3).
- Constitution V and Architecture Rules (boundaries): each fix stays in the `.Razor` project that owns the page, and shared styling stays in `GameKnights.Web`; no `.Razor` project references server code. No finding.
- `rules.md` "Organisers cannot open or change another member's settings": `Channels.razor:94` breaks it today; settle by correcting the copy.
Settled at the WP gate (Martin: "Accept as written", 2026-12-15): XII by changing theme roles only, checked by the AA unit test in both themes; XIII by building only to approved designs (R01, R02 and the approved board for the contrast change), with anything that has no approved design waiting for it; the organiser-settings rule by correcting the copy at `Channels.razor:94` in Step 2.
Open findings: 0

## Principles check
- I No Harder Than the Sheet: holds (no step is added to any journey).
- II Rules, Not AI: not affected.
- III Organisers Have the Final Say: not affected.
- IV Keep Data Small, Keep It Fixable: not affected (data unchanged).
- V Named After the Club's Work: holds (fixes stay in the owning `.Razor` project).
- VI Help on Every Screen: holds (the help note is kept; `HelpTests` must pass).
- VII Login Required Is Shown, Not Hidden: not affected.
- VIII Open Votes, Private Reasons: not affected.
- IX Parity: holds (no journey moment changes; the parity test must pass).
- X Two Working Options at Every Extension Point: not affected.
- XI One Club per Deployment: not affected.
- XII Accessible on Phone and Desktop: holds (this item is its fix).
- XIII No Design, No Page: holds (only approved designs are built; the rest waits for approval).
- XIV The App Carries the Workflow, Not the Conversation: not affected.
- XV Free and Open Source: not affected.

## Questions
- Q-1 Does making text darker or lighter in a theme role, to pass contrast, need your design approval, or can it go in as a fix against the approved designs? answered: "make it so" (Martin, 2026-12-15): pick a passing theme-role colour, without waiting for the board.
  Reviewed: refine worker, 2026-12-15
- Q-2 Should this stay one item, or split into Step 1 (axe, no skip) and Step 2 (the audit items), with Step 2 waiting for the designs for Notifications, Dashboard, Stats and Policies links? answered: "split" (Martin, 2026-12-15): Notifications, Dashboard, the Stats tooltip and Policies links moved to #64; #64 was later handed back into #52 (manager, 2026-12-15), pending Martin's approval of the revised spec.
  Reviewed: refine worker, 2026-12-15
- Q-3 On the Dashboard, which "intended action" is missing, and is it a new journey moment (it would then need an API operation and an MCP tool)? answered: "no idea" (Martin, 2026-12-15): moved to #64 with Q-2.
  Reviewed: refine worker, 2026-12-15

## End-to-end scenarios
- `AccessibilityTests` (axe WCAG 2.2 AA, 36 signed-in and 8 public paths, phone and desktop, both themes, `KnownProductBugs` removed): shows no page fails contrast, label-content-name or aria-valid-attr-value, and none is skipped.
- `PhoneWidthTests` and `TargetSizeTests`: show no control is clipped, hidden or too small on a phone after the shared-CSS and label changes.
- `ThemeJourneyTests` and `LayoutFrameTests`: show the role changes in `app.css` hold in `neutral` and `ssbg` and the shared layout is intact.
- `StatsPageTests`: shows the three Stats tabs and their panels are associated and the first tooltip no longer clips.
- `OpenLinkJourneyTests` and `BallotJourneyTests`: show Picks on a phone has Remove visible, the list does not cover games and the teaching text is readable.
- `SystemAdminAreaTests`: shows System admin email addresses and actions are readable on a phone.
- `OrganiserRoleJourneyTests` and `NightsAndSeriesBoardTests`: show Close now and Open now still work after their labels change.
- `PoliciesBoardTests` and `BuildTablesRulesJourneyTests`: show Move up and Move down still reorder policies, and the club, series and night policy links work.
- `NotificationsEmailTests` and `MyPagesTests`: show the "no email set" state and the corrected Channels copy.
- `NavigationTests` and `McpDiscoveryTests`: show navigation is unchanged and no API or MCP surface changed (parity).

## Spec

Working spec: `specs/52-pages-fail-wcag-2-2-aa-checks-and-phone/assessment.md` (the bug assessment the operator approves).

## Cause

Cause: ARIA: two mechanical defects. Tabs reference panels that are not rendered, and aria-labels override visible text without containing it. Confidence: high.

- **ARIA:** two mechanical defects. Tabs reference panels that are not rendered, and aria-labels override visible text without containing it. Confidence: high.
- **Contrast:** theme-role colour pairs in app.css fall below 4.5:1 (or 3:1 for large text) in one or both themes. Which tokens fail needs the axe output per theme. Confidence: medium.
- **Phone layout and the other audit items:** unverified. They come from the 13 December audit and several depend on designs not yet approved. Confidence: low.


## Proposed fix

Fix: Preferred: split into slices, each ending with its entry removed from KnownProductBugs.

**Preferred**: split into slices, each ending with its entry removed from `KnownProductBugs`.

1. **ARIA.** Render all three tab panels and hide the inactive ones with `hidden`, so the `aria-controls` ids always exist. Alternatively, emit `aria-controls` only on the selected tab. For the labels, make each begin with the visible text ("Close now: {phase}", "Move up: {name}"), or drop the aria-label and use visually-hidden context text inside the button.
2. **Contrast.** Fix at theme-role level in app.css and the theme definitions, not per page (AGENTS.md: no page names a colour). Check every theme and both light and dark. Remove `color-contrast` from the list only when axe passes in both.
3. **Phone and audit items.** Re-check each of F07 and V01 to V11 on the deployed site. Implement the approved designs R01 (picks) and R02 (admin). For items whose design is not approved (R03/R05/R06/R19), get approval first (AGENTS.md: no page built before design approval). Close unreproducible items with evidence.

**Alternatives**:
- One large change: simpler tracking, but it mixes approved and unapproved designs and risks blocking the quick ARIA wins. Not recommended.
- Narrow the axe check instead of fixing it: rejected, since the issue requires an empty `KnownProductBugs`.

**Files likely to change**:
- `src/Stats/GameKnights.Stats.Razor/Pages/Stats.razor`
- `src/GameNights/GameKnights.GameNights.Razor/Pages/Organiser/Nights.razor`
- `src/Seating/GameKnights.Seating.Razor/Pages/Organiser/PlacementRules.razor`
- `src/Hosts/GameKnights.Web/Pages/Organiser/ClubSettings.razor`
- `src/Hosts/GameKnights.Web/wwwroot/app.css` and theme roles
- Picks, admin, Notifications and Dashboard pages, as the audit items need
- `tests/E2E/AccessibilityTests.cs` (empty `KnownProductBugs`)
- `docs/` and READMEs, reconciled per AGENTS.md

**Tests to add or update**:
- Empty `KnownProductBugs` and remove the skip branch, so the axe theory fails on any violation.
- Run the axe theory under the dark theme as well. It currently seems to run only the default theme. [NEEDS CLARIFICATION]
- Phone-width E2E checks for picks (Remove not clipped, list not covering games) and admin email/actions.
- Parity (API operation and MCP tool) for any screen that changes.


Design approved: Martin, 2026-12-15, "Accept as written", for R03's Dashboard page, R05 (Notifications, with the name-only page), R09's Policies page (with a "Club → Series → This night" trail added at the top) and R19 (Stats tooltip), shown at phone and desktop width in the artifact "Bug 52 designs for approval". R01 and R02 were approved on 2026-12-14. The contrast colours are theme-role values ("make it so", Q-1).

## Code check
Checked against `main` at `5eee562`.
- Stats tabs point only at panels on the page: not built. `Stats.razor:33-35` names all three panels, but only the active one of lines 60, 199 and 305 is rendered.
- Button names contain their visible text: not built. Found by the axe run on 2026-12-15 (Close now, Open now, Move up, Move down, Open this night); `ClubSettings.razor:154-156` (Up, Down, Remove).
- Bar text and game facts meet AA in both themes: not built. Measured at 2.28:1 and 4.47:1 in the axe run on 2026-12-15.
- Picks and System admins on a phone match R01 and R02: not built. `completion-plan.md:22,30` records the implementation as outstanding; each is re-checked first.
- `Channels.razor:94` copy follows the organiser-settings rule: not built. The line still says "An organiser can change these for you".
- No known-bug skip: not built. `KnownProductBugs` is at `AccessibilityTests.cs:116`, used at line 171.

## Build notes
Worked out while #52 waited for a Building slot. Ratios are computed with the WCAG formula.
- Contrast on the bar: a new role `--bar-accent`, for accent text on `--bar`. In `neutral` it is `#7ea6ef` (6.19:1 on `#23262d`). In `ssbg` it is `#fdb515` (11.06:1 on `#0b0b0b`, the same as its accent). `.help strong` and every eyebrow, date and link on the bar use it. Add it to `app.css` and `GameKnights.Membership.Contracts/ClubThemes.cs`, so the theme AA unit test checks it.
- Game facts: `--ok` in `neutral` goes from `#2d7a3e` to `#2a7339` (4.91:1 on `--surface-2`, 5.82:1 on white), in `app.css:37` and `ClubThemes.cs:32`.
- Labels, each starting with its visible text:
  - "Close now: {phase}" and "Open now: {phase}" (`Nights.razor:107,116`).
  - "Move up: {name}" and "Move down: {name}" (`PlacementRules.razor:68-69`).
  - "Open this night: {night}" and "See this night: {night}" (`NightsListPage.razor:222`).
  - "Up: link n", "Down: link n" and "Remove: link n" (`ClubSettings.razor:154-156`).
- Stats: render all three panels, with `hidden` on the inactive ones (`Stats.razor:60,199,305`).
- Test first: delete `KnownProductBugs` and the skip branch (`AccessibilityTests.cs:112-121,171-177`). The axe theory then fails on any violation.

## Slice reached
Slice reached: Step 1, every page passes axe at both widths with no skip.
- Shows: `tests/E2E/AccessibilityTests.cs`, with no `KnownProductBugs` and no skip (84 of 84 pass on 2026-12-15).
- Screen: `src/Hosts/GameKnights.Web/wwwroot/app.css` and `src/Membership/GameKnights.Membership.Contracts/ClubThemes.cs` (`--bar-accent`, `--ok`), `Stats.razor`, `Nights.razor`, `PlacementRules.razor`, `NightsListPage.razor`, `ClubSettings.razor`, `Members.razor`.
- API: not needed: nothing in the API changes.
- MCP: not needed: journey moments are unchanged.
- Data: not needed: stored data is unchanged.

Slice reached: Step 2, the phone and readability defects are fixed to the approved designs.
- Shows: `EditPicks.razor` (R01), `SystemAdmins.razor` (R02), `Dashboard.razor` (R03 Dashboard), `Channels.razor` (R05 no-email state and copy), `PlacementRules.razor`, `Series.razor` and `Nights.razor` (R09 trail and links), `Stats.razor` and `app.css` (R19).
- API: not needed: layout, copy and links only.
- MCP: not needed: journey moments are unchanged.
- Data: not needed: stored data is unchanged.

Not built, outside what the audit found and the spec names:
- R03's "Message attendees": it opens R04, which is not approved.
- R05's "Your enabled browsers" list and the name-only Notifications page: these are new journey moments, needing API and MCP work.
- R01's multiselect dismissal.

## Docs reconciled
- `docs/specs/`: changed. game-nights, seating, selection, membership, notifications, stats and hosts now describe what this item added (see Docs updated).
- `docs/guides/`: not needed: no setup or operating step changes.
- `docs/design-canvas/review-2026-12-13/README.md`: changed. It records R05 and R19, R03's Dashboard page and R09's Policies page (with the trail) as approved on 2026-12-15, and the pages not shown as still pending.
- `src/Stats/README.md`: changed. It says R19 keeps the first and last tips inside the chart, puts the tabs before the year on a phone, and that every tab names a panel on the page.
- `src/Selection/README.md`: changed. It says bug #52 builds R01: the picks are a panel in the page, each game has Pick, and every pick has drag, ↑, ↓ and Remove.
- Other `src/` READMEs (GameNights, Seating, Membership, Notifications, Hosts): not needed: none describes the labels, colours or layout changed here.
- Root `README.md`: not needed: nothing it says changes.
- `docs/archive/001-first-slice/completion-plan.md` (which lists R03/R05/R06/R19 as pending): not needed: `docs/archive/` is read-only; the review register above is now where approval state is kept, and it records the 15 December approvals.

## Feature check
Run locally with Build.ps1 -Target Run on 2026-12-15, signed in as the sample organiser, at 375x812 and 1280x900, in the neutral and ssbg themes. Head 2925c69 (924b6c2 merged with origin/main).
- System admins (R02): works; matches the design: cards, email on one line, the You chip, the last-admin note. Phone neutral and ssbg, desktop neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797358130068-2vmaa6.jpg
- Policies (R09): works; matches the design: Club → Series → Nights trail, with links. Phone neutral and ssbg, desktop neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797358140262-tpk62j.jpg
- Stats (R19): works; matches the design after the fix in d5f9633 (the gap under the title on a phone). Tabs come before the year on a phone. Phone neutral and ssbg, desktop neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797358582112-j4eleb.jpg
- Dashboard (R03): works; matches the design: Night control and Build tables under the counts; Build tables opens the builder. Phone and desktop, neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797359550703-hyqu5o.jpg
- Notifications (R05): works; matches the design: browser turn-on panel, email line, per-kind choices. Phone and desktop, neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797358592266-x73q0u.jpg
- Picks (R01): works; matches the design after the fix in 924b6c2 (pick rows on a phone). Pick added CATAN as 3rd; ↑ ↓ Remove are aligned under each name; teach answers and Save are readable. Phone neutral and ssbg, desktop neutral. Screenshot: C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-magical-clarke-7fc4ed\06fcbe43-8463-48ae-b5a0-2efe9e71cca7\tool-results\mcp-Claude_Browser-blob-1797358670084-s4hgm0.jpg
Confidence: 90%
Reasons:
- Every changed page was used by hand at 375x812 and 1280x900, and four of the six in the ssbg theme too.
- The Dashboard and Notifications were not seen by hand in ssbg; the axe test checks their contrast in both themes.
- Not yet checked on a real phone or on the deployed site. It was not checked on a real phone or on the deployed site; AGENTS.md needs that before it goes to Martin.

## Output done evidence
- Accessibility: AccessibilityTests pass with no skip, 84 of 84 page checks, phone and desktop.
- Full end-to-end proof on a35a906: 379 passed, 2 skipped, 0 failed. Affected suites rerun on 924b6c2: 160 of 160.
- Unit tests 484 of 484, including the theme contrast pairs; architecture tests 535 of 535.
- Hand check: the Feature check above, which found and fixed three defects the tests had missed.
Confidence: 90%
Reasons:
- Blind review of 319be84: pass, 0 open findings.
- Architecture tests pass (535 of 535); the change is layout, copy, links and theme roles, with no new dependency.
- Meets the ask: axe passes with no skip at both widths, and each audit item is built to its approved design and was checked by hand.
- Not yet used on the deployed site or a real phone.

## Docs updated
- game-nights: `docs/specs/game-nights/behaviour.md`: "opens Night control on that night"
- seating: `docs/specs/seating/behaviour.md`: "A trail at the top, Club → Series → Nights"
- selection: `docs/specs/selection/behaviour.md`: "Each game has Pick, which adds it as the next rank"
- membership: `docs/specs/membership/behaviour.md`: "the system admins as cards"
- notifications: `docs/specs/notifications/behaviour.md`: "No confirmed notification email"
- stats: `docs/specs/stats/README.md`: "Every tab names a panel on the page"
- hosts: `docs/specs/hosts/README.md`: "Night control and Build tables"