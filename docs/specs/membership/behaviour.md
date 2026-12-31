# membership: behaviour

What the system does. Role, audit and data-safety rules are in [rules.md](../rules.md).

## The club link

[Using the club link](../rules.md#taking-part) makes a person a member. What it opens, and how a browser remembers it,
is in [game-nights](../game-nights/behaviour.md#the-club-link).

- **"Sign in instead"** (`/join/{link}`) makes them a member with an account.
- **Organisers see and copy it** on Members and on Club settings.
- **The link stays the same until an organiser resets it.** "Reset link" asks for confirmation. The old link, and every
  browser that remembered it, stop working. The answer is the new link only (`ClubLinkView`), which Members and Club
  settings show without reading the members, and `ClubLinkReset` is published.

## Members

The organisers' list of members with accounts and name-only members.

### The list

- **It opens on search,** with chips that filter (New, and Matches for a name-only member who matches an account).
- **Accounts and Name-only** are tabs on a phone, which opens on Name-only, and side by side on a desktop. Each is a
  [compact list](../lexicon.md#screens).
- **What matches an account.** A name-only member matches an account with the same full name, or the same first name and
  surname initial. Membership decides it, and the API and the MCP tool return it.

### What an organiser can do

- **Add a name-only member,** or merge one into an account.
- **Undo a merge,** whether a member's own claim or an organiser's. The button names the person ("Undo merge of Eve"),
  with one for each name merged into the account that can be undone (`canUndo`). It asks first, and says that what came
  with the name comes back and anything changed since stays as it is. A merge that [can't be
  undone](../people/README.md#merge-and-undo) has no button.
- **Make a member with an account an organiser, or step an organiser down,** themself included. Each asks first, naming
  the person. [Who can be one, and how many the club keeps](../rules.md#roles), are in the rules.
- **Mark someone new or not new** ([who is a newcomer](../rules.md#who-is-a-newcomer)).

## Club settings

The club's defaults for new nights, on `/organiser/club`. Nights already open [keep what they opened
with](../architecture.md#data).

- **Where and when:** the venue, usual weekday, and start and end time. The weekday and start time are optional, and
  only starting values for a new series or one-off night.
- **Limits:** an optional table limit and an optional attendee limit; none by default.
- **[The phase schedule](../rules.md#phases),** required, with up to three reminders before voting closes.
- **How nights run:** the selection mode, the table building strategy Build tables opens with, and the points per rank.
  The club defaults answer gives each selection mode's phases in order (`modePhases`, each with its `kind` and
  `purpose`).
- **[Newcomers](../rules.md#who-is-a-newcomer):** how many first nights someone counts as new.
- **How Democracy nights open:** the club night presentation (`nightPresentation`, `whole-night` or `guided`; the page
  says Default view) and whether the view switch shows (`offerNightPresentationChoice`). `set_club_defaults` carries
  both.
- **Policies:** which placement rules are on, and their order.
- **[Home](#home):** its text, links, cost and map link.
- **The club's name.** Nothing about the club is set at deploy: the first organiser enters it in the app.

## Home

The public page at `/`. What each kind of person sees comes in [one call](../hosts/README.md#homes-own-content).

- **A visitor who is not signed in** sees the club's own text and links, and only "Next night: <date>", with no link and
  no other nights.
- **A member** sees tiles for the current night, their picks, table and account. Organisers see theirs too, and system
  admins see a tile for each Admin page.

### The club's text

- **Organisers write it in markdown.** The text before the first `## ` heading is the opening line; each `## ` heading
  is a card.
- **The first card is how to join,** with the first link as its button. A card headed "About" also shows the usual
  night, times and venue. "Find us" lists the links.
- **A link** must be `https:`, `http:` or `mailto:`. The map link must be `https:` or `http:`.
- **Everything typed is encoded,** so no HTML gets through. Empty text shows the starting text.

## Audit trail

`/organiser/audit` shows who did what, when and how, newest first, as a compact list.

### The page

- **How.** An entry keeps its [channel](../rules.md#audit) and [origin](../lexicon.md#running-the-club). The page shows
  how as Club link, AI assistant, The app, Website or, for a change on the schedule, Automatic.
- **Filters:** night, person (who did it or whom it was about), kind, and a date range in the club's local dates.
- **The Reserves List.** For a change to a night's waiting list, the page says after the person's name whether they
  joined it, left it, or were added or taken off by an organiser.

### What is recorded

- **Hosting is audited:** nominations (`Nominated`, or `NominatedForMember` for an organiser acting for a member),
  preferred marks (`NominationPreferred`), changes and withdrawals, each with the channel it was made through.
- **Undone merges.** Each is audited once, as `PeopleMergeUndone`. Older entries have `NameClaimUndone`.
- **Where a change came from** is saved with every domain event.
- **Keep-apart details are restricted.** Through the assistant they are returned only when asked for with `expand`.

### Kinds of change

Each change has one of the five kinds of `AuditKind`, by [one rule](../rules.md#audit) in Membership (`AuditEntry`), or
none. One with none, such as a backup, publishing or an import, shows only under All, with a dash for its kind on a
desktop and no Kind line on a phone.

| Kind | On screens | Changes |
| --- | --- | --- |
| `ClubLink` | Club link change | Every change made through the club link |
| `ForSomeoneElse` | Done for someone else | Every other change made for someone else |
| `PhaseChange` | Step change | A phase opened, closed, reopened or extended, by an organiser or on its time; on older entries, registration opened, closed or extended (`RegistrationWindowChanged`) |
| `OrganiserOverride` | Organiser override | An organiser seating or unseating someone; a table or its players changed by hand; the games that run chosen by hand; an earlier build put back; a newcomer mark; a name an organiser merged into someone else's account; an undone merge |
| `SettingsChange` | Settings change | The club's, email, backup schedule, policy and theme settings; the club link reset; a series; a night's settings: its details, phase schedule or table settings; a night moved, cancelled or put back; a person's account settings, whether they or an import set them |
| None | | Every other change. Among them: a sign-up, a place on the waiting list, picks, offered games or a spare seat, when it is the person's own, the app's or an import's; a name merged into the account of the person who did it (a member's own claim, or an organiser's merge into their own account); a name-only member added; role and system admin changes; tables built, a proposal adopted or tables published; an import, an export, and a backup taken, restored, removed or not restored because it failed |

- **Kind and action.** An entry (`AuditEntryDto`, `AuditRowView`) gives its `kind` (or none) and its `action`, the exact
  change, such as `VotesChanged`. The kind is stored with the entry, so it is filtered in the database.
- **Asking for them** (`AuditQuery`, `AuditFilter`). `kind` and `filter` take a kind, and two that disagree match
  nothing. One that is not one of the five is refused with `audit-kind-invalid` (`AuditScreen`, for the API and the tool
  alike). `action` takes the exact change. The answer lists the five kinds, not the actions recorded.
- **`search`,** in `get_audit_log` and `GET /api/audit`, matches words in who, when, the action or the change. It
  doesn't search the kind.

## Theme

`/admin/theme`: a system admin chooses the club's theme from [those the app ships](../architecture.md#look-and-layout).
Each theme has an accent colour for text on the dark bar (`bar-accent`), used by the help block, the hero and links on
the bar.

## System admins

`/admin/people` shows the system admins as cards, each with name, sign-in email, a "You" or "System admin" chip, and
Remove. [Who can be one](../rules.md#roles) is in the rules.

- **Remove is off for the last one,** with a note saying why.
- **Add** takes a member with an account.
- **Adding and removing each ask first,** naming the person ("Add <name> as system admin", "Remove <name> as system
  admin").

## Import

`/admin/import` brings in a [club data file](../lexicon.md#running-the-club). [An import only
adds](../rules.md#data-safety).

### The page

- **The steps:** a warning, choose the file, check what will be imported (the file's nights, people and counts), then
  Import or Cancel. After importing, the page shows only the result, in place of the steps.
- **The warning** says to import only your own club's history, that the file holds people's names, that everyone in it
  is added to Members and that members can see who played.
- **The file may be up to 20 MB.**

### What it adds

- **People:** name-only members for names nobody has, and BGG usernames for members who have none. Names match ignoring
  case, spacing and accents.
- **Games** the club doesn't have, from the file's details. One the file uses without giving its details is looked up on
  BGG. When BGG doesn't give it, its tables and nominations are left out, with a warning.
- **Nights:** the file's series and one-off nights; past nights as closed nights, with their tables, nominations and
  ballots; and each [active night](../lexicon.md#nights) in the file (`activeNights`), with name-only people's
  nominations, registrations and ballots. A file of an older version carries one such night, and is still read.
- **Accounts, roles, the club link and the club's settings** stay as they are, and app feedback in the file is not read.

### Clashes and mistakes in the file

- **A game takes its number in the file** when that is free, else the lowest free one. An import never replaces a game.
- **A ballot holding both any game and picks** is reported among the warnings, on a dry run too, and left out.
- **How heavy** (`preferredComplexity`) that isn't Light, Medium or Heavy, or on a ballot that isn't any game, is
  reported the same way and dropped. The rest of the ballot is kept.

### Runs

- **The import runs apart from the request,** and each person can read back their own last run's result until the site
  restarts.
- **A second run asked for while one is going** starts when that one ends, and each answers for its own file. The same
  run asked for again gets the one going.
- **Every addition is audited** on the Import channel, by the person who ran it.

## Export

`/admin/export` says what the file holds, with counts equal to the file's, and downloads it. It warns that the file
holds people's names, the email addresses of those with an account, and app feedback. Each download is audited.

- **The file** is one JSON file in the import file's shape, with a format version and the time it was made, named
  `<club>-YYYY-MM-DD-HHmmssZ.json`.
- **Nights and series.** It holds every active night with its nominations, registrations and picks, and every running
  series, whether or not the system admin is an organiser. It leaves out ended series; an ended series' night still to
  come is in the file as a one-off night.
- **Choices.** It carries each nomination's number, each choice in its own place, and any game, with how heavy where
  they said so.
- **App feedback and settings.** It includes the app feedback people gave, and the club's two settings for how Democracy
  nights open.
- **What it leaves out:** a night's waiting list, cancelled past nights, and the nominations and picks of games not on
  BGG. A club moved by export and import loses them; a backup keeps them.
- **The format is version 5.** A file in an older format is read. One in a newer format than the site reads is refused
  with `file-format-unsupported`.

## Backups

`/admin/backups` shows the schedule, the backups and "Take a backup now".

- **The schedule** is daily, or weekly on a day, with backups kept for 1 to 365 days, and shows the next backup. It
  saves through the save bar. A new club starts weekly on Tuesday at 03:00 in the club's time zone, kept 30 days.
- **The schedule is kept with the backups,** so a restore does not change it.
- **The list** is newest first, each with when, how, size and Restore.
- **The backup worker** checks every 15 minutes, takes the backup that is due and removes [those past the kept
  period](../architecture.md#background-work).
- **Each action is audited.**

### Restore

[The rules](../rules.md#data-safety) say how a restore is confirmed and what it protects.

- **It refuses someone who is not a system admin in the backup.**
- **In order,** it pauses every save (writes answer 503 `restoring`), takes a backup, restores, migrates and checks the
  data, and readies the data as a start-up would.
- **Changes waiting in the backup** are [still delivered, and nobody is told twice](../architecture.md#data). The report
  says how many were held back from people and how many will still be delivered.
- **The run's progress** can be read by its id.
