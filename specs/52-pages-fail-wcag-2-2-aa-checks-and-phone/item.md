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
Not re-run in this step: running the E2E accessibility tests is a build and test run, and the guard asks the operator first while the paths are not agreed. The result below is what the test's own record says.
1. `dotnet test tests/E2E --filter FullyQualifiedName~AccessibilityTests` (or `./Build.ps1 -Target E2E`) → pages whose only violations are `color-contrast`, `label-content-name-mismatch` or `aria-valid-attr-value` are skipped with "Product bug"; none of the 13 December audit items is covered by an automated check (they are phone layout checks).
2. Phone-width audit items: open each page named above at a phone width in both themes on `main` → recorded as defective by the 13 December audit at revision `97d33a7`, not confirmed today.

Reproduced on: locally, 2026-12-15, `dotnet test tests/E2E --filter FullyQualifiedName~AccessibilityTests` on this branch (based on `main`): 84 cases, 10 passed, 74 skipped as "Product bug", 0 failed. Found:
- `color-contrast`: accent `#2e5aac` on bar `#23262d` is 2.28:1 ("Help:", the night eyebrow, the date, the hero link); game facts in the success role `#2d7a3e` on `#ecece8` are 4.47:1 (needs 4.5:1).
- `label-content-name-mismatch`: also "Open this night" on the club link page (`aria-label="Open <date> · <name>"`), besides Close now, Open now, Move up and Move down.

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
- Shows: Picks, System admins, Stats, Notifications, the organiser Dashboard and the Policies pages.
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
- Q-1 Does making text darker or lighter in a theme role, to pass contrast, need your design approval, or can it go in as a fix against the approved designs? open
  Reviewed: refine worker, 2026-12-15
- Q-2 Should this stay one item, or split into Step 1 (axe, no skip) and Step 2 (the audit items), with Step 2 waiting for the designs for Notifications, Dashboard, Stats and Policies links? open
  Reviewed: refine worker, 2026-12-15
- Q-3 On the Dashboard, which "intended action" is missing, and is it a new journey moment (it would then need an API operation and an MCP tool)? open
  Reviewed: refine worker, 2026-12-15
