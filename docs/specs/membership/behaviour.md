# membership: behaviour

What the system does. Role, audit and data-safety rules are in [rules.md](../rules.md).

## The club link

- One link for the club, `/n/{link}`, the same until an organiser resets it. Using it is the only way to become a member: no
  sign-in is needed. Someone signed in who uses it becomes a member at once, and so does someone who signs in on a
  browser that remembers it. "Sign in instead" (`/join/{link}`) makes them a member with an account.
- Organisers see and copy it on Members and on Club settings.
- "Reset link" asks for confirmation. The old link, and every browser that remembered it, stop working. The answer is the new
  link only (`ClubLinkView`), which Members and Club settings show without reading the members, and `ClubLinkReset` is
  published.

## Members

- The organiser's list of members with accounts and name-only members.
- Add a name-only member; merge a name-only member into an account; undo a merge, whether a member's own claim or
  an organiser's. The button names the person ("Undo merge of Eve"), with one for each name merged into the account that can be undone (`canUndo`). A merge with no record of what moved can't be undone, so it has no button. It asks first, and says that what came with the name comes back and anything changed since stays as it is.
- Members opens on search, with Accounts and Name-only as tabs on a phone and side by side on a desktop, chips that filter
  (New, and Matches for a name-only member who matches an account) and paging. A name-only member matches an account with the same full name, or the same first name and surname
  initial; Membership decides it, and the API and MCP tool return it. On a phone the page opens on Name-only. Each list shows 25 on a phone and 50 on a
  desktop, then "Show more".
- Make a member with an account an organiser, or step an organiser down, themself included. Each asks first, naming the person.
- Mark someone new or not new.
- The person whose role another organiser changed gets an email saying so, unless they turned it off. Nobody is
  told about a change they made themselves.
- There is no way for an organiser to open a member's settings.

## Club settings

The club's defaults for new nights, on `/organiser/club`. Nights already open keep what they opened with.

- Venue, usual weekday, start and end time (the weekday and start time are optional and only starting values for a
  new series or one-off night).
