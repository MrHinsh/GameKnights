# Design analyze: design 7, the Collection Help card

Commit 56feb2b5. Checked against `docs/specs` (all systems), `rules.md`, `lexicon.md`, `docs/guides`, `docs/design-canvas`, the root README and the READMEs under `src/`.

## Findings

None. The change moves a card and keeps its approved words. No spec, rule or guide says where the Collection Help card sits, and the Help words agree with `docs/specs/library/behaviour.md` on filters, on games not on BGG and on collections synced from BGG. No API operation, MCP tool or data changes.

## Code-side items for the builder

1. `src/Library/GameKnights.Library.Razor/Pages/Collection.razor`, line 133: the built page has a "Help:" line at the bottom, with different words. The design has the closed Help card straight under the heading, with the words of `D.help.collection`.

Open findings: 0
