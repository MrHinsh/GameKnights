# RankedChoice (Selection › ParticipantChoice)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Design: the picks page is [My picks](../../../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html), phone and desktop.

## Why it exists

People want a seat at a game they chose. In the sheet, members ranked their top three and commented with other games they would play. RankedChoice keeps both: an ordered list of picks, and a tick for games they would also be happy to play.

## What it allows

- Participants rank the games they most want to play, in order.
- Participants mark other games OK or Not for me; the marks are remembered per member and game.
- Participants change their picks while voting is open, with or without an account.
- Organisers change a participant's picks for them.

## How it works

1. The host call closes and voting opens.
2. A member opens the Night page from the club link and registers.
3. On My picks they choose their places: where the night's mode fills places in order (`picksFillInOrder`; Democracy does), Pick puts a game after the last pick, or in the first empty place when the last place is taken (↑ ↓ ✕ to reorder or clear); on any other night 1st, 2nd and 3rd buttons choose the place (✕ to clear). They mark other games OK or Not for me; OK and Not for me are remembered for the next night that offers the game.
4. Each change saves as they go, made on the ballot as it is saved now; when that can't be read or the save fails, the change is taken back and the page says why. A ballot may rank no game at all (some people sign up without picking); it marks each game once, and uses only games still offered. An empty place keeps a later choice in its own place, which is the one it counts as. In place of picks a person can say any game (`anyGame` on the ballot), and how heavy they would like it (`preferredComplexity`).
5. Voting closes on the club's deadline. The ballots are kept for table building.

---

## Settings

From `RankedChoiceSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| `MaxRanks` | How many games a participant may rank; taken from `ClubSettings.MaxRanks` | 3 |

## Journeys

### Organiser

- Change a participant's picks for them → the organiser's ballot endpoint (`PUT /api/game-nights/{id}/ballots/{personId}`); it has no screen of its own.

### Host

- Rank games like any participant → My picks (`/n/{link}/nights/{nightId}/picks/{personId}`).

### Attendee

- Rank games and tick others → My picks (`/n/{link}/nights/{nightId}/picks/{personId}`, for any upcoming night). Works on the club's link without an account.
- Be told picking is open or about to close → "picking opens" and "picking closes soon" emails, for members with email turned on.

## Technical

- **Extension point interface:** `IParticipantChoicePolicy` in `GameKnights.Selection.Contracts`. `Validate` checks a ballot.
- **Phases:** Voting: opens when the host call closes and closes on the club's voting deadline.
- **Messages:** declares "picking opens" (`VotingOpen`) and the three "picking closes soon" reminders (`VotingClosesSoon`, `VotingClosesSoon2`, `VotingClosesSoon3`) for the phase it runs (in Democracy, voting), with their wording, "Vote now" link and rows on My messages (`Messages`). Notifications sends them.
- **Data:** none of its own. Ballots are Selection's data.
- **Projects:** `GameKnights.Selection.ParticipantChoice.RankedChoice` (core) and `GameKnights.Selection.ParticipantChoice.RankedChoice.Razor` (`EditPicks`, the "Players choose" area). No `.Mcp` project.
