# hosts

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Hosts/` ([README](../../../src/Hosts/README.md)); how a request flows and how to add a journey moment
are in [src/README.md](../../../src/README.md).

## What it owns today

The projects that run the app and wire it together: the API, the API client, the screen host, the MCP server, the
workers, and the one deployable that runs them. Only hosts reference strategies. See
[architecture.md](../architecture.md) for each project's role.

Club settings (`ClubDefaultsScreen`) composes the club's defaults from their owners (#117): it checks every value,
then writes Seating, Selection, GameNights and Membership's copy. The night operations' answers take their selection
mode and table building strategy from Selection and Seating. The two host lines that name a default table building
strategy, Club settings' "(default)" mark and Build tables' strategy when none is adopted, take Seating's default
(`ClubTableBuildingDefaults.Unset.TableBuilding`), never their own string (#115). The strategy snapshot tests
(`tests/Architecture/StrategySnapshotTests.cs`, `tests/Integration/StrategySnapshotTests.cs` and the shared kit in
`tests/Integration/StrategyKitTests.cs`) prove that every strategy of an opened night is chosen from the night's
snapshot through its slot registry, and hold every strategy to the same rules. A restore runs the same upgrade steps as a start-up.
A restore keeps the backup's pending messages for delivery (#120): the upgrade steps run while they are pending, then
each handler marked `IMessagesPeople` is recorded as having handled them, so nobody is told twice.

## Behaviour

### Navigation and layout

- **Header:** Nights (the club's Nights page; for a signed-in member the app resolves the club's current link),
  Organise for organisers, Admin for system admins, and the person's "Your name" as a Me menu with Sign out (it reads "Me" until the name loads, never the sign-in service's name).
- **A club visitor** (the club link, no account) also gets Collection, in the header and in the Me menu, and their Sign in
  joins the club by its link (#113).
- **Side menus:** Organise has Organise, Night control, Series, Build tables, Members, Policies
  (`/organiser/policies`), Club settings and Audit trail, as `docs/design-canvas/pages.md` names them. Admin has
  Theme, Email, Import, Export, Backups and System admins. The current page is marked, and a line above the page
  names the area and the menu item it is under ("Organise › Members"); Organise itself has none, only "← Back to
  Home". New night is under Night control.
- **Phone:** up to three bottom tabs, Nights, Organise and Me, with Admin under Me; the Me tab is lit on My account
  and its pages, Past nights, Collection and Stats. On the Admin pages the side menu becomes one select labelled
  "Admin" that opens the chosen page.
- **Save bar:** Policies, Club settings, My account, Notifications, Theme, Email, Backups and Series save through
  the one save bar (`SaveBar` in `GameKnights.Screens`): hidden until something changes, then "n unsaved changes"
  with Cancel and Save; leaving with unsaved changes asks "Leave without saving?". No page keeps its own Save.
- **Hidden, not disabled.** People without a role do not see its links.
- **Footer on every page:** "Powered by BGG", linking to boardgamegeek.com, "Built with GameKnights", linking to
  the repository, "Feedback and issues on GitHub", linking to the project's GitHub Discussions in a new tab with a
  note that posts there are public (#75, board `Footer.dc.html`), and the app's version.
- **Help on every page:** a plain-language help block saying what the page is for and what to do next. A test
  fails when a page has none.

### Access

- Every `/organiser/*` page needs the organiser role and every `/admin/*` page the system admin role. A signed-in
  person without it is sent to a "Not for you" notice, and the API answers 403.
- When something cannot go ahead (a reset link, a failed sign-in, an unknown page) the person gets a page in the
  club's layout and theme, never a bare error.
- An unknown `/api` path answers problem details with 404.

### Sign-in

- One address, `/sign-in`, goes on to the configured sign-in strategy.
- The first-organiser link, `/setup/{token}`, signs the person in, makes them the first organiser and system
  admin, and is refused once the club is set up.
- Sign-out is in the Me menu.

### The MCP server

- `/mcp`, over Streamable HTTP, for account holders only. Without an access token it answers 401 with its
  protected resource metadata.
- It serves every system's tools and forwards the caller's account to the API, so a tool can do only what its
  caller can do on the screens.
- AI assistant (`/me/ai-assistant`), reached only from My account, gives the connection steps.

### Workers and start-up

See [architecture.md](../architecture.md), Background work and Data. On every start the host readies the database,
then runs each registered upgrade step (`IUpgradeStep`) in its own scope, then seeds (development and test sites),
and only then lets the workers go.

### Health and version

- `/health` is the health check; `/alive` stays up while the database is being readied.
- The version is in the footer of every page, the `X-App-Version` header on every response, and the MCP server's
  reported version.

## Screens in the Web host

| Page | Route | Who |
| --- | --- | --- |
| Home | `/` | Everyone |
| Organise | `/organiser` | Organisers |
| Club settings | `/organiser/club` | Organisers |
| Theme | `/admin/theme` | System admins |
| My account | `/me` | Signed-in members |
| AI assistant | `/me/ai-assistant` | Signed-in members |
| Notice, Not found, Error | `/notice/{code}`, `/not-found`, `/error` | Everyone |

**Organise** is one layout on phone and desktop: names claimed (until dismissed), then the next night's card first,
with its phase, "{n} coming · {x} of {n} have picked · {g} games offered", Build tables and Night control, and the
WhatsApp reminder's summary with "Copy reminder for WhatsApp".

## Fields that listen as you type

A field that listens as you type keeps every letter, however slow the connection: it binds with `@bind` and
`@bind:event="oninput"`, never `value="@…"` with `@oninput`, which writes an earlier answer over what was typed since. A
sheet that opens late leaves the cursor in the field someone is already typing in.

Focus goes into a sheet as it opens and back to what opened it as it closes, and Escape closes the sheet on top only: a
filter opened over Host games closes, and Host games stays (`sheets.js` in `GameKnights.Web`, `SheetDialog` in `GameKnights.Screens`).

## Composed screens in the API

`GameKnights.Api/Screens/` composes journeys that span systems: Night control, Organise, Club settings (club
defaults), the club link's pages, name suggestions for the Join name sheet (`NameSuggestScreen`: People's names
with GameNights' last-came dates), the audit trail, past nights, your nights and the offered games' filters
(`MeScreen`), email setup, system admins, the club import, the club export, the whole Democracy night, night presentation, app feedback, the waiting list and withdrawing from a night.

For #113 these are `DemocracyNightScreen`, `WaitingListScreen`, `WithdrawFromNightScreen` and `AppFeedbackScreen`; `NightViewer` finds
who is asking, by account or by the name the browser remembers.
The minute worker deletes app feedback 365 days after it was given.

Lists share one paging contract (FR-101-6), on the audit trail, past nights, series, the nights list and the
Collection and their MCP tools: optional `search`, `filter`, `page` (from 1) and `pageSize` (25 or 50; anything
else is refused), and the answer's `total` (`matching` on the Collection). A page past the end gives the last page. With none of them an operation
answers as it did before. Exports are not paged.

The club link's host call passes Selection who acts and how: the person signed in, or the chosen name when nobody
is, through the club link. The club import nominates on the Import channel as the organiser who ran it, and the
sample and sheet seeds as the app (System), so every nomination is audited with its channel.

The composed screens and the seeds never name a phase: they find the phase they need by its purpose
(`PhasePurpose.HostCall` or `PhasePurpose.Voting`), as the night's mode declares it (#115 FR-003).
The screens use the purpose on each phase from `ISelectionQueries.GetPhasesAsync`; the seeds use the phase list
(`GetPhaseListAsync`, then `ModePhase.WithPurpose`). Only a mode names its phases. Selection's Contracts keep the ids only to
read events stored with a phase's number. Night control checks a phase name
against the night's phase list from Selection (#114). Each phase the API and MCP give out carries its purpose, when the night's mode names that phase, so the
screens and the API client find a phase by purpose too, and `list_strategies` gives each mode's phases with theirs.

A selection mode's own screens on shared pages (Democracy's Sheet view and view line) are registered with their mode in
`GameKnights.Web`'s `ScreenAssemblies.cs`. A shared page asks `ScreenAreas` for the area with the night's mode and gets
the screen only on a night of that mode; it never compares a mode's name (#115 FR-007). `DemocracyNightScreen` is
Democracy's own screen, so it alone among the API's screens names Democracy, to refuse a night of another mode.

## Related

- Design history: [docs/archive/design.md](../../archive/design.md) (Information architecture; Navigation: layout
  C; Site map; Technology choices).
