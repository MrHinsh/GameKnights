# GameKnights.Selection.Modes.Democracy.Razor

The Democracy mode's own screens (#113): Sheet view, the Night page laid out as the club's sign-up sheet, with its
popups, the view line ("Sheet view | Night page") and the switch-back question. Board:
`docs/design-canvas/selection/modes/democracy/SheetView.dc.html`.

- `SheetView.razor`: the sheet, shown inside the Night page through the `ScreenAreas.NightView` area.
- `ViewLine.razor`: "Democracy night · view  Sheet view | Night page" on Sheet view, the Night page and My picks (the
  `ScreenAreas.NightViewSwitch` area), hidden when the club turns the view switch off. Choosing keeps the view for a
  known person; a visitor's choice lasts for the visit.
- `Popups/`: `SheetDialog` (the shared modal), the cell popups (`ChoicePopup`, `HappyPopup`, `HostGamesPopup`,
  `JoinPopup`) and `SwitchBackSheet`, "How can we make the app better?", asked by the view line before switching back
  to Sheet view ("Just switch" sends nothing; a failed send, or a view that can't be kept, says so, keeps the text and
  does not switch). `NominatedGame` is the shared game card as the boards draw it. Join name's field is the Night page's
  own (`ScreenAreas.JoinName`), and Host games' finder is the game offering option's (`ScreenAreas.GameOffering`).
- Each choice stays in the cell it was made in (`RankPlaces`, `BallotView.Places`); a game its host withdrew is an empty
  cell and never stops another cell being saved. Once a phase closes, your cells open read-only popups that say why.
- The hero is the Night page's `NightHero`, facts only, passed in as `Hero`. "Host games" with no place on the night says
  so and offers "+ Join the reserves" (`HostGamesPopup`).
- Both choices on the view line that change the view are buttons, not links: following a link, the page leaves before the
  view is saved.
- A full night (a limit set and reached) shows the Reserves List in the Voting column and "+ Join the reserves" in
  place of "+ Attending this week"; with no name on this browser, Join name comes first (`JoinPopup` with `NameOnly`). A night not open yet (`MyPhase.NotOpenYet`: its Host call has not started) shows neither button.
- A name-only member's view, feedback and reserves go by the browser's own call (`gkSetDemocracyView`, `gkSendFeedback` and
  `gkDemocracyView` in `App.razor`), so the club-link cookie says who it is. The screens' server-side calls carry a sign-in,
  or the remembered name and its club link sealed by the web host (`ForwardedCaller`); the API trusts no unsealed name.
- A front end: it references only the SharedKernel, Contracts, `GameKnights.Api.Client` and `GameKnights.Library.Razor`
  (the shared game card), and reaches the app through `IClubApi`.
- Only `GameKnights.Web` references it.
- Colours are the existing theme roles the board names (Nominations `--accent`, Voting `--accent-2`, Tables
  `--surface`, Useful links `--bar`); no page names a colour or font.
- "Participant" is a screen label only; the code keeps the system's terms (`Capacity`, attendee).

Status: Sheet view, the view line and the switch-back question are built.
