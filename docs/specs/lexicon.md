# Lexicon

One word for each thing, used in the app, the code and these pages. Only words that name something built are
listed. The fuller glossary, with words for things not built, is in [docs/archive/design.md](../archive/design.md)
(Glossary).

## People and roles

| Term | Meaning | Not |
| --- | --- | --- |
| Club | The one club a deployment serves | Group, tenant |
| Deployment | One running copy of the app, serving one club | Instance, platform |
| Member | A person in the club, with an account or name-only | Attendee, user |
| Name-only member | A member without an account, known by name, who takes part through the club link | Anonymous user |
| Visitor | Someone on Home who is not a member | Guest |
| Role | Member or organiser. Participant and host are facts about one game night, not roles | |
| Organiser | A member who runs the club. Needs an account | Operator, admin |
| System admin | A person who looks after the deployment: theme, email, import, export, backups. A flag on a membership; may also be an organiser | Organiser |
| Participant | A member registered for a given game night | Attendee |
| Host | A member running a game on a given game night. Nominating a game makes a person a host | |
| Player | A participant seated at a table | |
| Feedback | What someone tells the people who build GameKnights about the app, not the club, with the question, where it was asked and whether they're happy to be contacted. Read by system admins; kept 365 days | Review, rating |
| Newcomer | A member flagged as new: automatically for their first game nights, or marked by an organiser. A hint for placement rules; it never blocks the person | |

## Nights

| Term | Meaning | Not |
| --- | --- | --- |
| Club link | The club's one shared link (`/n/{link}`), the same until an organiser resets it. Anyone with it sees every upcoming night, signs up, hosts, picks games and sees the tables with no account | Open link, invite link |
| Game night | One dated occurrence, from a series or one-off | Event (a domain event in the code) |
| Game night series | A repeating pattern that game nights come from, with its own day, times and venue | Schedule |
| Registration | A member's place on a game night's list | RSVP, booking |
| Sign-up | Adding your name to a game night. There is no registration phase | Registration window |
| Attendee limit | An optional cap on registrations for a night. None by default. Screens call the people coming Participants | Capacity |
| Full | A night whose attendee limit is set and reached. A night with no limit is never full | Sold out |
| Reserves List | A full night's list of people waiting for a place, in the order they joined. While voting is open the first gets the next place at once; after it closes they stay on the list | Waiting list, waitlist |
| Reserve | A person on a night's Reserves List | Standby |
| Table limit | An optional cap on the number of games that run. It never caps the players at a table | Seat limit |

## Selection

| Term | Meaning | Not |
| --- | --- | --- |
| Selection mode | The recipe a night runs: one strategy for each stage. Democracy is the one built | Mode 1 |
| Sheet view | A Democracy night laid out like the club's sign-up sheet (its Google Sheet): Nominations, Voting and Tables columns, then Useful links | Spreadsheet view, grid |
| Night page view | A Democracy night shown on the Night page, the other way to see it | Classic view |
| Democracy view | The view a person's Democracy nights open in: Sheet view or the Night page. Each person's own, else the club's Default view | Layout, theme |
| Default view | The club's Democracy view for anyone who hasn't chosen one, set on Club settings | |
| View line | "Democracy night · view  Sheet view \| Night page" at the top of a Democracy night, hidden when the club turns the view switch off | View toggle |
| Stage | One of the four choices a mode sets: host selection, game offering, participant choice, table building | Step |
| Step | One of the four parts every night runs, in every selection mode. Screen words map to system terms: "Offering games" = host call, "Picking games" = voting, "Building tables" = table building, "Tables out" = published tables | Stage |
| Phase | A timed part of selection: the host call, then voting. Table building is not a phase | Stage |
| Phase schedule | When each phase opens and closes, and the tables out by time, counted back from the night. Required: the club's (default: host call opens 13 days before at 09:00; voting opens 5 days before at 20:00; voting closes the day before at 20:00; tables out by 17:00 on the day), changeable for one night | |
| Tables out by | The time members are told tables will be published; if it passes unpublished, organisers get a reminder | |
| Offered game | A game on offer for a night, nominated by a host | |
| Nomination | A game a host offers to bring | |
| Preferred nomination | The one of a host's nominations they would rather run | |
| Ballot | A participant's picks for one night: ranked games, plus OK and "Not for me" marks. Voting only collects ballots | Vote score |
| Picks | What a participant sees their ballot called | |
| Teaching choice | How players learn a nominated game, set by its host: "Watch a video" (default), "Willing to teach" or "Must watch a video". A suggestion, never enforced | |
| Table teach | A host's switch for their own table that the teaching policies follow | |
| Teach answer | A voter's own answer for a game on their ballot: "Needs a teach", "Knows the game", or unanswered | |

