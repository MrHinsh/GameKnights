# Docs plan (applied)

Approved by Martin on 2026-12-15 and applied in commits 5ad4e73 and a84798f. What is built is described in
`docs/specs/`; what is not built is in GitHub issues (Features #1-#30, Bugs #51-#54, Product Backlog Items #55-#57).

## Systems

See `docs/specs/systems.md`: game-nights, selection, seating, library, people, membership, notifications, stats,
shared-kernel, hosts, infra.

## Moves

git mv docs/design.md docs/archive/design.md
git mv docs/design-decisions.history.md docs/archive/design-decisions.history.md
git mv specs/001-first-slice docs/archive/001-first-slice

## After the moves

Done: every reference in `src/`, `tests/`, the READMEs and `.specify/` now points to `docs/archive/`, and the
relative links resolve.

## New

- `docs/specs/`: README, systems, lexicon, architecture, rules, and one folder per system.
- `docs/guides/`: README, members, hosts, organisers, self-hosting.
- `docs/archive/README.md`.
