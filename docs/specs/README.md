# Specs: the built product

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

This folder describes GameKnights as it is built on `main`. It is the source of truth for what the product does
today. Anything marked "not built yet" is approved and still to come; other unbuilt work is a Feature issue on GitHub.

## What is here

- [systems.md](systems.md): the systems and the code each one covers.
- [lexicon.md](lexicon.md): the system's terms, one word for each thing. Screens may use other words.
- [architecture.md](architecture.md): modules, hosts, the API with its two front ends, data, extension points and
  technology.
- [rules.md](rules.md): the product rules the code enforces (tables, placement, phases, roles, privacy).
- One folder per system, each with a `README.md` (what it owns, its screens, API and MCP tools) and, where there is
  enough built behaviour to describe, a `behaviour.md`:
  [game-nights](game-nights/README.md), [selection](selection/README.md), [seating](seating/README.md),
  [library](library/README.md), [people](people/README.md), [membership](membership/README.md),
  [notifications](notifications/README.md), [stats](stats/README.md), [shared-kernel](shared-kernel/README.md),
  [hosts](hosts/README.md), [infra](infra/README.md).

## How it is kept current

- Every item of work names its system from [systems.md](systems.md) and updates that system's folder here in the
  same change. A change that alters a rule, a word or the architecture also updates `rules.md`, `lexicon.md` or
  `architecture.md`.
- The docs check confirms it: an item is not done until its system's folder here matches the code it changed.
- Apart from what is marked "not built yet", a page says only what the code does. When the code and a page disagree,
  the page is wrong and is corrected.
- The journey list in `tests/Architecture/ParityTests.cs` is the checked list of every screen, API operation and
  MCP tool; the system pages follow it.

## Where the rest lives

- Principles: the [constitution](../../.specify/memory/constitution.md), I to XV. These pages link to it and do not
  repeat it.
- Work not built yet: the [Feature issues](https://github.com/MrHinsh/GameKnights/issues) #1 to #29. Each lists
  what is built and what is missing.
- The original design, with its reasoning and the parts not built: [docs/archive/design.md](../archive/design.md).
  It is history, not a specification.
- What people can do, in plain language: the [guides](../guides/README.md).
- Each system's code notes: the READMEs under `src/`, linked from each system page.
