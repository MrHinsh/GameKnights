# hosts

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Hosts/` ([README](../../../src/Hosts/README.md)); how a request flows and how to add a journey moment
are in [src/README.md](../../../src/README.md).

## What it owns

The projects that run the app and wire it together: the API, the API client, the screen host, the MCP server, the
workers, and the one deployable that runs them. Only hosts reference strategies. See
[architecture.md](../architecture.md) for each project's role.

Club settings (`ClubDefaultsScreen`) composes the club's defaults from their owners: it checks every value,
then writes Seating, Selection, GameNights and Membership's copy, except the phase schedule's, which nothing writes.
Its answer (`ClubDefaultsView`) is in `GameKnights.Api.Client/Screens`, with the other composed views, because its
facts belong to Membership, GameNights, Selection and Seating. The night operations' answers take their selection
mode and table building strategy from Selection and Seating. A restore runs the same upgrade steps as a start-up.
A restore keeps the backup's pending messages for delivery: the upgrade steps run while they are pending, then
each handler marked `IMessagesPeople` is recorded as having handled them, so nobody is told twice.

## Behaviour

### Navigation and layout

- **Header:** Nights (the club's Nights page; for a signed-in member the app resolves the club's current link),
  with Past nights under it, Collection and Stats, for members with an account, Organise for organisers, Admin for system admins, and the person's "Your name" as a Me menu with Sign out (it reads "Me" only when the name can't be read, and never the sign-in service's name).
- **A member with no account** also gets Collection, in the header and in the Me menu, and their Sign in
  gives them an account. Once they have given a name on this device, the header shows their name as the Me menu in place of Sign in, and it holds Notifications, Collection, "Forget me on this device" and Sign in.
- **Side menus:** Organise has Organise, Night control, Series, Build tables, Members, Policies
  (`/organiser/policies`), Club settings and Audit trail, as `docs/design-canvas/pages.md` names them. Admin has
  Theme, Email, Import, Export, Backups and System admins. The current page is marked. "← Back to
  Organise" (on Organise, "← Back to Home") is the way back above the heading. New night goes back to the page that opened it, Night control or Series. New night is under Night control.
- **Phone:** up to three bottom tabs, Nights, Organise and Me, with Admin under Me; the Me tab is lit on My account
  and its pages, Past nights, Collection and Stats. On the Admin pages the side menu becomes one select labelled
  "Admin" that opens the chosen page.
- **Save bar:** Policies, Club settings, My account, Notifications, Theme, Email, Backups and Series save through
  the one save bar (`SaveBar` in `GameKnights.Screens`): hidden until something changes, then "n unsaved changes"
  with Cancel and Save; leaving with unsaved changes asks "Leave without saving?". It asks however soon the person
  leaves: as a field changes or a button is pressed the browser asks the page whether anything is unsaved, and a
  link or back pressed first waits for the answer. If the connection is lost before the answer comes, the link or
  back goes on, unless changes are already known. A reload can't wait, so the browser asks its own question until the
  answer comes. No page keeps its own Save.
- **Loading** (`LoadingContent`) looks the same on every page, as the board `Loading.dc.html` draws it:
  a bar within a tenth of a second of a tap, with the old page kept until the new one is up; the heading first, then grey
  shapes with a line saying what is loading; "Try again" when a page or its content fails or takes over 30 seconds; and a
  spinner in the button pressed, which is never offered again while the first try may still finish. The messages are said to
  a screen reader; the bar, shapes and spinner are not. The button on a phone's Filters sheet can be pressed while its
  count loads, as the board `FilterSheet.dc.html` draws it.
- **Hidden, not disabled.** People without a role do not see its links.
- **Footer on every page:** "Powered by BGG", linking to boardgamegeek.com, "Built with GameKnights", linking to
  the repository, "Feedback and issues on GitHub", linking to the project's GitHub Discussions in a new tab with a
  note that posts there are public (board `Footer.dc.html`), and the app's version.
- **Help on every page:** a plain-language help block saying what the page is for and what to do next. A test
  fails when a page has none.

### Access

- Every `/organiser/*` page needs the organiser role and every `/admin/*` page the system admin role. A member
  without it is sent to a "Not for you" notice, someone signed in who is not a member sees only that they are not a
  member, and the API answers 403.
- When something cannot go ahead (a reset link, a failed sign-in, an unknown page) the person gets a page in the
  club's layout and theme, never a bare error.
- An unknown `/api` path answers problem details with 404.

### Sign-in

- One address, `/sign-in`, goes on to the configured sign-in strategy.
- The first-organiser link, `/setup/{token}`, signs the person in, makes them the first organiser and system
  admin, and is refused once the club is set up.
- Someone signed in uses the club link by opening a page under `/n/{link}`, by an API call that carries it
  (`/api/n/{link}` or `?link=`), or by opening any page in a browser that remembers it. If they are not a member they
  become one on that request, and their sign-in cookie takes the new role on the next. Someone with a role keeps it.
  An old link makes nobody a member.
- While a backup is being restored nobody becomes a member. They become one the next time they use the link after it,
  and until then `/join/{link}` opens the link's page.
- Sign-out is in the Me menu. It also makes the browser forget the club link.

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

**Organise** is one layout on phone and desktop; what it shows is in [GameNights](../game-nights/behaviour.md#organise).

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
(`MeScreen`), email setup, system admins, the club import, the club export, the whole Democracy night, night presentation, app feedback, the waiting list and withdrawing from a night
(`DemocracyNightScreen`, `AppFeedbackScreen`, `WaitingListScreen` and `WithdrawFromNightScreen` among them). `NightViewer` finds
who is asking, by account or by the name the browser remembers.
The minute worker deletes app feedback 365 days after it was given.

What some of them are composed from:

- **Registering with a ballot** (`RegisterWithBallotScreen`) registers someone and saves their ballot in one step, for
  every registration operation and tool. It asks Selection whether the ballot would be accepted
  (`WouldAcceptBallotAsync`), registers through GameNights, then saves the ballot through Selection. If Selection refuses
  then, it withdraws only the registration it made, and no message goes out for it.
- **An organiser's sign-ups and picks for a member** (`ForMemberScreen`) go through GameNights and Selection, on the
  channel for someone else. When it signs a member up with a ballot it uses `RegisterWithBallotScreen` on that channel.
- **What closing a phase would leave** (`NightControlScreen`, organisers only) comes from GameNights' registrations,
  Selection's offered games and who has chosen, and People's names. Night control asks Seating whether a night's tables
  are published with `GetNightsWithPublishedTablesAsync`, which reads no tables.
- **The members read** (`MembersScreen`) comes from People's accounts, name-only members and merged names
  (`GetMergedNamesWithUndoAsync`), Membership's roles and matching accounts, Seating's newcomers and GameNights' last
  night each came to (`LastNightRegisteredAsync`).
- **The Export page's counts** come from each owner's count query: People's (`CountPeopleAsync`), GameNights'
  (`CountNightsAsync` and `CountSeriesAsync`) and Selection's (`CountNightsOfferedAsync`, for the nights the file holds).
  Library says which of those games are on BGG. No file is built to show them. The file itself (`GET /api/admin/export/club.json`) comes with its own counts
  in the `Export-Counts` header, which `export_club_data` gives beside the file's text.

Two more each make one sign-in check:

- **The page frame**, the header, menus and theme around every page: `GET /api/me/club` (`IClubApi.GetMyClubAsync`, a
  `MyClubView`) gives the club as the caller sees it: `clubName` and `theme` for anyone, `name`, their Your name, for
  anyone signed in, and `clubLink` for a member with an account. `App` asks for it once and hands it to the layout and to Home, which are drawn
  in the same request. Stats takes the club's name and the viewer's from it too.
- **Home's own content**: `GET /api/home` (`IClubApi.GetHomeAsync`, a `HomeView`) gives exactly what Home shows, in one part for each kind of caller:

| Who | Part | What it gives |
| --- | --- | --- |
| A visitor who is not signed in | `welcome` (`WelcomeView`) | The welcome text with its facts |
| A member | `forMember` (`MemberHomeView`) | Who they are (`personId`); how many nights are open now (`nightsWithOpenPhase`); the current night, whether or not they are coming (`currentNight`); the last night's `date` and number of tables, `publishedTableCount` (`lastNight`, a `LastNightView`, from `IGameNightQueries.GetLastNightAsync` and `ISeatingQueries.CountPublishedTablesAsync`); their BGG username (`bggUsername`) |
| An organiser | `forOrganiser` (`OrganiserHomeView`) | How many have picked for the current night (`picked`, left out when there is none), how many members there are (`memberCount`) and how many are new (`newcomerCount`) |
| A system admin | `forSystemAdmin` (`SystemAdminHomeView`) | Whether email is on (`emailOn`), how many system admins there are (`systemAdminCount`) and the backup schedule (`backupSchedule`, a `BackupScheduleView`) |

`currentNight` (`HomeCurrentNightView`) gives the night's `gameNightId` and `date`, how many are coming (`registered`), its attendee limit (`capacity`), its `phases` (each a `PhaseView`), its tables out by time (`tablesOutBy`), whether tables are published (`tablesPublished`) and the caller's own table (`table`, a `HomeTableView`: `tableNo`, `gameName`). While voting is open it also gives how many games the caller has ranked (`pickCount`), how many they can rank (`maxRanks`) and whether they said any game (`anyGame`); while the host call is open, how many games they are bringing (`nominationCount`). An open phase with no closing time in `phases` stays open until an organiser closes it, and Home says so.

An organiser or system admin who is a member gets the member part as well. The API leaves out each part the caller's role doesn't allow. The welcome text is read only for someone not signed in; someone signed in who is not a member
gets the page's own text and no club data. How many are new is counted by the rule the Members page uses
(`IManagePlacementRules.GetNewcomersAsync`). A Home page is 2 API calls in all, or 1 for someone signed in who is not a member, because Home's own content is not asked for. For a member with no account,
whose browser remembers a club link, Home first asks whether that link is current (`GetMyNameAsync`): if it is, they go
straight to the club and Home's own content is not asked for; if it is not, Home makes 3 calls. The parity list names
`GetHomeAsync` with `get_welcome_content` for the visitor's part. It exempts the member, organiser and system admin parts,
and the page frame, from a tool: the assistant has each of these facts from its own tool, and the theme is only how the
web pages look.

Lists share one paging contract, on the audit trail, past nights, series, the nights list and the
Collection and their MCP tools: optional `search`, `filter`, `page` (from 1) and `pageSize` (25 or 50; anything
else is refused), and the answer's `total` (`matching` on the Collection). A page past the end gives the last page. With none of them an operation
gives its whole list, except where its system's page says otherwise. Exports are not paged.

The club link's host call passes Selection who acts and how: the person signed in, or the chosen name when nobody
is, through the club link. The club import nominates on the Import channel as the system admin who ran it, and the
sample and sheet seeds as the app (System), so every nomination is audited with its channel.

How the hosts name phases, modes and strategies:

- The composed screens and the seeds never name a phase. They find the phase they need by its purpose
  (`PhasePurpose.HostCall` or `PhasePurpose.Voting`), as the night's mode declares it. The screens use the purpose on each
  phase from `ISelectionQueries.GetPhasesAsync`; the seeds use the phase list (`GetPhaseListAsync`, then
  `ModePhase.WithPurpose`).
- Only a mode names its phases. Selection's Contracts keep the ids only to read events stored with a phase's number. Night
  control checks a phase name against the night's phase list from Selection.
- Each phase the API and MCP give out carries its purpose, when the night's mode names that phase, so the screens and the
  API client find a phase by purpose too, and `list_strategies` gives each mode's phases with theirs.
- A selection mode's own screens on shared pages (Democracy's Sheet view and view line) are registered with their mode in
  `GameKnights.Web`'s `ScreenAssemblies.cs`. A shared page asks `ScreenAreas` for the area with the night's mode and gets the
  screen only on a night of that mode; it never compares a mode's name. `DemocracyNightScreen` is Democracy's own screen,
  so it names Democracy, to refuse a night of another mode. Apart from it, only `GameKnights.Host`'s `Program.cs` gives
  the mode by name, where it registers the mode and its screens.
- Club settings' "(default)" mark and Build tables' strategy when none is adopted take Seating's default
  (`ClubTableBuildingDefaults.Unset.TableBuilding`), never their own string.

## Related

- Design history: [docs/archive/design.md](../../archive/design.md) (Information architecture; Navigation: layout
  C; Site map; Technology choices).
