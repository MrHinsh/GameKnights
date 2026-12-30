# Lexicon

One word for each thing in the system, used by the API, the MCP tools, the code and these pages. A name already in the code
stays until it is renamed. A screen may show another word, set by the [design canvas](../design-canvas/README.md).

## People and roles

| Term | Meaning | Not |
| --- | --- | --- |
| Club | The one club a deployment serves | Group, tenant |
| Deployment | One running copy of the app, serving one club | Instance, platform |
| Member | A person who has used the club link, with an account or name-only | Attendee, user |
| Name-only member | A member without an account, known by name, who takes part through the club link | Anonymous user |
| Merged name | A name-only member who is now part of an account, because the member claimed the name or an organiser merged it (`mergedNames`). Undoing the merge makes them a name-only member again (`PeopleMergeUndone`) | |
| Matching account | The account that looks like the same person as a name-only member (`matchingAccount`) | |
| Visitor | Someone on Home who is not a member, signed in or not | Guest |
| Role | Member or organiser. Participant and host are facts about one game night, not roles. System admin is a flag beside the role | |
| Organiser | A member who runs the club. Needs an account | Operator, admin |
| System admin | A person who looks after the deployment: theme, email, import, export, backups, app feedback. A flag on a membership; may also be an organiser | Organiser |
| Participant | A member registered for a given game night | Attendee |
| Host | A member running a game on a given game night. Nominating a game makes a person a host | |
| Player | A participant seated at a table | |
| App feedback | What someone tells the people who build GameKnights about the app, not the club: the question, the moment it was asked, the answer and whether they may be contacted (`appFeedback`). Read only by system admins | Review, rating |
| Newcomer | A member flagged as new: automatically for their first game nights, or marked by an organiser. A hint for placement rules; it never blocks the person | |

## Nights

