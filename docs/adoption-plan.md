# Adopting nkda-speckit in GameKnights: plan

Status: draft for Martin's review. Nothing in it has been done or approved.

## 1. Current state

| Area | What is there today |
|---|---|
| Build and test | One entry point, `Build.ps1 -Target <step>`; each target runs every step before it. Targets: Setup, Restore, Build, Test, IntegrationTest, E2E, Package, Plan, Deploy, Smoke, Run, Perf, Version. |
| Test ladder | `tests/` holds Unit, Property, Architecture (`-Target Test`, no containers), Integration (`-Target IntegrationTest`, SQL in a container via `wslc`; the constitution has since moved to SQLite only), E2E (`-Target E2E`), Perf (on demand), plus Fakes and assets. |
| CI | `.github/workflows/ci.yml`: on push to `main` and on every PR, `./Build.ps1 -Target E2E` on ubuntu-latest (Docker there, `wslc` locally). |
| Branch protection, merge queue | None. `main` has no rulesets and no merge queue; work is committed straight to `main` (for example `1e79517`, `c26d4b5`). |
| Agent rules | `AGENTS.md` (public repo, `private/` and Key Vault, design approval before any page, docs/spec reconcile, screen/API/MCP parity, `wslc` only, test and validate before Martin or deploy). No repo `CLAUDE.md`; the global rules apply. |
| Spec Kit | Already initialised (`.specify/`, stock templates and PowerShell scripts, `.agents/skills/speckit-*`, constitution in `.specify/memory/constitution.md`). No nkda-speckit extensions, preset or overlays. |
| Work tracking | GitHub Issues enabled but empty (no open or closed issues), no Project. All work lives in one Spec Kit feature, `docs/archive/001-first-slice/` (spec, plan, tasks with T-numbers, decisions, reconciliation, analyses, history files). |
| Docs | `docs/` holds `design.md`, `design-decisions.history.md`, `environment-setup.md`, `design-canvas/`, `research/`. No `docs/specs/`. |

## 2. What adoption needs

