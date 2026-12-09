# Selection.ParticipantChoice: RankedChoice

## How it works

Each participant ranks the games they most want to play, in order, and can tick others they'd be happy to play. A ballot ranks at least one game, marks each game only once, and uses only games still offered.

Phases: Voting, opening when the host call closes and closing on the club's voting deadline.

## Settings

`RankedChoiceSettings`:

| Setting | Default |
| --- | --- |
| Games a participant may rank (`ClubSettings.MaxRanks`) | 3 |

## Front ends

`GameKnights.Selection.ParticipantChoice.RankedChoice.Razor`: `EditPicks`, the "Players choose" area of the game night page (`/n/{token}`): picks in order and "Also happy to play".

## Journey moments

- A participant (signed in or through the open link) edits their picks and the games they'd also play, and saves them while voting is open.
- An organiser edits a participant's picks by proxy.
