# hosts

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Hosts/` ([README](../../../src/Hosts/README.md)). How a request flows and how to add a journey moment are in
[src/README.md](../../../src/README.md).

## What it owns

The projects that run the app and wire it together: the API, the API client, the screen host, the MCP server, the
workers, and the one deployable that runs them. The [architecture](../architecture.md#hosts) gives each project's role.

## Screens

These pages are in the Web host.

| Page | Route | Who |
| --- | --- | --- |
| Home | `/` | Everyone |
| Organise | `/organiser` | Organisers |
| Club settings | `/organiser/club` | Organisers |
| Theme | `/admin/theme` | System admins |
| My account | `/me` | Members with an account |
| AI assistant | `/me/ai-assistant` | Members with an account |

Notice (`/notice/{code}`), Not found (`/not-found`) and Error (`/error`) are the app's answers, shown to everyone.

What the pages do is in [game-nights](../game-nights/behaviour.md#organise) (Organise),
[membership](../membership/behaviour.md) (Home, Club settings and Theme) and [people](../people/README.md) (My account).
Organise is one layout on a phone and a desktop.

## Behaviour

### Navigation

People see only the links their role gives them; the rest are hidden, not disabled.

- **The header** has Nights, with Past nights under it, Collection and Stats for members with an account; Organise for
  organisers; and Admin for system admins. The Me menu carries the person's "Your name" and holds Sign out. It reads
  "Me" only when the name can't be read, and never shows the sign-in service's name.
- **A member with no account** has Collection in the header and in the Me menu, and a Sign in that gives them an
  account. Once they have given a name on the device, the Me menu carries that name in place of Sign in, and holds
  Notifications, Collection, "Forget me on this device" and Sign in.
- **The Organise side menu** has Organise, Night control, Series, Build tables, Members, Policies, Club settings and
  Audit trail. New night comes under Night control.
- **The Admin side menu** has Theme, Email, Import, Export, Backups and System admins.
- **The current page is marked** in its side menu.
- **The way back** is above the heading: "← Back to Organise", or "← Back to Home" on Organise. New night goes back to
  the page that opened it, Night control or Series.
- **On a phone** there are up to three bottom tabs: Nights, Organise and Me, with Admin under Me. The Me tab is lit on
  My account and its pages, Past nights, Collection and Stats. On the Admin pages the side menu becomes the [Admin
  selector](../lexicon.md#screens).

### On every page

- **The footer** has "Powered by BGG", linking to boardgamegeek.com; "Built with GameKnights", linking to the
  repository; "Feedback and issues on GitHub", linking to the project's GitHub Discussions in a new tab, with a note
  that posts there are public; and the app's version.
- **Help** is a plain-language block saying what the page is for and what to do next. A test fails when a page has none.

### Saving

Policies, Club settings, My account, Notifications, Theme, Email, Backups and Series save through the one [save
bar](../lexicon.md#screens) (`SaveBar` in `GameKnights.Screens`). None of them keeps a Save of its own.

- **The question about leaving comes however soon the person leaves.** As a field changes or a button is pressed, the
  browser asks the page whether anything is unsaved, and a link or back pressed first waits for the answer.
- **If the connection is lost before the answer comes,** the link or back goes on, unless changes are already known.
- **A reload can't wait,** so the browser asks its own question until the answer comes.

### Loading

Loading looks the same on every page (`LoadingContent`).

- **A tap** shows a bar within a tenth of a second, and the old page stays until the new one is up.
- **The heading comes first,** then grey shapes with a line saying what is loading.
- **"Try again"** shows when a page or its content fails or takes over 30 seconds.
- **A button that is working** has a spinner, and is never offered again while the first try may still finish. The
  button on a phone's Filters sheet can be pressed while its count loads.
- **A screen reader** is told the messages, not the bar, shapes or spinner.

### Typing and sheets

- **A field that listens as you type** keeps every letter, however slow the connection. It binds with `@bind` and
  `@bind:event="oninput"`, never `value="@…"` with `@oninput`, which writes an earlier answer over what was typed since.
- **A sheet that opens late** leaves the cursor in the field someone is already typing in. Otherwise focus goes into a
  sheet as it opens, and back to what opened it as it closes.
- **Escape closes only the sheet on top:** a filter opened over Host games closes, and Host games stays (`sheets.js` in
  `GameKnights.Web`, `SheetDialog` in `GameKnights.Screens`).

### Access

- **A member without the role a page needs** is sent to a "Not for you" notice. The
  [architecture](../architecture.md#api-screens-and-mcp) says which pages need which role, and what the API answers.
- **Someone signed in who is not a member** sees only that they are not one.
- **When something cannot go ahead** (a reset link, a failed sign-in, an unknown page) the person gets a page in the
  club's layout and theme, never a bare error.
- **An unknown `/api` path** answers problem details with 404.

### Sign-in

- **One address,** `/sign-in`, goes on to the configured [sign-in strategy](../people/README.md#extension-points).
- **The first-organiser link** is `/setup/{token}`. It signs the person in and makes them [the first
  organiser](../rules.md#roles).
- **Using the club link.** Someone signed in uses it by opening a page under `/n/{link}`, by an API call that carries it
  (`/api/n/{link}` or `?link=`), or by opening any page in a browser that remembers it. If they are not a member they
  become one on that request, and their sign-in cookie takes the new role on the next. Someone with a role keeps it. An
  old link makes nobody a member.
- **While a backup is being restored** nobody becomes a member. They become one the next time they use the link after
  it, and until then `/join/{link}` opens the link's page.
- **Sign-out** also makes the browser forget the club link.

### The MCP server

- **Where and who.** `/mcp`, over Streamable HTTP, for account holders only. Without an access token it answers 401 with
  its protected resource metadata.
- **What it can do.** It serves every system's tools and forwards the caller's account to the API, so a tool can do only
  what its caller can do on the screens.
- **How to connect.** AI assistant, reached only from My account, gives the steps.

### Start-up, health and version

- **Start-up and the workers** are in the architecture ([Data](../architecture.md#data) and [Background
  work](../architecture.md#background-work)). Seeding is for development and test sites, and the workers start only
  after it.
- **`/health`** is the health check. **`/alive`** stays up while the database is being readied.
- **The version** is in the footer of every page, the `X-App-Version` header on every response, and the MCP server's
  reported version.

## Composed screens in the API

`GameKnights.Api/Screens/` composes the journeys that span systems:

- **For a night:** the club link's pages, your nights and the offered games' filters (`MeScreen`), past nights, the
  whole Democracy night (`DemocracyNightScreen`), night presentation, the waiting list (`WaitingListScreen`) and
  withdrawing from a night (`WithdrawFromNightScreen`).
- **For organisers:** Organise, Night control, Club settings (`ClubDefaultsScreen`, which writes [each default to its
  owner](../architecture.md#data)) and the audit trail.
- **For system admins:** email setup, system admins, the club import and the club export.
- **For the Join name sheet:** name suggestions (`NameSuggestScreen`), People's names with GameNights' last-came dates.
- **App feedback** (`AppFeedbackScreen`), for whoever gives it and the system admins who read it.
- **For every page:** the page frame and Home, below.

`NightViewer` finds who is asking, by account or by the name the browser remembers.

What some of them are composed from:

- **Club settings.** Its answer (`ClubDefaultsView`) is in `GameKnights.Api.Client/Screens`, with the other composed
  views, because its facts belong to Membership, GameNights, Selection and Seating.
- **Registering with a ballot** (`RegisterWithBallotScreen`) registers someone and saves their ballot in one step, for
  every registration operation and tool. It asks Selection whether the ballot would be accepted
  (`WouldAcceptBallotAsync`), registers through GameNights, then saves the ballot through Selection. If Selection
  refuses then, it withdraws only the registration it made, and no message goes out for it.
- **An organiser's sign-ups and picks for a member** (`ForMemberScreen`) go through GameNights and Selection, on the
  channel for someone else. When it signs a member up with a ballot it uses `RegisterWithBallotScreen` on that channel.
- **What closing a phase would leave** (`NightControlScreen`, organisers only) comes from GameNights' registrations,
  Selection's offered games and who has chosen, and People's names. Night control asks Seating whether a night's tables
  are published with `GetNightsWithPublishedTablesAsync`, which reads no tables.
- **The members read** (`MembersScreen`) comes from People's accounts, name-only members and merged names
  (`GetMergedNamesWithUndoAsync`), Membership's roles and matching accounts, Seating's newcomers and GameNights' last
  night each came to (`LastNightRegisteredAsync`).
- **The Export page's counts** come from each owner's count query: People's (`CountPeopleAsync`), GameNights'
  (`CountNightsAsync` and `CountSeriesAsync`) and Selection's (`CountNightsOfferedAsync`, for the nights the file
  holds). Library says which of those games are on BGG. No file is built to show them. The file itself (`GET
  /api/admin/export/club.json`) comes with its own counts in the `Export-Counts` header, which `export_club_data` gives
  beside the file's text.

### The page frame

The page frame is the header, menus and theme around every page. `GET /api/me/club` (`IClubApi.GetMyClubAsync`, a
`MyClubView`) gives the club as the caller sees it, with one sign-in check:

| Field | Gives | For |
| --- | --- | --- |
| `clubName`, `theme` | The club's name and theme | Anyone |
| `name` | Their "Your name" | Anyone signed in |
| `clubLink` | The club's current link | A member with an account |

`App` asks for it once and hands it to the layout and to Home, which are drawn in the same request. Stats takes the
club's name and the viewer's from it too.

### Home's own content

`GET /api/home` (`IClubApi.GetHomeAsync`, a `HomeView`) gives exactly what Home shows, with one sign-in check, in one
part for each kind of caller. An organiser or system admin who is a member gets the member part as well, and the API
leaves out each part the caller's role doesn't allow.

| Who | Part | What it gives |
| --- | --- | --- |
| A visitor who is not signed in | `welcome` (`WelcomeView`) | The welcome text with its facts |
| A member | `forMember` (`MemberHomeView`) | Who they are (`personId`); how many nights are open (`nightsWithOpenPhase`); the current night, whether or not they are coming (`currentNight`); the last night (`lastNight`); their BGG username (`bggUsername`) |
| An organiser | `forOrganiser` (`OrganiserHomeView`) | How many have picked for the current night (`picked`, left out when there is none), how many members there are (`memberCount`) and how many are new (`newcomerCount`) |
| A system admin | `forSystemAdmin` (`SystemAdminHomeView`) | Whether email is on (`emailOn`), how many system admins there are (`systemAdminCount`) and the backup schedule (`backupSchedule`, a `BackupScheduleView`) |

- **`lastNight`** (`LastNightView`) gives the last night's `date` and its number of tables, `publishedTableCount`, from
  `IGameNightQueries.GetLastNightAsync` and `ISeatingQueries.CountPublishedTablesAsync`.
- **`newcomerCount`** is counted by the rule the Members page uses (`IManagePlacementRules.GetNewcomersAsync`).
- **The welcome text** is read only for someone not signed in. Someone signed in who is not a member gets the page's own
  text and no club data.

`currentNight` (`HomeCurrentNightView`) gives:

| When | Fields |
| --- | --- |
| Always | The night's `gameNightId` and `date`; how many are coming (`registered`); its attendee limit (`capacity`); its `phases` (each a `PhaseView`); its tables out by time (`tablesOutBy`); whether tables are published (`tablesPublished`); the caller's own table (`table`, a `HomeTableView`: `tableNo`, `gameName`) |
| While voting is open | How many games the caller has ranked (`pickCount`), how many they can rank (`maxRanks`) and whether they said any game (`anyGame`) |
| While the host call is open | How many games they are bringing (`nominationCount`) |

An open phase with no closing time in `phases` stays open until an organiser closes it, and Home says so.

**How many calls.** A Home page is 2 API calls in all, or 1 for someone signed in who is not a member ([how pages
load](../architecture.md#how-pages-load)). For a member with no account, whose browser remembers a club link, Home first
asks whether that link is current (`GetMyNameAsync`). If it is, they go straight to the club and Home's own content is
not asked for; if it is not, Home makes 3 calls.

**Tools.** The parity list names `GetHomeAsync` with `get_welcome_content` for the visitor's part. It exempts the
member, organiser and system admin parts, and the page frame, from a tool: the assistant has each of these facts from
its own tool, and the theme is only how the web pages look.

### Who acts, in the audit trail

- **Through the club link,** the host call passes Selection [who acts and how](../selection/behaviour.md#audit).
- **The club import** nominates on the Import channel, as the system admin who ran it.
- **The sample and sheet seeds** nominate as the app (System), so every nomination is audited with its channel.

### Phases, modes and strategies by name

- **Composed screens and seeds never name a phase.** They find the one they need by its
  [purpose](../lexicon.md#selection) (`PhasePurpose.HostCall` or `PhasePurpose.Voting`), as the night's mode declares
  it. The screens use the purpose on each phase from `ISelectionQueries.GetPhasesAsync`; the seeds use the phase list
  (`GetPhaseListAsync`, then `ModePhase.WithPurpose`).
- **Only a mode names its phases.** Selection's Contracts keep the ids only to read events stored with a phase's number.
  Night control checks a phase name against the night's phase list from Selection.
- **Each phase the API and MCP give out carries its purpose,** when the night's mode names that phase, so the screens
  and the API client find a phase by purpose too. `list_strategies` gives each mode's phases with theirs.
- **A mode's own screens on shared pages** (Democracy's Sheet view and view line) are registered with their mode in
  `GameKnights.Web`'s `ScreenAssemblies.cs`. A shared page asks `ScreenAreas` for the area with the night's mode and
  gets the screen only on a night of that mode; it never compares a mode's name.
- **Two places name a mode.** `DemocracyNightScreen` is Democracy's own screen, so it names Democracy, to refuse a night
  of another mode. `GameKnights.Host`'s `Program.cs` names the mode where it registers the mode and its screens.
- **The default strategy** in Club settings' "(default)" mark, and Build tables' strategy when none is adopted, are
  Seating's default (`ClubTableBuildingDefaults.Unset.TableBuilding`).

## Related

- Design history: [docs/archive/design.md](../../archive/design.md) (Information architecture; Navigation: layout C;
  Site map; Technology choices).