1. **Spec Kit upgrade and pieces.** Bring `.specify` to the version nkda-speckit pins (README says v1.4.1, the brief says v1.4.8; this repo records 1.4.9.dev0 in `init-options.json`: confirm the pin first). Add stock `bugfix` and `assess`; install the `common` and `engineering-checks` extensions, the `engineering` preset, the three overlays, `nkda-refine` and `nkda-adopt`. This also writes the guard hook into agent hook settings.
2. **`.specify/memory/workflow.json`.** Order, board details (repo `MrHinsh/GameKnights`, the issue's built-in Status), WIP limits, `docsRoot`, `sliceLayers` (here naturally `Screen`, `API`, `MCP`, `Data`, matching the parity rule), `productPaths` (`src/`, `infra/`), `mergeMethod`, `operatorOnly` commands (at least `Build.ps1 -Target Deploy`, `Plan`, `Perf`, and `specify workflow resume`), `directToMain`.
3. **`.specify/memory/done-checks.json`.** Proposed: `build` = `pwsh -NoProfile -File ./Build.ps1 -Target Build`; `test` = `./Build.ps1 -Target Test` (plus IntegrationTest); `proof` = `./Build.ps1 -Target E2E`. The AGENTS.md bar (hand use on the deployed site, phone and desktop) is not automatable and stays an outcome check.
4. **`docs/specs/` and `docs/specs/systems.md`.** Lexicon, architecture, rules, seams, and one folder per system. Candidate systems from `src/` modules and hosts: Web host (screens, design canvas), API, MCP server, each domain module (nights, nominations, tables, members, collections, email, backups), infra (Bicep). The list is drawn from `src/` during step 2 of adoption.
5. **Board adapter.** GitHub adapter on the issue's built-in Status: create the types (Product Backlog Item, Bug, Feedback), the Status options, and the tags `Expedite`, `blocked`, `class-c-approved`, `evidence-waived`. Public repo: the board and issue text become public.

## 3. Gaps and risks

- **No issues to reconcile, but a large tasks.md.** The reconcile step has nothing on the board. Open work sits in `docs/archive/001-first-slice/tasks.md`. Either it becomes board items (many) or it stays as one in-flight item. See D2.
- **The "specs are not kept" rule** (folder deleted after outcome checks, decisions written into `docsRoot`) conflicts with AGENTS.md, which treats `docs/archive/001-first-slice` and `docs/` as a single reconciled canonical spec with history files. Folding 001 into `docs/specs/` is a large, history-sensitive move.
- **No PR flow.** nkda-speckit expects one PR per work package and a merge queue; this repo commits to `main`. Adding protection changes how every session works and needs CI to stay green on every PR (E2E in CI is the slowest step).
- **Containers.** CI uses Docker on Linux, local uses `wslc`; the done checks must run locally with `wslc` only.
- **Public repo.** The guard, `workflow.json` and board state must hold no private values; `board-state.json` and run state stay out of public history if they could carry names (check `.gitignore`).
- **Version drift.** nkda-speckit pin, this repo's dev build, and the brief disagree. Installing extensions built for another version may break.
- **Rule text.** AGENTS.md and the constitution need wording changes (parity as `sliceLayers`, design approval as a gate, deploy as operator-only). Each needs Martin's approved wording.
- **Unbuilt pieces in nkda-speckit** (architecture, testing, docs extensions; catalogues). The architecture checks this repo already has stay as its own tests.
- **WIP limits and hang times** are placeholders upstream.

## 4. Adoption steps (in order)

The current build is not affected: no test, build step or CI job reads `.specify/`, `specs/` or `docs/` (the architecture tests read only the READMEs). What changes how work is done (the guard, the merge queue, the docs move) goes in last.

1. Martin decides the open decisions below.
2. On a branch: confirm the Spec Kit pin; upgrade `.specify` on its own commit and check the existing skills still work.
3. On the same branch: install the nkda-speckit pieces (step 0 of `spec/adopting-a-repo.md`) with the guard's push block and board-edit block left off.
4. Write `done-checks.json` and run each command once locally (all green).
5. Write `workflow.json` from D3 to D6.
6. Run `./Build.ps1 -Target E2E` on the branch; merge only when green. Current work still goes straight to `main`.
7. Draft rule-text changes (AGENTS.md, constitution) for Martin's approved wording.
8. Run `specify workflow run nkda-adopt`:
   - board set-up (types, Status options, tags);
   - docs plan: systems list and the `docs/specs/` layout created with what is true today, but `001-first-slice` is not moved yet;
   - reconcile dry run (D2: slice 1 cut down, the rest moved out to later slices), Martin approves, applied through `move-state`;
   - carry over; mark the old way (tasks.md as tracker) replaced;
   - one manager pass.
9. Run one small later-slice item end to end through the states as proof.
10. Once slice 1 is done: fold `001-first-slice` into `docs/specs/` (D3) with `git mv`, and update the `docs/archive/design.md` references in code comments.
11. Last: turn on the guard's push and board-edit blocks, and, per D1, the `main` ruleset and merge queue with CI as the required check. Retire the old tracking.

## 5. Decisions for Martin

| # | Decision | Options | Recommendation |
|---|---|---|---|
| D1 | How changes reach `main` | (a) keep direct commits; (b) PR per work package, ruleset plus merge queue | (b), turned on only after step 7, with `directToMain` allowed for docs-only changes; it is what the workflow is built for. |
| D2 | What a backlog item is | Slice 1 (`001-first-slice`): cut down so it is done soon; what stays is one parent item with child items per screen or journey moment, what moves out becomes later slices (adoption only). Each later slice: one spec, one backlog item, one PR, sized to be manageable | Agreed by Martin 2026-12-14. See section 6. |
| D9 | The item and size rules | See section 6 | Section 6, wording to be approved. |
| D3 | `docsRoot` and the canonical spec | (a) `docs/specs/`, fold 001's spec and plan into it; (b) keep 001 as the canonical spec until done | (a), as its own approved docs plan with `git mv`; it removes the conflict with "specs are not kept". |
| D4 | Slice layers and parity | (a) `Screen`, `API`, `MCP`, `Data` as `sliceLayers`, parity test kept; (b) keep parity only as a test | (a), keeping the parity test as a done check. |
| D5 | Done checks scope | (a) build/Test/E2E as in section 2; (b) add IntegrationTest and the architecture tests explicitly | (b); E2E already implies them, but naming them makes failures clear. |
| D6 | Operator-only commands | Deploy, Plan, Perf, workflow resume; anything else | Those four; Smoke after deploy left to agents. |
| D7 | WIP limits and hang times | upstream placeholders; set now | Placeholders until one item has gone through, then set from what was seen. |
| D8 | Spec Kit version | nkda-speckit's pin; the dev build here | nkda-speckit's pin, so the upgrade test covers it. |

## 6. Slices and backlog items (agreed with Martin 2026-12-14; rule wording not yet approved)

What the history shows (517 commits, `main`, the `spec-docs` worktree and the `p20-*` branches):

- **`001-first-slice` is slice 1 (v1)**, not the whole product. It grew by decision batches (phases 13 to 21) far past one manageable item. Later work (history, library, for sale: phases 16 and 17) is outside it.
- **Two streams.** Design and spec work runs in the `spec-docs` worktree (DRAFT board, rejected versions, approved version, spec reconcile), then is merged or rebased into `main`, where it is built.
- **The real unit of work is a screen or journey moment** (Build tables T254, Stats T249, My collection T253), a day or two of small tested commits.
- **Task numbers move** on rebase (T255-T271 became T280-T304), so a T-number is not a stable identity; the issue number is.

The model:

- **Slice 1 is cut down so it is done soon.** In the reconcile dry run, each open item in `001-first-slice` is marked "stays in slice 1" or "moves out", and Martin decides which.
  - Work that stays becomes child items of slice 1 (one parent item on the board), one per screen or journey moment. Slice 1 is done when they are. This parent-and-children shape is for slice 1 only.
  - Work that moves out becomes later slices, each one spec, one backlog item and one PR, waiting in the backlog. Its tasks and spec text move from 001 into the new slice's spec.
  - Nothing is lost: the dry run lists every moved task and the slice it went to.
- **Every later slice is one spec, one backlog item and one PR**, sized to be manageable: one outcome a member or organiser can see, about one board or journey moment, with its screen, API, MCP and data together.
- **Kept that size.** A slice too big is split into several slices in Refining; Martin's Agreed approval does not pass a slice still too big; a slice past its hang time goes back to Refining to be split.
- **States map to the two streams.** Refining and Specifying are the design board and the spec work in the `spec-docs` worktree; Agreed is Martin's approval with no open decisions; In Progress to Done is the build on its own branch with screen, API, MCP and tests.
- **The canonical spec.** When a slice is done, what it decided and built is folded into `docs/specs/` (D3) and its slice folder is removed.

## 7. The workflow (nkda-speckit default, with GameKnights' design step)

States and their gates, from `workflow.default.json` and the `engineering-speckit` overlay:

| State | What happens | Gate to move on |
|---|---|---|
| Proposed | In the backlog. | Decided: Martin decides. |
| Approved | Waits for a Refining slot. | Assigned: a worker is assigned. |
| Refining | Scope, sources, intent and outcome, permanent names, vertical slice (Screen, API, MCP, Data), rubber duck, architecture check. Too-big slices are split here. | Understood: those sections, and Martin's approval of the item as written. |
| Refined | Waits to be specified. | Pulled: a product outcome in Martin's words. |
| Specifying | Intake, `specify`, challenge (no open findings), `plan` (research, data model, contracts, quickstart), end-to-end scenarios, API story, MCP story, personas, refactor assessment. **For items with a screen: the design board (DRAFT to approved) and Martin's design approval**, before Spec agreed. | Specified: Spec agreed in Martin's words, and the sections above. |
| Specified | Waits to be built. | Ready: purpose and paths set, no open decisions or questions. |
| Building | `tasks`, then `analyze` until no findings (tasks stay in Building, decided by Martin 2026-12-14), `implement`, docs check, blind review, confidence, done checks, end-to-end proof, PR, merge queue. | OutputDone: slice reached, evidence at the minimum confidence, docs reconciled, checks green, blind review clean, end-to-end proof. |
| In review | PR in the merge queue. | Merged, then a retrospective. |
| Validating (optional) | Used on the deployed site, phone and desktop. | OutcomeDone: Outcome line with Martin's verdict, then a retrospective. |
| Closed / Removed | | Removed needs a reason. |

Parent items (slice 1): a child enters Building only when the parent is in Building; the parent closes when every child is Closed or Removed, with at least one Closed.

**The design approval step (approved by Martin 2026-12-14).** A GameKnights overlay step in Specifying, after `plan` and before Spec agreed, for any item with a screen: the board is drawn on the design canvas in the theme roles, Martin approves it in his words, and the approval is recorded on the item. Items with no screen skip it with a reason. It enforces the AGENTS.md rule that no page is built before its design is approved. Its overlay file is a guarded change and needs Martin's approved wording.

Open: `clarify` is not a step; questions surface through the challenge and "Decisions for the operator".
