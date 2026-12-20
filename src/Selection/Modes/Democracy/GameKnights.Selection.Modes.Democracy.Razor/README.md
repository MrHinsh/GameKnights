# GameKnights.Selection.Modes.Democracy.Razor

The Democracy mode's own screens (#113): Sheet view, the Night page laid out as the club's sign-up sheet, with its
popups, the view line ("Sheet view | Night page") and the switch-back question. Board:
`docs/design-canvas/selection/modes/democracy/SheetView.dc.html`.

- A front end: it references only the SharedKernel, Contracts and `GameKnights.Api.Client`, and reaches the app
  through `IClubApi`.
- Only `GameKnights.Web` references it.
- Colours are the existing theme roles the board names (Nominations `--accent`, Voting `--accent-2`, Tables
  `--surface`, Useful links `--bar`); no page names a colour or font.
- "Participant" is a screen label only; the code keeps the system's terms (`Capacity`, attendee).

Status: project created; pages being built.
