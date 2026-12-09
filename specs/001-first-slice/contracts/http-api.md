# HTTP API: First Slice

Minimal API endpoints under `/api`, mapped by GameKnights.Api, all thin adapters over use cases; the API description is at `/openapi/v1.json` and GameKnights.Api.Client is the typed client over it. `{link}` is a signed open-link token;
`{tables}` a signed tables token. Auth: **Open** = open-link token, **Member** / **Organiser** =
signed in with that role. Errors use RFC 9457 problem details.

## Open link (no account)

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /n/{link} | Open | Game night page: offered games, everyone's ranked picks (first names), name list |
| POST | /n/{link}/registrations | Open | Register `{ name }` or `{ personId }` (name-only only) |
| DELETE | /n/{link}/registrations/{personId} | Open | Withdraw a name-only member |
| PUT | /n/{link}/ballots/{personId} | Open | `{ ranks: [gameId], ok: [gameId], no: [gameId] }` |

Refusals: 409 duplicate name (add an initial or nickname); 403 person has an account; 409 phase
closed; 409 game night full; 410 link replaced or closed.

## Members

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /join/{invite} | — | Invite landing, starts sign-in |
| GET | /host-call | Member | The current night's host call and the member's own nominations |
| GET | /games/search?q= | Member | Search cached games, then BGG |
| POST | /game-nights/{id}/nominations | Member | `{ gameId, preferred, minPlayers?, maxPlayers? }` |
| DELETE | /game-nights/{id}/nominations/{nid} | Member | Withdraw own nomination |
| POST | /game-nights/{id}/nominations/{nid}/preferred | Member | Mark a nomination preferred |
| PUT | /game-nights/{id}/nominations/{nid}/players | Member | `{ minPlayers, maxPlayers }` (FR-037) |
| POST · DELETE | /game-nights/{id}/nominations/{nid}/expansions | Member | Add `{ bggId?, name }`; remove `?name=` (FR-037) |
| PUT | /game-nights/{id}/ballots/me | Member | Own ballot |
| GET · PUT | /me/channels | Member | Email on/off per message kind |
| GET | /club/look | — | Club name and theme, for every page's layout |

## Organisers

| Method | Path | Purpose |
|---|---|---|
| PUT | /club/settings | Club defaults: default venue, closing time, tables, default selection mode and stage settings |
| PUT | /club/theme | { theme }: neutral or ssbg (FR-038) |
| GET · POST | /series | List series; create one (recurrence, venue, times, tables, selection mode) |
| PUT · DELETE | /series/{id} | Change or end a series (applies from its next unopened night) |
| POST | /game-nights | Create a one-off game night (date, venue, selection mode) |
| PUT | /game-nights/{id}/settings | Change a night's venue, tables or selection mode before it opens |
| GET | /selection/strategies | Every stage strategy by name, with its settings and whether it is built |
| POST | /game-nights/{id}/seating/proposals | Build tables: run a named table building strategy on the night's seating snapshot, for a proposal, the strategy's draft (games that run, seats, unseated, and the strategy's own view); each run publishes TablesBuilt for the audit trail; warnings returned, such as STV with 3 ranks or fewer |
| GET | /game-nights/{id}/seating/proposals/{pid}/analyses | Table analyses for a proposal, to compare drafts |
| POST | /game-nights/{id}/seating/proposals/{pid}/adopt | Make a proposal the draft |
| POST | /game-nights/{id}/cancel · /move | Calendar exceptions |
| POST | /game-nights/{id}/open-link/replace · /close | Open-link control |
| POST | /game-nights/{id}/phases/{kind}/close · /extend · /reopen | Phase control |
| POST | /people/name-only · /people/{id}/merge | Add and merge name-only members |
| PUT | /game-nights/{id}/registrations/{personId} · /ballots/{personId} | Proxy / override |
| GET | /dashboard | Where the current night stands, and the WhatsApp reminder |
| GET | /members | Invite link, open link, members and name-only members |
| GET | /seating/current | Draft tables, the unseated list, Voters by game and the strategies offered for the current night |
| GET | /game-nights/{id}/seating/voters | Voters by game: who voted for each offered game, their rank for it and whether they are seated |
| POST · DELETE | /game-nights/{id}/seating/tables | By hand: add a table for an offered game and its host; drop a table |
| GET · PUT | /game-nights/{id}/seating/draft | Read and edit draft tables |
| POST | /game-nights/{id}/seating/publish | Publish (warnings returned, not blocking) |
| GET | /game-nights/{id}/reminder/whatsapp | Ready-to-paste text with open link |
| GET | /game-nights/{id}/export/registrations.csv · /tables.csv · /print | Exports |
| GET | /audit | Audit trail |

Nothing is scored at voting time, so there is no scores operation and no operation that chooses the
games that run on its own: table building decides them with the seats (the two earlier operations
were removed on 2026-12-09).

## Read-only tables link

| Method | Path | Auth | Purpose |
|---|---|---|---|
| GET | /t/{tables} | Signed token | Published tables, first names only |

## Live updates

SignalR hub `/hubs/votes`: `RankedCounts(gameNightId, [{ gameId, count }])`, a change signal: pages then reload everyone's picks (FR-018).
