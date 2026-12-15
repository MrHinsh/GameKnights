# Contributing to GameKnights

Thanks for helping. GameKnights runs real club nights, so every change is checked before it reaches anyone's
evening. This guide says what's welcome, how a change moves, and what it needs before it merges.

## Where to read more

| Read | For |
| --- | --- |
| [docs/development.md](docs/development.md) | Running it locally, testing, test data and versions |
| [src/README.md](src/README.md) | How the code is laid out, and how to add a feature across screens, the API and MCP |
| [docs/extension-points.md](docs/extension-points.md) | Every extension point and strategy, and where each lives in the code |
| [The constitution](.specify/memory/constitution.md) | The principles every change is checked against |
| [`.specify/memory/workflow.json`](.specify/memory/workflow.json) | The Definition of Workflow: the board's states and what each needs |
| [AGENTS.md](AGENTS.md) | The rules AI agents follow in this repository; they apply to people too |

## Ways to help

- **Report a bug**: start a [Discussion](https://github.com/MrHinsh/GameKnights/discussions) with what you did,
  what you expected and what happened. A screenshot from phone or desktop helps. Only project members can open
  issues; a member turns it into one.
- **Suggest a feature**: start a [Discussion](https://github.com/MrHinsh/GameKnights/discussions) describing the
  club's problem, not the solution. Say who it's for: members, hosts, organisers or clubs running their own copy.
- **Add a strategy**: a new way to choose hosts, offer games, vote, build tables or apply a policy. This is the
  easiest code contribution; see [Adding a strategy](#adding-a-strategy).
- **Improve the docs**: the [guides](docs/guides/README.md) are for people using the app; fixes and clearer wording
  are always welcome.
- **Run your own club's copy** and tell us what got in the way: see the
  [self-hosting guide](docs/guides/self-hosting.md).

## Before you start

- Read the [principles](.specify/memory/constitution.md#core-principles). A change that makes taking part harder
  than a spreadsheet, lets AI decide who plays where, or takes the final say away from organisers won't be accepted.
- Check the [open issues](https://github.com/MrHinsh/GameKnights/issues) so you don't duplicate work, and comment on
  the one you want to take, or ask in Discussions if it isn't there. New here? Try a
  [good first issue](https://github.com/MrHinsh/GameKnights/issues?q=is%3Aopen+label%3A%22good+first+issue%22) or one
  marked [help wanted](https://github.com/MrHinsh/GameKnights/issues?q=is%3Aopen+label%3A%22help+wanted%22).
- Keep personal data out: never commit real names, emails or BGG usernames. Test data uses the anonymised scenario
  in `tests/assets/`; anything private goes in the git-ignored `private/` folder.

## How a change moves

Every change is an item on the board. It moves through these states:

**Proposed → Approved → Refining → Refined → Specifying → Specified → Building → Validating → In review → Closed**

- An item is **approved** by the maintainer before work starts.
- It gets **one spec**, agreed before code is written.
- **No screen is built until its design is approved.** Designs live in the
  [design canvas](docs/design-canvas/README.md).
- Work happens on the item's own branch and reaches `main` only through a pull request and the merge queue.

The full rules are in `.specify/memory/workflow.json`. Agents working in this repository follow `AGENTS.md`.

### If you're not a maintainer

The board's state changes are made by the maintainer's workflow tools, not by hand, so you don't need to run them.
Your part:

1. **Start a Discussion first.** Only project members can open issues. Don't start code yet.
2. **Wait for it to be approved.** A member turns it into an issue and an item on the board, links it from your
   Discussion, and says whether it's ready for code and whether a design is needed first. Comment on that issue to
   take it.
3. **If it changes a screen, propose the design in the Discussion or on the issue**: a sketch, screenshot or mock-up
   is enough. The
   maintainer adds the approved version to the design canvas. Code for a screen starts only after that.
4. **Fork the repository and work on a branch** in your fork, named after the issue, for example
   `123-keep-apart-groups`.
5. **Open a pull request into `main`** that links the issue (`Refs #123`), fill in the template, and make sure CI
   passes. The maintainer takes it through the remaining states, asks for changes if needed, and merges it through
   the merge queue.

A small fix to wording, a broken link or a typo in the docs can skip steps 1 to 3: open the pull request directly.

## What a change needs

- **Parity.** Every screen or journey step also has its API operation and its MCP tool, so it works the same from the
  web, the API and an AI assistant. The parity test (`tests/Architecture/ParityTests.cs`) must pass. See
  [a vertical slice](src/README.md#a-vertical-slice-api--mcpweb) for how to add one.
- **Tests.** Unit and integration tests for the logic, and end-to-end tests for each screen and MCP journey.
- **Architecture checks.** The architecture tests keep the modules separate and named after the club's work.
- **The design.** Every page uses the shared layout and the theme roles in
  `src/Hosts/GameKnights.Web/wwwroot/app.css`, and names no colour or font directly.
- **Docs in step.** A change to behaviour updates `docs/specs/`, the guides it affects, and every `README.md` it
  touches. The pull request says which docs changed, or why none needed to.
- **Checked by hand.** Before it's done, the feature is used on a deployed test site with real data, on a phone as
  well as a desktop where it's a screen.

## Running it locally

```powershell
./Build.ps1 -Target Run      # the whole app, with a dashboard
./Build.ps1 -Target Test     # build and unit tests
./Build.ps1 -Target E2E      # everything, up to the end-to-end tests
```

Prerequisites and test data are in [developing GameKnights](docs/development.md). Containers run with WSL
Containers (`wslc`), not Docker Desktop.

## Adding a strategy

A strategy is one way to fill an [extension point](docs/extension-points.md), such as a new table building method
or a new policy.

1. Put it in its own folder: `src/<Capability>/<ExtensionPoint>/<Name>/`, with its code, a settings record whose
   every setting has a default, and its own screens and MCP tools if it has any.
2. Give it a `README.md` with the sections the architecture tests require: Why it exists, What it allows, How it
   works, Settings, Journeys (Organiser, Host, Attendee) and Technical.
3. List it in its extension point's `README.md` and in [docs/extension-points.md](docs/extension-points.md).
4. It's chosen by name in settings, never in code.

Look at an existing strategy first: [Borda](src/Seating/TableBuilding/Borda/README.md) and
[KeepApart](src/Seating/PlacementRules/KeepApart/README.md) are good models.

## Conventions

- **Commit messages** start with the area changed, then a plain sentence: `Docs: …`, `Tests: …`, `CI: …`,
  `Seating: …`. Say what changed and why, not how.
- **Formatting** follows `.editorconfig`; run `dotnet format` before you push.
- **Names** use the club's words, not technical ones: a folder is `Seating/TableBuilding`, not `Services/Allocator`.
  The [lexicon](docs/specs/lexicon.md) lists the terms.
- **British English** in the app and the docs: organiser, colour, licence.

## Pull requests

- One item, one pull request, from the item's branch into `main`.
- Say what changed and why, link the item, and list the docs you updated.
- CI must pass. The merge queue merges it; nobody pushes to `main` directly.

## Licence

By contributing, you agree that your contribution is released under the project's [MIT licence](LICENSE).

## Behaviour and security

Everyone taking part follows the [code of conduct](CODE_OF_CONDUCT.md). To report a security problem, don't open
an issue: follow the [security policy](SECURITY.md).

## Questions

Ask in [Discussions](https://github.com/MrHinsh/GameKnights/discussions). If something in this guide is wrong or
unclear, that's a bug too.
