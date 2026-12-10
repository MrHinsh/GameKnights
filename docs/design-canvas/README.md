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
| 5 | Your emails (phone) | Emails.dc.html | `/me/emails` (was `/me/channels`) | Not recorded |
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
| 17 | Nights list | NightsList.dc.html | `/n/{link}`, the nights list (P02) | Approved 2026-12-10 |
| 18 | Policies | Policies.dc.html | `/organiser/placement-rules`, Policies (P14) | Approved 2026-12-10 |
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

Decided by Martin on 2026-12-10 (he accepted every recommendation):

- **Board 1, the night's page** ([FR-055c](../../specs/001-first-slice/spec.md), [T233](../../specs/001-first-slice/tasks.md)):
  layout C's header with the board's body as drawn. A "Host games" button in the "Coming along?"
  card opens the BGG search and the host's nominations in place, above "Games offered", with the
  other hosts' games and who picked them in view (T231); the search has a "Not on BGG? Add it
  yourself" link opening the NM-28 form (T232). One phase pill per phase from the night's timeline,
  with its close date and time, or "until an organiser closes it". With no capacity set: "{n}
  coming" and no bar. The footer's fixed bit.ly link becomes the club link with a Copy button. The
  games search (complexity band, host, BGG mechanism) stays beside the board's people search.
  Published tables move to the board 4 page, linked from the night once published; "Join the club"
  and sign-in go to layout C's header and Me menu. The "Game nights" list above the night is
  dropped. The help note stays, at the end. One hero line for each state: voting closed (late
  sign-up, no ballot), tables published, cancelled or moved. Phone: the sections stacked in the
  board's order above the bottom tabs, accepted for now.
- **Board 5, Your emails**: at `/me/emails` (was `/me/channels`), inside the account page `/me`;
  the MCP page is `/me/ai-assistant`, reached only from inside `/me` (T218).
- **Board 17, the nights list** ([FR-055d](../../specs/001-first-slice/spec.md), [T230](../../specs/001-first-slice/tasks.md)):
  every scheduled night is listed; an unopened night opens board 1 with "Not open yet — opens
  {when}" and no actions. "Join the club" (the name step) shows first, in its current look, only to
  a browser with no name. Each night shows its phase, close time and "you're hosting", and the
  nights view's MCP tool returns the same fields. Tags: "Open now" and "Next night". Phone tabs as
  drawn.
- **Board 18, Policies** ([FR-044a](../../specs/001-first-slice/spec.md), [T222](../../specs/001-first-slice/tasks.md)):
  club, series and night policies screens are all built now (`GET · PUT /api/series/{id}/policies`,
  `GET · PUT /api/game-nights/{id}/policies`; tools `get_policies` and `set_policies` with a scope of
  club, series or night). A series or night inherits until changed and a night freezes its policies when it
  opens; it turns policies on or off and changes their settings, in the club's order. Groups shown:
  Keep apart always; Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a
  teaching choice; any policy that is on. "Manage pairs (n)" expands in place; "Mark new" leaves the
  page and stays on Members (board 10). One "Save policies" and "Cancel"; pairs save at once. The
  host's table-teach switch is `PUT /api/game-nights/{id}/nominations/{nid}/table-teach`, tool
  `set_table_teach` (T221). Item 18.8: fairness stays hidden, since it is feature 002's and not built.
- **"Are you one of these people?"** (no board; decided by Martin 2026-12-10,
  [FR-006a](../../specs/001-first-slice/spec.md), [T234](../../specs/001-first-slice/tasks.md)):
  the one-time step on board 1 for a signed-in member not yet linked to a name-only member is a
  simple list of the club's name-only members and "None of these, I'm new", in the night page's
  existing style. No new board for now. A signed-in member never sees "Join the club".
- **Theme and Email** (no board): moved to `/admin` as they are; any visual change needs an
  approved board.