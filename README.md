# GameKnights

> **If you are editing a design, you MUST read [the design canvas rules](docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

**Run your board game club's nights: sign-ups, game votes and fair seating, in minutes rather than an evening.**

GameKnights is a free, open-source web app for clubs that meet to play board games. Members sign up and vote
from one link with just their name. Hosts offer the games they'll bring. The organiser seats everyone, by hand or
from a draft built from the votes, publishes the tables, and everyone is told where they're sitting.

It was built first for South Side Board Games in Glasgow, about 50 people a week. Any club can run its own copy.

![The home page: the next game night, and each member's pages](docs/images/home.jpg)

## Why

Most clubs run their nights from a shared spreadsheet. Members type their name to sign up, hosts add their games,
everyone votes, and then someone spends Thursday evening seating 50 people by hand from vote columns and comments.

GameKnights keeps what works about the spreadsheet: anyone can take part from one link, with no account. It takes
away the hard part. The aim is that everyone gets a seat at a game they chose, and the organiser spends minutes on
it, not an evening.

## Is it right for your club?

**A good fit if:**

- your club meets regularly and people pick which game to play when they arrive, or before;
- hosts bring games and run tables, and you want people to say what they'd like to play;
- seating people fairly takes too long, or the same people keep missing out;
- you'd rather own your data and your site than sign up to someone else's service.

**Not a fit yet if:**

- you want a hosted service: each club runs its own copy, on Azure, and pays for its own hosting (a small App
  Service plan);
- you need one site for several clubs: each copy serves one club;
- you need ticketing, paid memberships or payments.

## What you get

- **One link, no account.** Members sign up, vote and host from the club link with just their name, as easily as
  on the spreadsheet. An account adds extras, but is never needed to take part.
- **Seating in minutes.** The organiser builds tables by hand or from a draft (Borda or STV), sees every game's
  votes, adjusts anything and publishes. The organiser always has the final say.
- **Fair, clear rules, not AI.** Fixed rules decide who plays where: keep two people apart, keep newcomers off
  heavy games, seat people who need a teach with a host who's willing to teach.
- **Your club's way.** Choose how hosts are found, how games are offered, how people vote and how tables are
  built, in settings, without code. See [extension points](docs/extension-points.md).
- **The club's game library.** Game details from BoardGameGeek, and a library built from members' BGG collections.
- **Messages at every step.** Email and web push, plus ready-to-paste WhatsApp reminders.
- **Still your sheet.** A Democracy night can be laid out like the club's sign-up sheet (Sheet view) or as the Night
  page, as each member prefers. A full night keeps a Reserves List, and while games are being offered or picked the first
  reserve gets the next place that frees up.
- **History and stats.** Every past night with its tables, and a yearly summary for the club and each member.
- **Use it from an AI assistant.** Members with an account can register, vote and find their table through
  GameKnights' MCP server.
- **No lock-in.** Export any night as CSV or a printable list and run it on paper, export the whole club, and
  restore from automatic backups.
- **Your club's look.** Your colours, fonts and logo on every page and the sign-in page.

## How a night works

1. **Host selection**: who hosts (for example, volunteers).
2. **Game offering**: which games are put up (for example, each host offers up to 3).
3. **Participant choice**: players say what they want to play. Nothing is counted yet.
4. **Table building**: the organiser decides which games run and who sits where, seating everyone by hand or
   starting from a draft that a strategy such as Borda or STV builds from the votes. They adjust it, publish, and
   everyone is told their table.

Each stage has interchangeable strategies, so a club can run its nights its own way. A night keeps the table building
strategy and policies it opened with, so changing the club's defaults never changes a night already open.

**A game night**: who's coming and the games each person picked, in order.

![A game night: 43 people coming, each with their three picks](docs/images/night-votes.jpg)

**Building tables**: the same night drafted two ways, by points (Borda) and by runoff (STV). The organiser checks
the draft, moves anyone, and publishes. See [choosing an autobuilder](docs/guides/choosing-an-autobuilder.md) for
how they differ.

<details open>
<summary><b>Points (Borda)</b>: 13 tables, 40 of 43 seated, 19 first choices</summary>

![Build tables with a Borda draft](docs/images/table-builder-borda.jpg)

</details>

<details>
<summary><b>Runoff (STV)</b>: 12 tables, 40 of 43 seated, 20 first choices</summary>

![Build tables with an STV draft](docs/images/table-builder-stv.jpg)

</details>

**Stats**: what the club has played, offered and voted for, and each member's own nights.

![The club's stats: nights, plays, most played and most wanted games](docs/images/stats.jpg)

The screenshots use the generic Neutral theme and made-up people.

## Principles

GameKnights follows the [principles in its constitution](.specify/memory/constitution.md#core-principles), led by:
no harder than a spreadsheet; fixed rules, not AI, decide who plays and where; organisers always have the final
say; keep personal data small; name the code after the club's work.

## Get started

- **Run your club on it**: the [self-hosting guide](docs/guides/self-hosting.md) takes you from an Azure
  subscription to your first night. Bringing your history from a spreadsheet:
  [club import](tools/club-import/README.md).
- **Learn to use it**: guides for [members](docs/guides/members.md), [hosts](docs/guides/hosts.md) and
  [organisers](docs/guides/organisers.md).
- **Work on the code**: [developing GameKnights](docs/development.md) to run it locally, then
  [src/README.md](src/README.md) for how the code is laid out.

## Documentation

Read it all as a website at **[mrhinsh.github.io/GameKnights](https://mrhinsh.github.io/GameKnights/)**, including every
[design board](https://mrhinsh.github.io/GameKnights/design-canvas/) open in your browser.

| Read | For |
| --- | --- |
| [Guides](docs/guides/README.md) | Using GameKnights: members, hosts, organisers, and clubs hosting their own copy |
| [Extension points](docs/extension-points.md) | Every way a club can configure its nights, and where each lives in the code |
| [Specs](docs/specs/README.md) | How the built product works, system by system |
| [Environment setup](docs/environment-setup.md) | The full detail behind self-hosting |
| [Developing](docs/development.md) | Running locally, test data, test sites and versions |
| [Design canvas](docs/design-canvas/README.md) | The approved design every screen is built to ([browse the boards](https://mrhinsh.github.io/GameKnights/design-canvas/)) |
| [Archive](docs/archive/README.md) | The first slice's spec, plan, tasks and decisions, kept for history |

## How it's built

A .NET 10 app: Blazor screens, an ASP.NET Core API, an MCP server for AI assistants and background workers, in one
deployable. The code is a modular monolith split into modules named after the club's work: People, Membership,
Library, GameNights, Selection, Seating, Notifications and Stats. Each deployment serves one club, with its own
database.

## Status and contributing

GameKnights runs South Side Board Games' nights. What's built is described in [docs/specs](docs/specs/README.md).
What's next is in [Feature issues](https://github.com/MrHinsh/GameKnights/issues?q=type%3AFeature), with
[Bugs](https://github.com/MrHinsh/GameKnights/issues?q=type%3ABug) and
[Product Backlog Items](https://github.com/MrHinsh/GameKnights/issues?q=type%3A%22Product%20Backlog%20Item%22)
for what is built but wrong or still to finish.

Every change is a backlog item that moves through the workflow in `.specify/memory/workflow.json`. No screen is
built until its design is approved, and nothing merges until its tests pass and it has been checked on phone and
desktop. A new strategy for any extension point is welcome by pull request. See
[CONTRIBUTING.md](CONTRIBUTING.md) to get started.

## Licence

GameKnights is released under the [MIT licence](LICENSE).
