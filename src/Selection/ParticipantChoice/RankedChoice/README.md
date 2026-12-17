# RankedChoice (Selection › ParticipantChoice)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

The proposed compact phone pick summary must avoid internal clipping and leave games browsable. Reorder/teaching move to explicit expandable controls with Save/Cancel preserved; teaching remains private to self/organisers and uses readable theme roles. Revised visual candidate is awaiting approval, not newly built.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

Design: the picks page is [My picks](../../../../docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html), phone and desktop, with the later decisions in [the design canvas README](../../../../docs/design-canvas/README.md#later-decisions-that-override-the-boards).

## Why it exists

People want a seat at a game they chose. In the sheet, members ranked their top three and commented with other games they would play. RankedChoice keeps both: an ordered list of picks, and a tick for games they would also be happy to play.

## What it allows

- Attendees rank the games they most want to play, in order.
- Attendees tick other games they would be happy to play.
- Attendees change their picks while voting is open, with or without an account.
- Organisers change an attendee's picks for them.

## How it works

1. The host call closes and voting opens.
2. An attendee opens the Night page from the club link and registers.
3. They choose their picks in order and tick games they would also play.
4. They save. A ballot may rank no game at all (some people sign up without picking); it marks each game once, and use only games still offered.
5. Voting closes on the club's deadline. The ballots are kept for table building.

---

## Settings

From `RankedChoiceSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| `MaxRanks` | How many games an attendee may rank; taken from `ClubSettings.MaxRanks` | 3 |

## Journeys

### Organiser

- Change an attendee's picks for them → the organiser's ballot endpoint (`PUT /api/game-nights/{id}/ballots/{personId}`); no screen of its own yet.
- Nudge people who have not voted → MCP (not built).

### Host

- Rank games like any attendee → My picks (`/n/{link}/nights/{nightId}/picks/{personId}`).

### Attendee

- Rank games and tick others → My picks (`/n/{link}/nights/{nightId}/picks/{personId}`, for any upcoming night). Works on the club's link without an account.
- Be told voting is open or about to close → "voting open" and "voting closes soon" emails, for members with email turned on.

## Technical

- **Extension point interface:** `IParticipantChoicePolicy` in `GameKnights.Selection.Contracts`. `Validate` checks a ballot.
- **Phases:** Voting: opens when the host call closes and closes on the club's voting deadline.
- **Messages:** declares "voting open" (`VotingOpen`) and the three "voting closes soon" reminders (`VotingClosesSoon`, `VotingClosesSoon2`, `VotingClosesSoon3`) for the phase it runs (in Democracy, voting), with their wording, "Vote now" link and rows on My messages (`Messages`, #114). Notifications sends them.
- **Data:** none of its own. Ballots are Selection's data.
- **Projects:** `GameKnights.Selection.ParticipantChoice.RankedChoice` (core) and `GameKnights.Selection.ParticipantChoice.RankedChoice.Razor` (`EditPicks`, the "Players choose" area). No `.Mcp` project.
- **Status:** built.
