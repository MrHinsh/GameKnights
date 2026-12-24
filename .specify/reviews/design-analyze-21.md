# Design analysis: design requests 20 and 21 (re-check at main d5c94df4 and #113's a6878725)

Read from git: local main at d5c94df4 (with 23771b93 and 7db3f538, architecture request 1) and `agent/nice-poincare-ff0ebd` at a6878725. The merge was tried with `git merge-tree --write-tree` (tree 540c1e1d), which changes no branch or file. #113's spec folder is still in no commit, so it was read in its worktree on 2026-12-24. No build or test was run.

The approved rule: with an attendee limit, a freed or added place goes at once to the first reserve while games are being offered or picked. A reserve who gets a place during offering can offer a game. After picking closes nobody moves up: the place is kept and an organiser signs one up. If offering or picking reopens, the reserves get the kept places at once, in order.

## Findings

None open. The one found in this pass is fixed in main's working tree, not yet committed: `docs/specs/notifications/behaviour.md` line 12 called the "You have a place" message `ReserveGotPlace`; it now says `PlaceOnNight`, as `rules.md` line 30 does. Nothing else on that page changed.

No spec, guide, canvas page or root README in main's working tree uses an old name for this rule (searched, `docs/archive` left out).

## The last pass's finding

Main is fixed. `rules.md` lines 19-42 and 246-248 and `lexicon.md` lines 36-39 now state the approved rule. The branch at a6878725 still has the old wording in both files, so the merge matters.

| Old wording on the branch | Main |
| --- | --- |
| Places given only "while voting is open" (`rules.md`, `lexicon.md`) | While the host call or voting is open |
| Kept places given when "voting opens or reopens" | When the host call or voting opens or reopens, by hand or on schedule |
| `POST .../reserves`, `join_reserves`, `not-full` | `PUT .../wait`, `wait_for_place`, `night-has-room` |
| `ReserveGotPlace`, `JoinReserves`, `PromoteReserves`, `ReservesChanged` | `PlaceOnNight`, `WaitForPlace`, `GiveFreePlaces`, `WaitingListChanged` |
| Every refusal is `night-full`, for sign-ups and offers | `night-full`, `already-waiting` or `people-waiting`, for both |

`rules.md` doesn't say in so many words that a reserve given a place during offering can offer a game. It follows from "Someone already coming nominates as usual", and `game-nights/behaviour.md` says it outright.

## The merge

`rules.md`, `lexicon.md` and `architecture.md` conflict, so git stops and someone must choose. **Main's side is right in every conflict of all three.** The branch's side, or both sides together, would bring the old rule back:

- `rules.md`: two conflicts, "Taking part" (the limit, the waiting list, hosts, withdrawing) and "Audit".
- `lexicon.md`: three conflicts; the one that matters here holds the attendee limit, "Waiting list" and "Reserves List".
- `architecture.md`: two conflicts, names only.

**`notifications/behaviour.md` will conflict too, once the line 12 change is committed, and there #113's side is right.** Checked with `git merge-file` on the working copy. The one conflict covers two rows:

- "You have a place": both sides say `PlaceOnNight`; the branch's row says more (the reason, the link and what it opens).
- "Tables not out yet": only the branch changed it, adding "With #137, not built yet." Main's side would lose that.

Outside the conflicts no old wording survives in the merged docs. Not counted as open: the merge can't finish without the choice, and the right side is settled for each file.

Seen in #113's worktree, uncommitted: it is merging 23771b93, git still lists the three files as unmerged, and its `rules.md` and `lexicon.md` already match main's. If the merge is redone, make the same choice. That merge does not include the line 12 change, so the fourth conflict comes when #113 next merges main.

## What agrees

- **Main:** `game-nights/behaviour.md` lines 44-47 and the lines under Notifications state the same rule as `rules.md` and `lexicon.md`. The guides describe today's app, where a full night only refuses; #113 brings their new text.
- **Boards on main:** Night page, Nights, Host games, Notifications and Sheet view agree. Night control says nothing about reserves, so nothing there contradicts the rule.
- **Canvas commits ffd01237, 7c7b6403 and 7db3f538:** none contradicts design 21. The first adds the Night page and Nights notes, "until picking closes; after that, an organiser signs a reserve up", which are the approved rule. The second adds tags and register notes. The third changes one example in README rule 7.
- **The branch at a6878725:** `game-nights/behaviour.md` lines 159-193, `selection/behaviour.md`, `notifications/behaviour.md`, `docs/guides/members.md`, `organisers.md` and `hosts.md`, the root README and the spec folder agree with the rule, including the kept places when either phase reopens.
- **Stated once:** after the merge the full rule is in `game-nights/behaviour.md` under "Registrations", and the "Night page" copy on main goes. `rules.md` states it as the club's rule, and the two agree.
- Design 20 is not affected.

## Notes, not counted

- Some branch pages use screen words (reserve, Reserves List, offer) where the architect's rule now wants system words. That is the architect's work with #113.
- `spec.md` line 121 still says "a reserve list and voting closed". Voting is also not open while games are being offered, when places are given. "Neither the host call nor voting open" would be exact; FR-008 already says so.
- The spec folder is in no commit, so nothing in git holds it.

Open findings: 0
