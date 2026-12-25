# Design analysis: request 23, "Open the spare seats" (#139)

The approved boards against `docs/specs`, `docs/guides`, the root README, the READMEs under `src/`, the constitution, and #113's spec folder and branch docs in `.claude/worktrees/nice-poincare-ff0ebd`. #139 has no spec, plan or tasks yet. `docs/specs/lexicon.md` now holds two uncommitted changes: the "Published tables" row is this request's, and the sentence added near the top is someone else's, left out here. Commit only the row.

**Read** means the text says it. **Inferred** means I worked it out from the text.

## Findings

None.

## The four earlier findings

All read again in the working tree.

| Earlier finding | Now |
| --- | --- |
| 1. Late sign-ups told to wait longer than the rule | Fixed: `rules.md:16-17` says "when it is their turn (#139)", which agrees with `rules.md:118` |
| 2. The lexicon kept the old rule | Fixed: `lexicon.md:66` now matches `rules.md:112-113` |
| 3. A #139 rule not marked | Fixed: `game-nights/behaviour.md:43` says the last part comes with #139 |
| 4. Two rules stated twice | Fixed: when the seats close is only in `rules.md:120-121`, and `seating/behaviour.md:83` names the button. "+ Join the reserves" in place of "I'm coming" is only in `game-nights/behaviour.md:79`, and `seating/behaviour.md:76` links to it by its right name |

The fixes broke nothing else: no other line in `docs/specs` contradicts them.

## Checked and right

- **Seating** (read): opening, the two ways of going first, opening to everyone, taking a seat, the refusal words, withdrawing, full and short tables, and the draft filling the same seat all match Organise, Tables, Sheet view and Build tables.
- **Nothing in the specs is missing from the boards** (read): the audit trail and the over-full table in Checks are both in Build tables' note.
- **Night page and notifications** (read): `game-nights/behaviour.md:74-83` and `notifications/behaviour.md:15` match the boards, the help words included.
- **`seating/README.md:25-29`** (read): the part now coming with #139 is separate from what stays out: claiming seats as the way tables are filled, and swaps.
- **Constitution** (inferred): it fits. The organiser opens and closes the seats and can still move anyone (III), and the refusal never shows a keep-apart pair. Parity (IX) is for #139 to meet.
- **Root README and the READMEs under `src/`** (searched for the words this changes): they describe the live app and say nothing that is wrong today.

## Not counted: guides, when #139 ships

- `docs/guides/members.md:31-32`: a late sign-up may also choose a spare seat. `members.md:73-76`: taking or moving to a spare seat, and tables that change without publishing. `members.md:29`: withdrawing once tables are out frees the seat.
- `docs/guides/organisers.md:102-110`: opening the spare seats, who goes first, closing them, and "Changes after publishing stay a draft" being only the organiser's.
- `docs/guides/hosts.md:54-58`: a host stays at their own table, and asks an organiser if they can't come once tables are out.

## Not counted: code-side items for #139's builder

- Taking or leaving a seat changes the published tables and the organiser's draft together. Today only Publish changes the published tables (read, in the specs).
- Two people taking the last seat at once: one is refused, with the same words as a keep-apart refusal.
- Who goes first has to be worked out from seats, picks and the games running, with hosts left out.
- "No table yet" gains two more moments, and Organise needs to know who has no notifications on.
- The spare seats close by themselves when the night starts.
- Update `src/Seating/README.md`, `src/GameNights/README.md` and `src/Notifications/README.md` when it is built.
- **#113's branch** (read) still has the old words at its `docs/specs/rules.md:16` and `:128-129`, `docs/specs/lexicon.md:73`, `docs/specs/seating/behaviour.md:66` and `docs/specs/game-nights/behaviour.md:43`. Whoever merges must keep main's new words. Its `spec.md:131`, "republishing is the organiser's, as today", is right for #113 and stops being the whole rule with #139.

## Not counted: operations that need API and MCP names

Each needs an API operation, an MCP tool and a parity entry, with names passed through the blind Screaming Architecture check. "Spare seat" also needs a lexicon row once its system name is agreed.

1. Open the spare seats: let the people going first choose, or seat them yourself.
2. Open them to everyone.
3. Close them.
4. Take a spare seat, or move to one.
5. See the spare seats: how many, where, who goes first, whose turn it is, and who can't be reached.

Withdrawing and signing up late use the operations that exist (`withdraw_from_night`, `register_for_night`), with the new effect on seats.

Open findings: 0
