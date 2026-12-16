# API and MCP contracts: #101

Every change below lands with its `IClubApi` method, its MCP tool and its `ParityTests` entry in the same commit. All new parameters are optional; with none, each operation answers as today.

| Rider | API operation | MCP tool | Change |
| --- | --- | --- | --- |
| T314 | `GET /api/n/{link}/people/suggest?q=` (new, `Screens/NameSuggestScreen`) | `suggest_names(link, q)` (new) | returns `NameSuggestion[]` (max 8); 400 under 2 letters; 429 over 20/min |
| T314 | `GET /api/n/{link}/nights` | (unchanged) | no longer carries the full known-name list |
| T306 | `GET /api/members?tab&search&filter=all|new|matches&page&pageSize` | `list_members` same args | name-only rows add `suggestedAccountId` |
| T309 | `GET /api/audit?search&filter&page&pageSize` | `get_audit_log` | adds `search`, `total` |
| T309 | `GET /api/past-nights?search&filter&page&pageSize` | `list_past_nights` | no longer pages by ten by default for the page; `total` |
| T309 | `GET /api/series?search&filter&page&pageSize`, nights list in `/api/me/nights` | `list_series`, `list_upcoming_nights` | paging and search |
| T309/T312 | `GET /api/collection?search&page&pageSize&players&playTime&teaching&hidePicked` | `get_collection` | filters and `total` |
| T312 | offered games for a night (Selection) `?players&playTime&teaching&hidePicked` | `list_offered_games` | filters |
| T311 | `GET /api/game-nights/{id}/seating/voters` and `/api/seating/current` (`SeatingScreen`, `OfferPointsView`) | `get_build_tables` | adds each voter's teach answer per offered game and a `needsTeach` count (T002 found it missing; added by T052) |
| T305, T313 | existing pick, register and upcoming-nights operations | `set_my_picks`, `register_for_night`, `list_upcoming_nights` | none |
| T307, T308, T310, T315 | none | none | layout and tests only |

Errors are RFC 9457 problem details with a `code` (`suggest-too-short`, `suggest-rate-limited`).