| Term | Meaning | Not |
| --- | --- | --- |
| Club link | The club's one shared link (`/n/{link}`), the same until an organiser resets it. Using it makes a person a member, who sees every upcoming night, signs up, hosts, picks games and sees the tables with no account | Open link, invite link |
| Game night | One dated occurrence, from a series or one-off | Event (a domain event in the code) |
| Current night | The next night that is not closed or cancelled, by date and then start time | |
| Active night | A night whose host call has opened and which has not yet happened or been cancelled. A club data file carries each with its nominations, registrations and ballots (`activeNights`) | |
| Game night series | A repeating pattern that game nights come from, with its own day, times and venue | Schedule |
| Registration | A member's place on a game night's list | RSVP, booking |
| Sign-up | Adding your name to a game night | Registration window |
| Attendee limit | An optional cap on registrations for a night. None by default. Screens say Participant limit | Capacity |
| Full | A night whose attendee limit is set and reached. A night with no limit is never full | Sold out |
| Waiting list | The people waiting for a place on a night, in the order they asked (`waitingList`). [Who gets a free place](rules.md#the-waiting-list). Screens say Reserves List, and call a person on it a reserve | Waitlist, standby |
| Must wait for a place | Said of a night that is full or has anyone on its waiting list: people join the list instead of signing up, and only an organiser can sign anyone up (`mustWaitForPlace`) | |
| Table limit | An optional cap on the number of games that run. It never caps the players at a table | Seat limit |

## Selection

| Term | Meaning | Not |
| --- | --- | --- |
| Selection mode | The recipe a night runs: one strategy for each stage. Democracy is the only one | Mode 1 |
| Night presentation | How a Democracy night is presented to a person: whole-night or guided (`nightPresentation`). Their own choice, else the club's. My account says "Democracy nights open in" | Layout, theme |
| Whole-night presentation | The whole of a Democracy night on one page: nominations, voting and tables, then useful links (`whole-night`). Screens say Sheet view | Spreadsheet view, grid |
| Guided presentation | A Democracy night on the Night page, one step at a time (`guided`). Screens say Night page | Classic view |
| Club night presentation | The club's night presentation, for anyone who hasn't chosen: `nightPresentation` in the club's defaults, and `clubNightPresentation` beside a person's own in their account. Screens say Default view | |
| Presentation choice | Whether the club lets people choose their night presentation (`offerNightPresentationChoice`). Club settings says "Show the view switch"; the choice itself is the view line at the top of a Democracy night | View toggle |
| Stage | One of the four choices a mode sets: host selection, game offering, participant choice, table building | Step |
| Step | One of the four parts every night runs, in every selection mode: host call, voting, table building and published tables. Screens say "Offering games", "Picking games", "Building tables" and "Tables out" | Stage |
| Phase | A timed part of selection: the host call, then voting. Table building is not a phase | Stage |
| Phase purpose | What a phase is for: the host call or voting, whatever id its selection mode gives it (`purpose`: `HostCall` or `Voting`) | |
| Phase schedule | When the host call opens, when voting opens and closes, and the tables out by time, counted back from the night. Voting opening closes the host call. The club's is GameNights'; one night's own times are Selection's (`phaseSchedule` on both) | |
| Tables out by | The time members are told tables will be published (`tablesOutBy`). If it passes unpublished, organisers get a reminder (`TablesOutByPassed`) | |
| Offered game | A game nominated for a night by one or more hosts | |
| Nomination | One game a host brings to a night, with its number (from 1). To nominate is to bring a game. Screens say offer | |
| Tutorial link | A web address for learning a nominated game, given by its host or by an organiser for them | |
| Preferred nomination | The one of a host's nominations they would rather run | |
| Ballot | A participant's choices for one night: ranked games and OK marks, or any game; plus "Not for me" marks | Vote score |
| OK | A mark on a ballot for a game the participant would play but didn't rank | |
| Not for me | A mark on a ballot for a game the participant doesn't want to be seated at | |
| Any game | A participant's choice to play any game, in place of ranked games and OK marks (`anyGame`). Screens say "Any Game (No Preference)". They can also say how heavy, light, medium or heavy, shown as "Any Game (Light)" | |
| Preferred complexity | How heavy a game a participant on any game would like: the weight band light or medium, or heavy, which takes in very heavy (`preferredComplexity`). A wish, not a limit | |
| Picks | What a participant sees their ballot called. On My picks a selection mode either fills places in order or lets the person choose each one (`picksFillInOrder`) | |

## Seating

| Term | Meaning | Not |
| --- | --- | --- |
| Table building | Deciding the games that run and seating everyone, as a draft the organiser adjusts and publishes | Allocating, scoring |
| Games that run | The offered games put on tables, decided at table building | Hosted games |
| Table | Seats for one game on a game night | Group |
| Seat | A place at a table, held by one player | Spot, slot |
| Spare seat | A seat nobody holds at a published table. Once an organiser opens them, people can take one themselves | |
| Draft | The tables as the organiser is working on them, unseen by members | |
| Published tables | The tables members see. A withdrawal frees the person's seat at once | |
| Previous seat | Where a person sat before the latest publish (`previousSeat`) | |
| Unseated | Coming, with no seat (`unseated`). Build tables says "Not seated"; the person's own message says "No table yet" | |
| Games not run | The offered games that got no table (`gamesNotRun`) | |
| First choices | How many people got the game they ranked first, in a draft, a proposal or a build (`firstChoices`) | |
| Checks | Build tables' list of problems and suggestions in the draft, each with its fix | |
| Build | One entry in Build tables' History: an auto build, a use of a method, a clear or a restore | |
| Points | Each offered game's score from the ballots and the points per rank. A view: it chooses no game | |
| Placement rule | A rule about where a person may or should sit, applied on top of any table building strategy. Hard (must not be broken) or soft (a preference). Shown to people as a Policy | Constraint |
| Policy | The name people see for a placement rule | |
| Keep-apart pair | Two people organisers have listed who are not seated at the same table | |
| Rule data | The keep-apart pairs and newcomers a kept draft was built with, stored with it so its analyses never change | |
| Table analysis | A read-only view beside a draft, such as Demand vs seats | |

## Games and history

| Term | Meaning | Not |
| --- | --- | --- |
| Game | A game the club knows, from BoardGameGeek (BGG) or added by a host as "Not on BGG" | |
| Game type | BGG's category for a game (Strategy, Family, Party and so on), or Unclassified | |
| Weight band | Light (a BGG weight above 0 and under 2), medium (2 to under 3), heavy (3 to under 4) or very heavy (4 or more). A game with no weight is not rated and in no band. Screens and filters say complexity | |
| Add-on | An expansion or accessory, as BGG lists it (`AddOn`). A search for a game leaves add-ons out | |
| Collection | The games members own and want to play, read from their BGG collections | Library |
| Want to play | A member's BGG want-to-play list | Wishlist |
| Past nights | The club-wide view of past game nights: each night's tables, games, hosts and players | Archive |
| Stats | Counts for the club and for each member, by year or all time | |

## Running the club

| Term | Meaning | Not |
| --- | --- | --- |
| Audit trail | Who did what, when and how, kept by Membership | Audit log |
| Audit kind | What sort of change an audit entry is: through the club link, done for someone else, an organiser's override, a phase change or a settings change (`AuditKind`). Some entries have none. The action is the exact change | |
| Channel | How a change was made: signed in, through the club link, for someone else, by an import, or by the app | Notification channel |
| Notification channel | A way messages reach a person: email or web push | Channel |
| Browser | One of a person's browsers that receives messages, shown by its kind: Desktop or Phone | Device |
| Origin | Where a change came from: a screen, the API, an AI assistant or the app | |
| Home | The first page: the club's own text and links for a visitor who is not signed in; how to join for one who is; for a member, tiles for the current night, their picks, table and account, and for organisers and system admins, theirs | |
| Page frame | The header, menus and theme around every page | |
| Theme | The club's colours, fonts and logo, chosen from the themes the app ships | Skin |
| Backup | A copy of the club's database, taken on a schedule or by a system admin | |
| Export | Writing the club's data to a club data file | Backup |
| Import | Adding what is missing from a club data file | Restore |
| Club data file | The JSON file an export writes and an import reads | |
| Assistant | An AI assistant a member connects to their account, using the MCP tools | |

## Screens

| Term | Meaning | Not |
| --- | --- | --- |
| Save bar | The one place a form saves from: hidden until something changes, then "n unsaved changes" with Cancel and Save, sticky at the bottom of the form; leaving with unsaved changes asks "Leave without saving?". One per page | Save button, footer |
| Compact list | A long list as search, filter chips, a count ("Showing 25 of 212"), one summary row per item and "Show more", 25 at a time on a phone and 50 on a desktop; search and filters run over every row on the server | Table, grid |
| Sheet | A panel that rises from the bottom on a phone (centred on a desktop) for filters, a row's actions, a person or a table's menu. Close or Escape dismisses it | Bottom sheet, modal, popup |
| Filter sheet | The sheet a phone's Filters button opens on a game list, with every filter the desktop chips have | Filter modal |
| Admin selector | On a phone the Admin side menu as one select labelled "Admin" of the same pages; choosing one opens it | Admin dropdown, Admin page selector |
| Paging contract | A list operation's optional `search`, `filter`, `page` and `pageSize` (25 or 50) with `total` in the answer; a page past the end gives the last. Each system's page says what its lists give when `pageSize` is left out | |

## Code

| Term | Meaning | Not |
| --- | --- | --- |
| Capability | A module named after the club's work, in `src/<Capability>/` | Service |
| Extension point | A place where the app takes one of several named strategies | Policy |
| Strategy | One named way of doing an extension point's job, chosen in settings and never by code. Build tables calls a table building strategy a method | Plugin, option |
| Journey moment | One thing a person does: an API operation, a page and an MCP tool | |
| Domain event | A fact one module publishes for others; "event" on its own means this | Message |
| Contracts | A module's requests, responses, events, queries and extension point interfaces, the only part others reference | |
| Upgrade step | A module's fill of values its older data lacks (`IUpgradeStep`), run at each start | Migration |
| Merge record | What one handler changed when a name was merged into an account, kept in its system's own data so that the merge can be undone (`MergeRecord`) | |
