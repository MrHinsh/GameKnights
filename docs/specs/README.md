# Specs: the product

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

This folder describes GameKnights. It is the source of truth for what the product does. An approved change is written
into it as if it had always been there, in place of what it replaces, and the code is then changed to match. It never
mentions work items, dates, approvals or what is built. What isn't built yet is on its GitHub issue.

## What is here

- [systems.md](systems.md): the systems and the code each one covers.
- [lexicon.md](lexicon.md): the system's terms, one word for each thing. Screens may use other words.
- [architecture.md](architecture.md): modules, hosts, the API with its two front ends, data, extension points and
  technology.
- [rules.md](rules.md): the product rules the code enforces (tables, placement, phases, roles, privacy).
- One folder per system, each with a `README.md` (what it owns, its screens, API and MCP tools) and, where there is
  enough behaviour to describe, a `behaviour.md`:
  [game-nights](game-nights/README.md), [selection](selection/README.md), [seating](seating/README.md),
  [library](library/README.md), [people](people/README.md), [membership](membership/README.md),
  [notifications](notifications/README.md), [stats](stats/README.md), [shared-kernel](shared-kernel/README.md),
  [hosts](hosts/README.md), [infra](infra/README.md).

## How it is kept current

- Every item of work names its system from [systems.md](systems.md) and updates that system's folder here in the
  same change. A change that alters a rule, a word or the architecture also updates `rules.md`, `lexicon.md` or
  `architecture.md`.
- The docs check confirms it: an item is not done until its system's folder here matches the code it changed.
- When the code and a page disagree, the page is right and the code is fixed.
- The journey list in `tests/Architecture/ParityTests.cs` is the checked list of every screen, API operation and
  MCP tool; the system pages follow it.

## Where the rest lives

- Principles: the [constitution](../../.specify/memory/constitution.md), I to XV. These pages link to it and do not
  repeat it.
- Work not built yet: the [GitHub issues](https://github.com/MrHinsh/GameKnights/issues).
- The original design, with its reasoning: [docs/archive/design.md](../archive/design.md).
  It is history, not a specification.
- What people can do, in plain language: the [guides](../guides/README.md).
- Each system's code notes: the READMEs under `src/`, linked from each system page.
