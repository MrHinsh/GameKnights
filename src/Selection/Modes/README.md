# Modes

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Capture actual chosen mode/default set/phases/reminder timing+channels when the night opens. Never substitute live club defaults for an opened night. Mode-specific guidance follows completed attendance, hides technical provenance and reflects actual close/manual settings. Development-only alternatives do not prove production option breadth.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Clubs run their nights in different ways: some vote, some draw hosts at random, some let players claim seats. A selection mode is the whole recipe for a night, so a club can switch recipe without code changes.

## What choosing it decides

Which strategy each stage uses: host selection, game offering, participant choice and table building; and the night's phases, in order, one for each purpose, each with the stage that runs it (`ISelectionMode.Phases`), and how My picks fills places (`PicksFillInOrder`). A new mode with its own phases is a folder here: Selection and Notifications keep no phase list (#114). A night whose mode is no longer offered runs the first mode the app registers. The club chooses its default mode, by name, in Selection's `ClubSelectionDefaults` (#117; when it is empty, the first mode the app registers). A series or a night can be given its own mode in its place (`GameNightSeries.SelectionMode`, `GameNight.SelectionMode`).

## How the choices differ

Democracy has an open host call where hosts nominate games, and everyone votes. Sortition draws hosts by raffle and lets players claim seats. Custom is the club's own saved mix of stage strategies.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Democracy](Democracy/README.md) | Hosts nominate games in an open host call, everyone ranks them, and table building uses the votes. | Built |
| Sortition | Hosts are drawn by raffle, each brings one game, there is no vote, and players claim seats. | Not built |
| Custom | The club's own saved mix of stage strategies. | Not built |
