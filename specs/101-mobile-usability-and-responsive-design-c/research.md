# Research: #101 Mobile Usability and Responsive Design Changes

## R-1 Where `suggest_names` is composed
- Decision: `GameKnights.Api/Screens/NameSuggestScreen.cs`, reading People Contracts (names, hidden flag) and GameNights Contracts (whether the person has a past registration). Endpoint in `OpenLinkEndpoints` under the existing `/api/n/{link}` group; MCP tool in `GameKnights.Mcp` calling `IClubApi`.
- Rationale: names are People's, last-came is GameNights'; architecture.md says cross-capability screens are composed in `Screens/` and no capability reads another's tables.
- Alternatives: a People use case reading registrations (breaks the boundary); a GameNights query reading names (same).

## R-2 Route of the suggest operation
- Decision: `GET /api/n/{link}/people/suggest?q=`. The spec's `GET /n/{link}/people/suggest` is the same operation; every open-link API route sits under `/api/n/{link}` (OpenLinkEndpoints.cs), and `/n/{link}` is the page route.
- Alternatives: a bare `/n/...` API route (collides with the page route).

## R-3 Remembered choices
- Decision: browser local storage, key `gk:{clubHost}:{page}:{choice}` (per club and page, not per night), read and written through one small JS interop helper in `GameKnights.Web/Shared`; if storage throws, the default view shows (FR-101-3). Applies to club link attendees too.
- Alternatives: server-side preference (adds stored data, Principle IV); cookies (sent on every request).

## R-4 Paging shape
- Decision: optional `search`, `filter`, `page` (1-based), `pageSize` (25 or 50; any other size is refused with 400). No parameters means today's response. Paged responses add `total`, `page`, `pageSize`; a page past the end returns the last page. Exports are not paged.
- Placement (T008): `Paging` and `PagedResult<T>` in `GameKnights.Api.Client/Screens` (the shared screen views; the boundary test keeps other shapes out of the client), which the API screens, the MCP tools and every page already reference; each capability still searches and filters its own rows and the screen pages them, so no capability reads another's internals. A page size other than 25 or 50 is refused (400, code `page-size`), as tasks T008 says, not clamped.
- Rationale: FR-101-6; `/api/audit` and `/api/collection` already take `page`/`pageSize`-like parameters, so this extends the existing pattern.

## R-5 `suggestedAccountId` matching
- Decision: a Membership query (People Contracts supply names) builds one dictionary of accounts keyed by normalised full name and by first name plus surname initial; a name-only member gets an id only when exactly one account matches. Computed per request in one pass.
- Alternatives: stored suggestion (stale, adds data).

## R-6 Teach answers for Voters by game (Q-6)
- Decision: an API change is needed (checked by T002 against `SeatingScreen.cs`). The voters' teach answers reach the screen (`VoterBallot.Teach`, read by `BoardCheck`), but `OfferPointsView` (Points and voters by game) carries only names by place, and `get_table_analyses` returns no teach answers. T052 adds them to `OfferPointsView` (who needs a teach, and the "Needs a teach" count) with `get_build_tables` in the same commit and its parity entry; see `contracts/api-and-mcp.md`.

## R-7 Responsive guard
- Decision: Playwright tests reusing the `AccessibilityTests` page lists; viewports 320x568, 390x844, 1280x800; wait for network idle and the page's loaded marker; fail on `scrollWidth > clientWidth`, on `scrollHeight > budget x viewport height` at 390, on an empty page or an error notice. Second seed (120 attendees, 60-char titles, 40-char names) for the overflow check only.
- Page list (T001), taken from `tests/E2E/AccessibilityTests.cs` and shared with it through `ResponsiveGuardTests`, so a page added there is guarded too:
  - Public, signed out (8): `/`, `/notice/invite-invalid`, `/not-found`, `/no-such-page`, `/sign-in`, `{link}`, `{night}`, `{picks}`.
  - Signed in as the organiser and System admin (34): `/`, `/me`, `/me/ai-assistant`, `/me/channels`, `/me/emails`, `/me/notifications`, `/collection`, `/host-call`, `/past-nights`, `/past-nights/{past}`, `/stats`, `{link}`, `{night}`, `{night}/tables`, `{picks}`, `/organiser`, `/organiser/audit`, `/organiser/build-tables`, `/organiser/club`, `/organiser/members`, `/organiser/nights`, `/organiser/nights/new`, `/organiser/nights/{id}/policies`, `/organiser/nights/{id}/print`, `/organiser/placement-rules`, `/organiser/seating`, `/organiser/series`, `/organiser/series/{series}/policies`, `/admin/backups`, `/admin/email`, `/admin/export`, `/admin/import`, `/admin/people`, `/admin/theme`. (The tasks said 36; the list holds 34.)
  - `Web/Shared/` at this checkout: `AppVersionText`, `AttendeeReturn`, `MainLayout`, plus the #101 `BottomSheet`, `SaveBar`, `RememberedChoice` and `CompactList`.
  - Over budget on 2026-12-16 (the guard's `StillOverBudget`, each with its rider): night page 23.2 and picks 18.6 screens (T021); club link 321 px wide at 320 (T022, T047); Members 38.4 (T033); Audit trail 9.2 (T039); Club settings 6.1 (T046); a past night 8.3 and the print page 8.6 (no rider names them). On the large seed the night page is 455 px wide at 320 and 390 (T021). Build tables, Stats and every other page are within budget.
  - Budgets at 390 px: `{night}`, `{picks}`, `/organiser/members`, `/organiser/build-tables` 4 screens; every other page 6.

## R-8 Rate limit for suggest
- Decision: ASP.NET Core fixed-window limiter, 20 per minute, partitioned by link plus caller (attendee cookie or account, else IP); 429 as problem details with a `code`.

## R-9 Stats "draws only the active tab"
- Decision: all three `role=tabpanel` elements stay in the DOM with `hidden`; only the active panel fetches and renders rows (FR-101-7).