## Seating

| Term | Meaning | Not |
| --- | --- | --- |
| Table building | Deciding the games that run and seating everyone, as a draft the organiser adjusts and publishes | Allocating, scoring |
| Games that run | The offered games put on tables, decided at table building | Hosted games |
| Table | Seats for one game on a game night | Group |
| Seat | A place at a table, held by one player | Spot, slot |
| Draft | The tables as the organiser is working on them, unseen by members | |
| Published tables | The tables members see. The organiser's later changes stay a draft until published again; a spare seat someone takes or leaves shows at once (#139) | |
| Build | One entry in Build tables' History: an auto build, a use of a method, a clear or a restore | |
| Points | Each offered game's score from the ballots and the points per rank. A view: it chooses no game | |
| Placement rule | A rule about where a person may or should sit, applied on top of any table building strategy. Hard (must not be broken) or soft (a preference). Shown to people as a Policy | Constraint |
| Policy | The name people see for a placement rule | |
| Keep-apart pair | Two people organisers have listed who are not seated at the same table | |
| Rule data | The keep-apart pairs and newcomers a kept draft was built with, stored with it (`SeatingSnapshot.RuleData`) so its analyses never change | |
| Table analysis | A read-only view beside a draft, such as Demand vs seats | |

## Games and history

| Term | Meaning | Not |
| --- | --- | --- |
| Game | A game the club knows, from BoardGameGeek (BGG) or added by a host as "Not on BGG" | |
| Game type | BGG's category for a game (Strategy, Family, Party and so on), or Unclassified | |
| Collection | The games members own and want to play, read from their BGG collections | Library |
| Want to play | A member's BGG want-to-play list | Wishlist |
| Past nights | The club-wide view of past game nights: each night's tables, games, hosts and players | Archive |
| Stats | Counts for the club and for each member, by year or all time | |

## Running the club

| Term | Meaning | Not |
| --- | --- | --- |
| Audit trail | Who did what, when and how, kept by Membership | Audit log |
| Origin | Where a change came from: signed in, the club link, for someone else, or the app | |
| Home | The public home page, with the club's own text and links | |
| Theme | The club's colours, fonts and logo, chosen from the themes the app ships | Skin |
| Backup | A copy of the club's database, taken on a schedule or by a system admin | |
| Export | One JSON file of the club's data, in the import file's shape | Backup |
| Import | Adding what is missing from a club data file. It never changes or removes anything | Restore |

## Screens

| Term | Meaning | Not |
| --- | --- | --- |
| Save bar | The one place a form saves from: hidden until something changes, then "n unsaved changes" with Cancel and Save, sticky at the bottom of the form; leaving with unsaved changes asks "Leave without saving?". One per page | Save button, footer |
| Compact list | A long list as search, filter chips, a count ("Showing 25 of 212"), one summary row per item and paging, 25 a page (50 on request); search and filters run over every row on the server | Table, grid |
| Sheet | A panel that rises from the bottom on a phone (centred on a desktop) for filters, a row's actions, a person or a table's menu. Close or Escape dismisses it | Bottom sheet, modal, popup |
| Filter sheet | The sheet a phone's Filters button opens on a game list, with every filter the desktop chips have | Filter modal |
| Admin selector | On a phone the Admin side menu as one select labelled "Admin" of the same pages; choosing one opens it | Admin dropdown, Admin page selector |
| Paging contract | A list operation's optional `search`, `filter`, `page` and `pageSize` (25 or 50) with `total` in the answer; a page past the end gives the last | |

## Code

| Term | Meaning | Not |
| --- | --- | --- |
| Capability | A module named after the club's work, in `src/<Capability>/` | Service |
| Extension point | A place where the app takes one of several named strategies | Policy |
| Strategy | One named way of doing an extension point's job, chosen in settings and never by code | Plugin, option |
| Journey moment | One thing a person does: an API operation, a page and an MCP tool | |
| Domain event | A fact one module publishes for others; "event" on its own means this | Message |
| Contracts | A module's requests, responses, events, queries and extension point interfaces, the only part others reference | |
| Upgrade step | A module's fill of values its older data lacks (`IUpgradeStep`), run once per start before seeding; it fills only empty values | Migration |