- An optional table limit and an optional attendee limit; none by default.
- The [phase schedule](../rules.md#phases), required, with up to three reminders before voting closes.
- The selection mode, the table building strategy Build tables opens with, and the points per rank. These, the phase
  schedule and the newcomer nights are held by Selection, Seating and GameNights; Club settings checks every
  value before writing any, writes each owner, then keeps Membership's copy up to date, except the phase schedule's, which nothing
  writes.
- Each selection mode in the club defaults answer carries its phases in order, each with its id and
  purpose (`modePhases`: `kind`, `purpose`).
- How many first nights someone counts as new (default 3).
- The club night presentation (`nightPresentation`, `whole-night` or `guided`; the page says Default view) and whether
  the view switch shows (`offerNightPresentationChoice`); carried by `set_club_defaults`.
- Which placement rules are on and their order.
- Home's text, links, cost and map link.
- The club's name. Nothing about the club is set at deploy: the first organiser enters it in the app.

## Home

- The public page at `/`. A visitor who is not signed in sees the club's own text and links, and only "Next night: <date>",
  with no link and no other nights. A member sees tiles for the current night, their picks, table and account;
  organisers and system admins see theirs too, all in one call (`GET /api/home`).
- Organisers write the text in markdown. The text before the first `## ` heading is the opening line; each `## `
  heading is a card. The first card is how to join, with the first link as its button; a card headed "About" also
  shows the usual night, times and venue. "Find us" lists the links.
- A link must be `https:`, `http:` or `mailto:`. The map link must be `https:` or `http:`.
- Everything typed is encoded, so no HTML gets through. Empty text shows the starting text.
- Signed-in system admins see a tile for each Admin page on Home.

## Audit trail

- `/organiser/audit`: who did what, when and how, newest first, in the compact list: 25 on a phone and 50 on a desktop,
  then "Show more". An entry keeps its channel (signed in, the club link, for someone else, an import, or the app) and its
  origin; the page shows how as Club link, AI assistant, The app, Website or, for a change on the schedule, Automatic.
- Filters: night, person (who did it or whom it was about), kind, and a date range in the club's local dates.
- `get_audit_log` and `GET /api/audit` also take the paging contract: `search` (words in who, when, the action or the change),
  `filter` (a kind), `page` and `pageSize` (25 or 50; left out, 50), with `total` in the answer and a page past the
  end giving the last.
- Changes to a night's waiting list (the Reserves List on the screens) are audited (`WaitingListChanged`): the page says after the person's name whether
  they joined it, left it, or were added or taken off by an organiser.
- Each change has one of five kinds, or none; one with none, such as a backup, publishing or an import, shows only under
  All, with a dash for its kind on a desktop and no Kind line on a phone. The kinds are the five of `AuditKind`, by
  [one rule](../rules.md#audit) in Membership (`AuditEntry`), and the pages show them in these words:

  | Kind | On screens | Changes |
  | --- | --- | --- |
  | `ClubLink` | Club link change | Every change made through the club link |
  | `ForSomeoneElse` | Done for someone else | Every other change made for someone else |
  | `PhaseChange` | Step change | A phase opened, closed, reopened or extended, by an organiser or on its time; on older entries, registration opened, closed or extended (`RegistrationWindowChanged`) |
  | `OrganiserOverride` | Organiser override | An organiser seating or unseating someone; a table or its players changed by hand; the games that run chosen by hand; an earlier build put back; a newcomer mark; a name an organiser merged into someone else's account; an undone merge |
  | `SettingsChange` | Settings change | The club's, email, backup schedule, policy and theme settings; the club link reset; a series; a night's settings: its details, phase schedule or table settings; a night moved, cancelled or put back; a person's account settings, whether they or an import set them |
  | None | | Every other change. Among them: a sign-up, a place on the waiting list, picks, offered games or a spare seat, when it is the person's own, the app's or an import's; a name merged into the account of the person who did it (a member's own claim, or an organiser's merge into their own account); a name-only member added; role and system admin changes; tables built, a proposal adopted or tables published; an import, an export, and a backup taken, restored, removed or not restored because it failed |

- **Kind and action.** An entry (`AuditEntryDto`, `AuditRowView`) gives its `kind` (or none) and its `action`, the exact change, such as `VotesChanged`.
  `kind` and `filter` take a kind (`AuditQuery`, `AuditFilter`), and two that disagree match nothing; one that is not one
  of the five is refused with `audit-kind-invalid` (`AuditScreen`, for the API and the tool alike). `action` takes the exact change. The answer lists the five kinds, not the actions recorded. The
  kind is stored with the entry, so it is filtered in the database, and it is not searched.
- Every undone merge is audited once, as `PeopleMergeUndone`; entries written before that keep `NameClaimUndone`.
- A phase opened or closed by the worker on its time is recorded with who "The schedule" and how "Automatic".
- Hosting is audited: nominations (`Nominated`, or `NominatedForMember` for an organiser acting for a member),
  preferred marks (`NominationPreferred`), changes and withdrawals, each with the channel it was made through.
- Every domain event is saved with where the change came from. Keep-apart details are restricted, and through the
  assistant are returned only when asked for with `expand`.

## Theme

`/admin/theme`: a system admin chooses the club's theme from those the app ships. Every theme passes WCAG AA
contrast, checked by a test. Each theme has an accent colour for text on the dark bar (`bar-accent`), used by the help block, the hero and links on the bar.

## System admins

- `/admin/people`: the system admins as cards, each with name, email and a "You" or "System admin" chip, Remove (off for the last one, with a note saying why), and Add a
  member with an account.
- A system admin is a flag on a membership. First run gives it to whoever ran it. A system admin may also be an
  organiser.
- Adding and removing each ask for confirmation naming the person ("Add <name> as system admin", "Remove <name> as system admin").
- Every change is audited.

## Import

- `/admin/import`: a warning, choose the file, check what will be imported (the file's nights, people
  and counts), then Import or Cancel. After importing, the page shows only the result, in place of the steps. The
  warning says to import only your own club's history, that the file holds people's names, that everyone in it is added to Members and that members can see who played.
- A dry run comes first. The import only adds: name-only members for names nobody has, BGG usernames for members
  who have none, games, the file's series and one-off nights, past nights as closed nights with their tables,
  nominations and ballots, and each active night in the file (`activeNights`) with name-only people's nominations,
  registrations and ballots. A file of an older version carries one such night, and is still read.
  A game the file uses without giving its details is looked up on BGG; when BGG doesn't give it, its tables and nominations
  are left out, with a warning.
- Accounts, roles, the club link and the club's settings stay as they are.
- A game takes its number in the file when that is free, else the lowest free one: an import never replaces a game. A ballot
  holding both any game and picks is reported among the warnings, on a dry run too, and left out. How heavy (`preferredComplexity`) that isn't Light, Medium or
  Heavy, or on a ballot that isn't any game, is reported the same way and dropped; the rest of the ballot is kept.
- App feedback in the file is not read.
- The file may be up to 20 MB. The same file twice adds nothing.
- Every addition is audited on the Import channel by the person who ran it. The import runs apart from the
  request; the last run's result can be read back. A second run asked for while one is going starts when that one ends,
  and each answers for its own file; the same run asked for again gets the one going.

## Export

`/admin/export`: says what the file holds and downloads one JSON file in the import file's shape, with a format
version and the time it was made, named `<club>-YYYY-MM-DD-HHmmssZ.json`. The counts shown equal the file's, and every open night is in it. It holds every active night with its nominations, registrations and picks. It holds every running series and leaves out ended ones, whether or not the system admin is an organiser. An ended series' night still to come is in the file as a one-off night. The
page says the file holds people's names, their email addresses and app feedback. It includes the app feedback people
gave and the club's two settings for how Democracy nights open (an import changes neither), and carries each nomination's number,
each choice in its own place and any game, with how heavy where they said so. The format is version 5. Each download is audited.
The file does not carry a night's waiting list, so a club moved by export and import loses who was waiting; a backup keeps it.

## Backups

- `/admin/backups`: the schedule (daily, or weekly on a day; kept for 1 to 365 days; the next backup), the backups
  newest first (when, how, size, Restore) and "Take a backup now". The schedule saves through the save bar.
- A new club starts weekly on Tuesday at 03:00 in the club's time zone, kept 30 days. The schedule is kept with
  the backups, so a restore does not change it.
- The backup worker checks every 15 minutes, takes the backup that is due and removes those past the kept period.
- **Restore** needs the club's name typed. It refuses someone who is not a system admin in the backup, pauses
  every save (writes answer 503 `restoring`), takes a backup first, restores, migrates and checks the data, and
  readies the data as a start-up would. Changes waiting in the backup are still delivered, but nobody is emailed or
  pushed a message twice: each handler that messages people is marked as having handled them. The report says
  how many were held back from people and how many will still be delivered. A failure puts the site back as it was.
  The run's progress can be read by its id.
- Each action is audited.
