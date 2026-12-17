# Data model: #101

No table, column or migration is added. Everything below is a response shape or a browser value.

## NameSuggestion (response, composed in `GameKnights.Api/Screens/`)
| Field | Type | Source | Rule |
| --- | --- | --- | --- |
| `id` | string | People Contracts | the person's id, so one tap joins the right person when two share a name |
| `name` | string | People Contracts | starts like `q` (case and accent insensitive) |
| `lastCame` | date or null | GameNights Contracts | the date of the last night, not cancelled, before today the person was registered for ("last came {date}", board 17d); null if never |

FR-101-4 returns the id, name and last-came date only; choosing a name joins through the existing join operation with that id.

Validation: `q` at least 2 letters, else 400; at most 5 results; hidden people excluded; 20 calls a minute per link and caller.

## Member row (`GET /api/members`, `list_members`)
Adds `suggestedAccountId: Guid?` to name-only rows. Set only when exactly one account matches by full name, or by first name and surname initial; null otherwise. Never acted on without the organiser's existing merge action.

## Paged list (all T309 and T312 operations)
| Field | Type | Rule |
| --- | --- | --- |
| `items` | list | the operation's existing row type |
| `total` | int | rows matching search and filter |
| `page` | int | 1-based; clamped to last page |
| `pageSize` | int | 25 or 50 |
Present only when a paging parameter is sent; otherwise today's response.

## Game list filters (Collection, offered games)
`players: int?`, `playTime: short | medium | long ?`, `teaching: bool?`, `hidePicked: bool?` (signed-in caller's own picks only).

## Remembered view choice (browser local storage)
Key `gk:{clubHost}:{page}:{choice}`; value a small JSON object (switch tab, filter values). Not sent to the server. Blocked storage means defaults.

## RememberedMarks (Selection table `selection_RememberedMarks`, FR-101-12)
| Field | Type | Rule |
| --- | --- | --- |
| `personId` | person id | the member; one row per member and game (unique) |
| `gameId` | game id | the game marked |
| `mark` | `Ok` or `No` | the last OK or Not for me the member gave the game; a new mark on any night replaces it |
| `at` | time | when it was last changed |

The picks read (`GET /api/n/{link}/nights/{id}/ballots/{person}`, `GET /api/me/nights/{id}/ballot`) and `get_my_picks` return `rememberedOk` and `rememberedNo` for games the night offers with no mark or rank on the member's ballot, to that member alone (signed in, or the name this browser remembers). The night's ballot is unchanged until the member saves.

When a name is merged into an account (FR-006a) its remembered marks move to the account; where both marked the same game the later mark is kept (the account's on a tie), and the merge record keeps the other whole, so undoing the merge puts every mark back.
