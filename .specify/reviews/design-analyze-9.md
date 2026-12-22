# Design analyze: design 9, any email can be turned off

The working tree, uncommitted (`docs/specs/lexicon.md` left out, as its change is not part of this design). Checked against `docs/specs` (all systems), `rules.md`, `lexicon.md`, `docs/guides`, `docs/design-canvas`, the root README and the READMEs under `src/`.

## Findings

1. **Selection still says a close is announced.**
   - File: `docs/specs/selection/behaviour.md`, lines 51-52: "The minute worker opens and closes each phase at its scheduled time, announces it, records it in the audit trail …"
   - Evidence: `rules.md` lines 45-46 now say nobody is told that a phase has closed.
   - Suggested wording: "The minute worker opens and closes each phase at its scheduled time, records it in the audit trail as "The schedule", "Automatic", and sends "closes soon" reminders. People are told when a phase opens, not when it closes."

2. **The architecture's worker table says the same.**
   - File: `docs/specs/architecture.md`, line 157: "announces phases that open or close on a schedule and sends "closes soon" reminders"
   - Suggested wording: "opens and closes phases on their schedule, announces each opening and sends "closes soon" reminders"

3. **The notifications README says there are no messages for reserves.**
   - File: `docs/specs/notifications/README.md`, lines 15-16: "Not here: … and messages for reserves or day-of changes (Feature issues #13 and #14)."
   - Evidence: `docs/specs/notifications/behaviour.md` line 12 now lists "You have a place", sent to a reserve.
   - Suggested wording: "Not here: browser notifications for people without an account, default reminder times, organiser messages to the club, and messages for day-of changes (Feature issues #13 and #14). "You have a place", for reserves, comes with #113."

4. **"You have a place" is written as working today, but nothing else in these pages has reserves.**
   - Files: `docs/specs/notifications/behaviour.md` line 12, under "What the system does today", and `docs/guides/members.md` line 92.
   - Evidence: `docs/specs/rules.md` line 18 refuses a sign-up past the limit; `docs/guides/members.md` line 28 says of a full night "you are told so. Speak to an organiser."; `docs/specs/game-nights/README.md` line 19 says reserves are not built. The message is only in the #113 worktree.
   - Suggested wording: in `behaviour.md`, "A reserve gets a place on a full night (`ReserveGotPlace`; comes with reserves, #113)". In `members.md`, leave "you have a place," out until #113 changes line 28 in the same guide.

5. **"Where email is set up" does not fit the design.**
   - File: `docs/specs/notifications/behaviour.md`, line 12.
   - Evidence: every row has an Email and a Browser tick, lines 35-36 say so for each message, and a name-only person gets this row by browser only. No other message carries the condition, and the Email setup section already says nobody gets email until it is on.
   - Suggested wording: remove ", where email is set up". Finding 4's wording already does.

6. **The rule on who is told at publishing leaves out "No table yet".**
   - File: `docs/specs/rules.md`, lines 106-107: "The first publish tells everyone seated. A later publish tells only the people whose table or game changed."
   - Evidence: `behaviour.md` line 15 sends "No table yet" to a person left without a seat, and line 16 sends "Your seat changed" to a person seated later. This gap came with #137; design 9 gives the message its own row.
   - Suggested wording: "The first publish tells everyone seated. A later publish tells only the people it seats, or whose table or game changed. Anyone coming who is left without a seat is told an organiser is sorting it out."
   - This changes a rule's wording, so it needs Martin's approval.

## What agrees

- `rules.md` lines 45-46, `notifications/behaviour.md` line 26 and `docs/guides/organisers.md` line 55 all say people are told of openings and by reminders, not of closings.
- `docs/specs/membership/behaviour.md` line 22 already says the role email can be turned off.
- `docs/specs/lexicon.md` maps the screen words "Offering games" and "Picking games" to the host call and voting, so the row names and the system's message names agree.
- "Organiser announcements" is marked in `behaviour.md` as decided and not built, and is rightly left out of the members' guide.
- `pages.md` and the root README need no change.

## Notes, not counted

- `docs/guides/members.md` line 93 runs past the wrap width of the lines around it.
- The #113 worktree adds its own "You have a place" row at the end of the same table. When #113 merges, keep one.

## Code-side items for the builder

1. `src/Selection/README.md`, line 17: "Members are told once when a phase opens and once when it closes" becomes "Members are told once when a phase opens, and by any "closes soon" reminders; nobody is told that it has closed".
2. `src/Hosts/README.md`, line 19: "announces phases that open or close on a schedule" becomes "opens and closes phases on their schedule, announces each opening".
3. `src/Notifications/README.md`, line 17, and `src/Notifications/Channels/Email/README.md`, line 63: the lists of messages gain "You have a place", "Tables not out yet" and "No table yet" as each is built. Line 33 of the first gains that any email can be turned off and that organiser rows show only to organisers.
4. `src/Notifications/GameKnights.Notifications/Domain/Messages.cs`: `MessageKind` on main has no "Tables not out yet", "No table yet" or "Organiser announcements". "You have a place" comes with #113.
5. `src/Notifications/GameKnights.Notifications/Application/NotificationsApplication.cs`: the settings list gives "A member claimed a name" to every member; it should go only to organisers. The built labels "Game night moved", "Game night cancelled" and "Your role in the club" differ from the board's "Night moved", "Night cancelled" and "Your role changed", and the order differs.
6. `Volunteer.cs` line 33 and `RankedChoice.cs`: the labels "Nominations open", "Voting open" and "Voting closes soon · nth reminder" become the board's "Offering opens", "Picking opens" and "Picking closes soon · nth reminder".
7. `src/Notifications/GameKnights.Notifications.Razor/Pages/Me/Channels.razor`: rebuild to the board, with the "For organisers" heading, the Help card under the page heading and the shared save bar.
8. Tests that name the old labels or order: `tests/E2E/MyPagesTests.cs` (lines 258-292), `tests/Unit/Notifications/PhaseMessagesTests.cs` (lines 135-136) and `tests/Unit/Notifications/BrowserPushTests.cs` (line 109).

## Re-check after the fixes

All six findings are resolved in the working tree:

1. `docs/specs/selection/behaviour.md`: the worker no longer "announces" a close; people are told when a phase opens, not when it closes.
2. `docs/specs/architecture.md`: the minute worker "opens and closes phases on their schedule, announces each opening".
3. `docs/specs/notifications/README.md`: only day-of changes are listed as not here; "You have a place" comes with #113.
4. `docs/specs/notifications/behaviour.md` says the message comes with reserves, #113, and `docs/guides/members.md` leaves it out until then.
5. "Where email is set up" is gone from `behaviour.md`.
6. `docs/specs/rules.md`, "Who is told", covers people seated later and people left without a seat. The coordinator reports that this describes what Martin approved on #137 and will name it to him.

A search of `docs/` outside the archive finds none of the old wording. The long line in `members.md` is wrapped too. The code-side items above still stand for the builder.

Open findings: 0
