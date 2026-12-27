# GameKnights.Selection.Modes.Democracy.Razor

The Democracy mode's own screens (#113): Sheet view, the Night page laid out as the club's sign-up sheet, with the
modal sheets its cells open, the view line ("Sheet view | Night page") and the switch-back question. Board:
`docs/design-canvas/selection/modes/democracy/SheetView.dc.html`.

- `SheetView.razor`: the sheet, shown inside the Night page through the `ScreenAreas.NightView` area.
- `ViewLine.razor`: "Democracy night · view  Sheet view | Night page" on Sheet view, the Night page and My picks (the
  `ScreenAreas.NightViewSwitch` area), hidden when the club turns the view switch off. Choosing keeps the view for a
  known person; a visitor's choice lasts for the visit.
- `Sheets/`: what the cells open (`ChoiceSheet`, `HappySheet`, `HostGamesSheet`, `JoinSheet`), each in the shared modal sheet
  (`SheetDialog` in `GameKnights.Screens`), and `SwitchBackSheet`, "How can we make the app better?", asked by the view line before switching back
  to Sheet view ("Just switch" sends nothing; a failed send, or a view that can't be kept, says so, keeps the text and
  does not switch). `NominatedGame` is Library's `GameCard` with a nomination's details and its host's
  tutorial. Join name's field is the Night page's
  own (`ScreenAreas.JoinName`), and Host games' finder is the game offering option's (`ScreenAreas.GameOffering`).
- Each choice stays in the cell it was made in (`RankPlaces`, `BallotView.Places`); a game its host withdrew is an empty
  cell and never stops another cell being saved. Once a phase closes, your cells open read-only sheets that say why.
- A Host card has the club's number of Game cells (`DemocracyNight.MaxNominationsPerHost`), and never fewer than a host's highest number.
- Each of a host's games is in the cell of its `Number`. `HostGamesSheet` with a `Number` is that cell: its game with Clear, then
  the finder (`NominateGames` with `FinderOnly`), which replaces it there; past the most a host may bring it has only Clear. With none it is "Host games", the finder alone. It
  reads again while it is open when what the host may do, or their games, change: someone on the waiting list given a place goes on and nominates a game.
- "Any Game (No Preference)" (`AnyGameWords.NoPreference`) is first in every `ChoiceSheet` and shows as the 1st Choice. Chosen from any cell, the sheet becomes
  "Your 1st choice" and asks "How heavy?" (FR-027): No preference, or light, medium or heavy or the closest, each saved at once. The cell then says "Any Game (Light)" (`AnyGameWords.InPlaceOfPicks`).
- `LeaveSheet` (in `GameKnights.Screens`, as the Night page uses it too) is "Can't come?", opened from your own name on your Participant card or the Reserves List, and by "Can't come?" and "Leave the Reserves List" there; a host is told to
  withdraw their games first.
- Three Choice cells whatever the night ranks (`ChoiceSheet.Cells`): a game ranked 4th or lower on My picks can be chosen
  into a cell. Why a change was refused stays on show through live updates until the person acts again.
- The hero is the Night page's `NightHero`, facts only, passed in as `Hero`. "Host games" with no place on the night says
  so and offers "+ Join the reserves" (`HostGamesSheet`); it says the night is full only when it is. A hosting link
  (`/host-call`, `?host=1`) opens it at once (`OpenHosting`).
- Useful links (`UsefulLinks.razor`) shows the club link with Copy and what members want to play, a page at a time, read from Library
  through `IClubApi` apart from the night, so a list that can't be read never stops the sheet. When a member's own list doesn't load it says "Your list didn't load."
  with "Try again", which asks for that list alone, and "Loading your list…" while it is asked for (`LoadingContent`).
- "Can't come?" on Nights and the "You have a place" message open the Night page with `?view=guided`, for that visit only.
- Both choices on the view line that change the view are buttons, not links: following a link, the page leaves before the
  view is saved.
- A full night (a limit set and reached), and one with anyone still waiting, shows the Reserves List in the Voting column and "+ Join the reserves" in
  place of "+ Attending this week"; with no name on this browser, Join name comes first (`JoinSheet` with `NameOnly`). A night not open yet (`NightOpened` is false: its Host call has not started) shows neither button.
- A name-only member's presentation, app feedback and waiting for a place go by the browser's own call (`gkSetNightPresentation`, `gkGiveAppFeedback`,
  `gkWaitForPlace` and `gkNightPresentation` in `App.razor`), so the club-link cookie says who it is. The screens' server-side calls carry a sign-in,
  or the remembered name and its club link sealed by the web host (`ForwardedCaller`); the API trusts no unsealed name.
- A front end: it references only the SharedKernel, Contracts, `GameKnights.Api.Client`, `GameKnights.Screens` and
  `GameKnights.Library.Razor` (the shared game card), and reaches the app through `IClubApi`.
- Only `GameKnights.Web` references it.
- Colours are the existing theme roles the board names (Nominations `--accent`, Voting `--accent-2`, Tables
  `--surface`, Useful links `--bar`); no page names a colour or font.
- "Participant limit" is a screen label only; the system's term is attendee limit (`Capacity` in the code).

Status: Sheet view, the view line and the switch-back question are built.
