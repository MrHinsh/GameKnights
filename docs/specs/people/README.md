# people

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/People/` ([README](../../../src/People/README.md)).

## What it owns

One record per person, with or without an account: their name, profile (BGG and Board Game Arena usernames),
sign-in identities and a separate notifications email. Name-only members, who take part through the club link, are
people too. It also owns the merge of a name-only record into an account, by an organiser or once by the member,
and the undo of that, how each person's Democracy nights are presented, and app feedback.

Not here: profile privacy settings, deleting an account, confirming a replacement notifications email, and members
seeing each other's profiles.

## Behaviour

- **Identity.** A person with an account is known by their sign-in identity (provider and subject), never by
  email. A sign-in whose email matches another account makes its own account; joining them is a merge.
- **Sign-in.** One address, `/sign-in`, goes on to the configured sign-in strategy: Auth0 (Google, Microsoft or an
  emailed one-time code; no passwords), or the development sign-in locally and in tests.
- **My account** (`/me`): the sign-in shown read-only; the person's name, BGG username and Board Game Arena
  username; the notifications email; the view Democracy nights open in; My want to play; and links to Notifications and AI assistant.
  One save bar saves every section together; a section that is refused, and anything not saved yet, stays as an unsaved change.
- **Notifications email.** Where the club's emails go. It defaults to the email from sign-in; the member can
  change or clear it. With none, they get no emails and My account says so. A typed address is format-checked and
  stored as entered. A change is audited without the address.
- **Names are unique in the club.** A name someone already uses is refused, with a prompt to add an initial or a
  nickname.
- **Claim my name.** For a member with an account; anyone else is refused before
  any name is read. The first time one not yet linked to a name-only record opens a night, they
  are asked "Are you one of these people?" or "None of these, I'm new". Before typing they see up to 5 names
  closest to their sign-in name; typing shows up to 8 matches; never the whole list. A pick is confirmed first and
  merges that record into their account. Organisers get a line on Organise and an email, and can undo it.
- **Night presentation.** How Democracy nights are presented to each person: `whole-night` (Sheet view on the
  screens) or `guided` (the Night page), kept for a known person; without one the club's applies.
- **App feedback.** Anyone the app knows (signed in, or a name-only member through the club-link cookie) can say how the
  app could be better: the question, the moment it was asked (in the system's own words, never a page's name), the answer (at most 1000 characters), whether they're happy
  to be contacted, who and when. Empty text with no tick keeps nothing. Only system admins read it, newest first. It
  goes with the club export, moves with a merge, is deleted with the person and is purged 365 days after it was
  given.
- **Import.** A club data file adds name-only members for names nobody has (matched ignoring case) and BGG
  usernames for members who have none.

### Merge and undo

- **Clashes.** The account's entries win a clash, with two exceptions: a sign-up wins over a withdrawal or a place on the
  waiting list, and the later of two OK or Not for me marks on one game wins. Each system keeps
  [merge records](../lexicon.md#code) of what it moved and what lost a clash; nothing is deleted for good.
- **What can be undone.** A member's own claim and an organiser's merge, each merged name on its own and in any order. The
  other names stay merged. Undoing a claimed name also clears the claim.
- **An undo reverses only its own merge:**
  - What the name brought goes back to it: from the account, if the account still has it, or from the merge record, if it
    lost a clash in this merge or a later one.
  - What the name's entry won over goes back to the account, unless the account has one of its own since or the name that
    brought it has been undone.
  - A name's BGG collection always comes back, because the account's follows its own BGG username, which stays as it is.
  - What the account or an organiser has done since stays, and so does everything from another name still merged.
- **Refusals.** A merge made before the app kept what a merge moves can't be undone (`merge-record-missing`), and a name that
  isn't merged into that account is refused (`not-merged`). `no-claim` is for dismissing a claim.
- **How.** `UndoMerge` (`IUndoMerge.UndoAsync(nameOnly, account, organiser)`) undoes one name, however it was merged, and raises `PeopleMergeUndone` (`From`, the name;
  `To`, the account; `Actor`; `Channel`), as `PeopleMerged` does for a merge. Each system handles it and puts back its own
  part.
- **Whether it can be undone** is whether People has its own merge record of the person. The upgrade step
  `FillPeopleMergeRecords` adds one for each merge made since the other systems began keeping them (10 December 2026;
  People began on 22 December), from the `PeopleMerged` events in its outbox. The event doesn't say whether the account
  took the name's night presentation, so undoing one of these leaves the account's presentation as it is.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| My account | `/me` (in the Web host) | Signed-in members |
| AI assistant | `/me/ai-assistant` (in the Web host) | Signed-in members; anyone else goes straight to Sign in |
| Claim my name | A card over the Night page (a bottom sheet on a phone) | Members with an account, once |

People has no `.Razor` project of its own; its operations are in screens composed in the API.

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| See who I am signed in as | me read | `who_am_i` |
| See and change my account | account read and save | `get_my_account`, `set_my_account` |
| Set, change or clear my notifications email | `PUT /api/me/notifications-email` | `set_notifications_email` |
| Say which name is me, or that I'm new | `GET /api/me/claim-name?q=`, `POST /api/me/claim-name` (both take the optional `link`, the club link) | `claim_name` (also takes `link`) |
| Organiser: see and dismiss name claims | `GET /api/members/claims`, `DELETE /api/members/{id}/claim-notice` | `list_name_claims`, `dismiss_name_claim` |
| Organiser: undo a member's claim or an organiser's merge, naming the one to undo (`nameOnlyId`, required, as on the merge and on `ClaimNoticeView`); the answer is only that it is done (`204`) | `POST /api/members/{id}/undo-merge` | `undo_member_merge` |
| Choose how Democracy nights are presented to me | `PUT /api/me/night-presentation` | `set_my_night_presentation` |
| Give app feedback when choosing the whole-night presentation again | `POST /api/app-feedback` | `give_app_feedback` |
| System admin: read the app feedback | `GET /api/app-feedback`, with optional `from` and `to` dates, both included, in the club's local time as in the audit trail (403 `not-system-admin` for anyone else) | `list_app_feedback` |

The API host answers the first two operations below, because each also needs Membership's facts:

- `GET /api/n/{link}/my-name` (`GetMyNameAsync`, a `MyNameView`) says whether a club link is current and gives the viewer's
  own name, never anyone else's; an old link is refused with `link-invalid`. It takes `you`, the person's id, and answers
  `person` (their id, name and whether they have an account), empty unless the caller is that person, signed in or by the
  name this browser remembers.
- `GET /api/me/night-presentation` (`GetMyNightPresentationAsync`) gives how Democracy nights are presented to the caller
  (`nightPresentation`), the club's choice when they have none; someone neither signed in nor known by name is refused with
  `sign-in-or-name-required`. An assistant reads the choice with `get_my_account`.
- The sign-in check finds a person by their sign-in (`GetBySignInAsync`), and by their id only when that finds nobody.
  `CountPeopleAsync` counts accounts and name-only members. Sign-in emails (`GetEmailsAsync`) and notifications emails
  (`GetNotificationsEmailsAsync`) are read for many people at once.
- `GetMergedNamesWithUndoAsync` (`IPeopleQueries`), for the members list, gives each merged name as a `MergedNameWithUndo`:
  the name-only member (`NameOnly`) and their name (`DisplayName`), the account (`Into`), whether the member claimed it
  (`Claimed`), and whether it can be undone (`CanUndo`), found in the database in the same read. `GetMergedNamesAsync`, for
  the import, gives each merged name and its account.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Sign-in | Auth0; Development (local and tests only) | `src/People/SignIn/` |

## Related

- Rules: [Taking part, Roles, Privacy and visibility](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Members, roles and privacy).
