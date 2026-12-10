# Design canvas

A copy of the page design canvas, "South Side Board Games – site design" (artifact
`aae06416-37dd-4c0f-a21e-9253c5c248a2`, version `1796836100-1203`, last changed 2026-12-09), saved
here for task T224. Open `canvas.json` for the layout; each board is one `*.dc.html` file.
[design.md](../design.md) describes the design in words.

When the canvas changes, copy its `project/` files here again and update the version above and the
table below in the same commit.

The navigation layouts are a separate canvas, in [design/navigation](../../design/navigation/project/).

| # | Board | File | Built as | Approved by Martin |
|---|-------|------|----------|--------------------|
| 1 | Game night (overview) | Main.dc.html | `/n/{link}/nights/{id}`, the night's page | Not recorded |
| 2 | Edit picks (desktop) | EditPicks.dc.html | The vote screen | Not recorded |
| 3 | Edit picks (phone) | Phone.dc.html | The vote screen on a phone | Not recorded |
| 4 | Published tables (phone) | Tables.dc.html | The night's published tables | Not recorded |
| 5 | Your emails (phone) | Emails.dc.html | `/me/channels` | Not recorded |
| 6 | Home (signed in) | Home.dc.html | `/` | Not recorded |
| 7 | Nominate games (host) | Nominate.dc.html | The host's nomination screen | Not recorded |
| 8 | Organiser dashboard | Dashboard.dc.html | `/organiser` | Not recorded |
| 9 | Seating (organiser) | Seating.dc.html | `/organiser/seating` | Not recorded |
| 10 | Members (organiser) | Members.dc.html | `/organiser/members` | Not recorded |
| 11 | Club defaults (organiser) | ClubDefaults.dc.html | Club defaults | Not recorded |
| 12 | Series list and editor (organiser) | Series.dc.html | Series | Not recorded |
| 13 | One-off night (organiser) | OneOffNight.dc.html | One-off night | Not recorded |
| 14 | Night control (organiser) | NightControl.dc.html | Night control | Not recorded |
| 15 | Night control (phone) | NightControlPhone.dc.html | Night control on a phone | Not recorded |
| 16 | Build tables (organiser) | BuildTables.dc.html | `/organiser/build-tables` | Not recorded |

"Not recorded" means nothing in the repository says whether Martin approved the board; it is filled
in as he confirms each one. Whether each built page matches its board is checked separately.
