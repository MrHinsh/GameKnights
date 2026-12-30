# Modes

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Clubs run their nights in different ways: some vote, some draw hosts at random, some let players claim seats. A selection mode is the whole recipe for a night, so a club can switch recipe without code changes.

## What choosing it decides

Which strategy each stage uses: host selection, game offering, participant choice and table building; and the night's phases, in order, one for each purpose, each with the stage that runs it (`ISelectionMode.Phases`), and how My picks fills places (`PicksFillInOrder`). A new mode with its own phases is a folder here: Selection and Notifications keep no phase list. A night whose mode is no longer offered runs the first mode the app registers. The club chooses its default mode, by name, in Selection's `ClubSelectionDefaults` (Democracy to start; when it is empty, the first mode the app registers). A series or a night can have its own mode.

## How the choices differ

Democracy has an open host call where hosts nominate games, and everyone votes.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Democracy](Democracy/README.md) | Hosts nominate games in an open host call, everyone ranks them, and table building uses the votes. | Offered |
