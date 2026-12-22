# Notes for agents

> **If you are editing a design, you MUST read [the design canvas rules](docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

This repository is public, and other groups host their own copies.

- All data in the repo that's private must be in the git-ignored `private/` folder; keys and a
  deployment's values (domains, client ids, secrets) go to Key Vault. Environment files hold public
  names only.
- Never overwrite or rewrite a file in `private/`. Read it first and change only the entry being
  added; never remove or blank a value someone else wrote.
- At no time lose anything.
- No folder is created under `D:\source\repos\` other than this repository. Worktrees go only under
  `.claude/worktrees/` in this repository, and each chat has at most one.
- Every page uses the shared layout and the theme roles in src/Hosts/GameKnights.Web/wwwroot/app.css, and follows the
  design canvas. No page is built or added until Martin has approved its design. No page names a colour or font directly; a new page is not done until it matches the
  design.
- Any change to `docs/` reconciles the whole spec with it (spec, plan, data model, contracts and
  tasks, then `/speckit-analyze`) and updates every README.md it affects: the root README and those
  under `src/`. The change isn't done until they all agree.
- After each design approval, integrate it into the existing canonical design and specification
  sections; reconcile superseded wording and related documents rather than appending amendments.
  Validate, obtain independent review, and commit the approved work before showing the next design.
  This authorises local commits of approved documentation; it does not authorise code fixes,
  pushing, creating a PR or deploying. Preserve and exclude unrelated staged work.
- No work goes in without parity: every commit that adds a new thing a person can do on a screen, or
  changes what they can do, also adds or changes its API operation and its MCP tool, unless the journey
  list exempts that moment with a reason. A change to a screen's words or look alone needs none. The parity test must pass on every commit.
- Every name that is not UX (API routes and fields, MCP tools, events, tables, error codes, stored
  values) passes a blind Screaming Architecture check before it is proposed for approval: the reviewer
  sees the domain, the requirements without screen wording, the lexicon and the architecture rules, and
  no boards, screens or UX spec.
- Work moves through the Definition of Workflow in `.specify/memory/workflow.json`: every change is a
  backlog item on the board, one spec per item, and its state changes only through the workflow commands.
- Everything that runs containers uses WSL Containers (`wslc`), never Docker Desktop.
- No feature goes to Martin until it is tested and validated: its automated tests pass, and it has been used by hand on the deployed site with real data, on a phone as well as a desktop where it is a screen.
- Before a worker moves an item to In review, it asks the manager to deploy the item's work to the test site (`Build.ps1 -Target Deploy -Environment ssbg`), then checks by hand on the deployed site, on a phone and a desktop, that it works. Only the manager deploys.
- Nothing is deployed until it is tested and validated: automated tests pass, the Screaming, Hexagonal and Modular Monolith architecture checks pass, and it has been checked by hand that it works, looks as designed on phone and desktop, and is done well.
- Work that Martin has not approved goes only into artifacts on its item's GitHub issue, never into any file git can commit (including `docs/` and `specs/`). It moves into the repo only after he approves it.
- `docs/design-canvas/` is the single approved design: one board per screen, core screens under `shared/` and `<capability>/core/`, each extension's boards together under `<capability>/<slot>/<name>/`. Nothing in it is added, changed, moved or removed without Martin's approval in chat of that exact design. Read its README's rules before any design work.
- `docs/design-canvas/pages.md` is the one page hierarchy: every page, its one name, its route and its parent. Every board, spec, route, menu, breadcrumb, test and line of code uses that name and no other, and no page is added, renamed or moved without Martin's approval of the change to that file.
- No agent creates an issue without Martin's explicit approval in chat. This overrides any shared rule that says to file one.
- The item that finds a problem fixes it within its own work: a bug, a gap, a leftover or a failing test. It is never split off, handed back as a follow-up or filed as Feedback. Only a problem too large for the item goes to Martin, who decides.
- The manager pushes back on any request to file or split off a finding, with "you found it, you fix it".
