# Design canvas

A copy of the page design canvas, "South Side Board Games – site design" (artifact
`aae06416-37dd-4c0f-a21e-9253c5c248a2`, version `1796836100-1203`, last changed 2026-12-09), saved
here for task T224. Open `canvas.json` for the layout; each board is one `*.dc.html` file.
[design.md](../design.md) describes the design in words.

When the canvas changes, copy its `project/` files here again and update the version above and the
table below in the same commit.

The navigation layouts are a separate canvas, in [navigation/project](navigation/project/). Layout C ([OptionC.dc.html](navigation/project/OptionC.dc.html)) was approved by Martin on 2026-12-10; layouts A (`Main.dc.html`) and B (`OptionB.dc.html`) there are history only.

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
| 17 | Nights list | NightsList.dc.html | `/n/{link}`, the nights list (P02) | Draft 2026-12-10, not approved |
| 18 | Policies | Policies.dc.html | `/organiser/placement-rules`, Policies (P14) | Draft 2026-12-10, not approved |
| C | Navigation layout C | [navigation/project/OptionC.dc.html](navigation/project/OptionC.dc.html) | The header, side menus and phone tabs of every page | Approved 2026-12-10 |

"Not recorded" means nothing in the repository says whether Martin approved the board; it is filled
in as he confirms each one. Whether each built page matches its board is checked separately.

## Later decisions that override the boards

These were decided after the boards were drawn. Where a board disagrees, the decision wins; build
the rest of the board as drawn.

- Navigation is layout C, not the menus drawn on the page boards
  ([FR-055](../../specs/001-first-slice/spec.md), [T217](../../specs/001-first-slice/tasks.md)).
- The current night first: the club link, Home for a known club and Nights open the one active
  night's page directly ([FR-055b](../../specs/001-first-slice/spec.md), [T230](../../specs/001-first-slice/tasks.md)).
- Hosting happens on the night's page with the other hosts' games in view; there is no separate
  hosting page. Board 7 (Nominate games) becomes part of board 1's night page
  ([FR-012c](../../specs/001-first-slice/spec.md), [T231](../../specs/001-first-slice/tasks.md)).
- A host can offer a game that is not on BGG ([FR-012d](../../specs/001-first-slice/spec.md), [T232](../../specs/001-first-slice/tasks.md)).
- Theme and Email are under `/admin`, for system admins, not in the organiser's pages
  ([FR-055](../../specs/001-first-slice/spec.md), plan P20 and P21).
- "Placement rules" is named Policies; "Volunteer" is named Open host call
  ([FR-055](../../specs/001-first-slice/spec.md)).
- "Use with your AI assistant" is in no menu and on no tile; it is the MCP page of the person's own
  account page ([T218](../../specs/001-first-slice/tasks.md), plan P30).