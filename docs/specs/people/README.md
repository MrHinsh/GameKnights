# people

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/People/` ([README](../../../src/People/README.md)).

## What it owns

- One record for each person, with or without an account. [Name-only members](../lexicon.md#people-and-roles) are people
  too.
- Each person's name, profile (BGG and Board Game Arena usernames), sign-in identities and notifications email.
- The merge of a name-only record into an account, by an organiser or once by the member, and the undo of it.
- How each person's Democracy nights are presented.
- App feedback.

A person has no profile privacy settings, can't delete their account or see another member's profile, and isn't asked to
confirm a replacement notifications email.

## Screens

| Page or area | Where | Who |
| --- | --- | --- |
| My account | `/me` (in the Web host) | Members with an account |
| AI assistant | `/me/ai-assistant` (in the Web host) | Members with an account; anyone else goes straight to Sign in |
| Claim my name | A card over the Night page (a sheet on a phone) | Members with an account, once |

People has no `.Razor` project of its own; its operations are in screens composed in the API.

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| See who I am signed in as | me read | `who_am_i` |
| See and change my account | account read and save | `get_my_account`, `set_my_account` |
| Set, change or clear my notifications email | `PUT /api/me/notifications-email` | `set_notifications_email` |
| Say which name is me, or that I'm new | `GET /api/me/claim-name?q=`, `POST /api/me/claim-name` (both take the optional `link`, the club link) | `claim_name` (also takes `link`) |
| Organiser: see and dismiss name claims | `GET /api/members/claims`, `DELETE /api/members/{id}/claim-notice` | `list_name_claims`, `dismiss_name_claim` |
| Organiser: undo a member's claim or an organiser's merge, naming the one to undo (`nameOnlyId`, required, as on the merge and on `ClaimNoticeView`); the answer is only that it is done (`204`) | `POST /api/members/{id}/undo-merge` (`{id}` is the account) | `undo_member_merge` |
| Choose how Democracy nights are presented to me | `PUT /api/me/night-presentation` | `set_my_night_presentation` |
| Give app feedback when choosing the whole-night presentation again | `POST /api/app-feedback` | `give_app_feedback` |
| System admin: read the app feedback | `GET /api/app-feedback` (optional `from` and `to`) | `list_app_feedback` |

`from` and `to` are dates, both included, in the club's local time as in the audit trail. Anyone but a system admin is
refused the app feedback with 403 `not-system-admin`.

### What the queries give

The API host answers these two, because each also needs Membership's facts:

- **`GET /api/n/{link}/my-name`** (`GetMyNameAsync`, a `MyNameView`) says whether a club link is current and gives the
  viewer's own name, never anyone else's. An old link is refused with `link-invalid`. It takes `you`, the person's id,
  and answers `person` (their id, name and whether they have an account), empty unless the caller is that person, signed
  in or by the name this browser remembers.
- **`GET /api/me/night-presentation`** (`GetMyNightPresentationAsync`) gives how Democracy nights are presented to the
  caller (`nightPresentation`), the club's choice when they have none. Someone neither signed in nor known by name is
  refused with `sign-in-or-name-required`. An assistant reads the choice with `get_my_account`.

For other systems and the hosts:

- **The sign-in check** finds a person by their sign-in (`GetBySignInAsync`), and by their id only when that finds
  nobody.
- **`CountPeopleAsync`** counts accounts and name-only members.
- **Merged names.** `GetMergedNamesWithUndoAsync` (`IPeopleQueries`), for the members list, gives each merged name as a
  `MergedNameWithUndo`: the name-only member (`NameOnly`) and their name (`DisplayName`), the account (`Into`), whether
  the member claimed it (`Claimed`), and whether it can be undone (`CanUndo`), found in the database in the same read.
  `GetMergedNamesAsync`, for the import, gives each merged name and its account.
- **Emails** are read for many people at once: sign-in emails with `GetEmailsAsync`, notifications emails with
  `GetNotificationsEmailsAsync`.

## Behaviour

### Identity and sign-in

- **A person with an account is known by [their sign-in identity](../rules.md#privacy-and-visibility),** never by email.
  A sign-in whose email matches another account makes its own account; joining them is a merge.
- **How people sign in:** Auth0 (Google, Microsoft or an emailed one-time code; no passwords), or the development
  sign-in locally and in tests. [One address](../hosts/README.md#sign-in) leads to whichever is configured.
- **Names are [unique in the club](../rules.md#taking-part).**

### My account

- **It holds** the sign-in, shown read-only; the person's name, BGG username and Board Game Arena username; the
  notifications email; the view Democracy nights open in; My want to play; and links to Notifications and AI assistant.
- **One save bar saves every section together.** A section that is refused, and anything not saved yet, stays as an
  unsaved change.
- **The notifications email** is [where the club's emails go](../rules.md#privacy-and-visibility). It starts as the
  email from sign-in, and the member can change or clear it. With none, My account says they get no emails. A typed
  address is format-checked and stored as entered. A change is audited without the address.

### Claim my name

For a member with an account; anyone else is refused before any name is read.

- **When it asks.** The first time someone not yet linked to a name-only record opens a night, they are asked "Are you
  one of these people?" or "None of these, I'm new".
- **What it shows.** Before typing, up to 5 names closest to their sign-in name; while typing, up to 8 matches; never
  the whole list.
- **Picking a name** is confirmed first, and merges that record into their account.
- **Organisers** get a line on Organise and an email, and can undo it.

### Merge and undo

- **Clashes.** The account's entries win a clash, with two exceptions: a sign-up wins over a withdrawal or a place on
  the waiting list, and the later of two OK or Not for me marks on one game wins. Each system keeps [merge
  records](../lexicon.md#code) of what it moved and what lost a clash; nothing is deleted for good.
- **What can be undone.** A member's own claim and an organiser's merge, each merged name on its own and in any order.
  The other names stay merged. Undoing a claimed name also clears the claim.
- **An undo reverses only its own merge:**
  - What the name brought goes back to it: from the account, if the account still has it, or from the merge record, if
    it lost a clash in this merge or a later one.
  - What the name's entry won over goes back to the account, unless the account has one of its own since or the name
    that brought it has been undone.
  - A name's BGG collection always comes back, because the account's follows its own BGG username, which stays as it is.
  - What the account or an organiser has done since stays, and so does everything from another name still merged.
- **Refusals.** A merge made before 10 December 2026 can't be undone, because no system has a record of what it moved
  (`merge-record-missing`), and a name that isn't merged into that account is refused (`not-merged`). `no-claim` is for
  dismissing a claim.
- **How.** `UndoMerge` (`IUndoMerge.UndoAsync(nameOnly, account, organiser)`) undoes one name, however it was merged,
  and raises `PeopleMergeUndone` (`From`, the name; `To`, the account; `Actor`; `Channel`), as `PeopleMerged` does for a
  merge. Each system handles it and puts back its own part.
- **Whether it can be undone** is whether People has its own merge record of the person. The upgrade step
  `FillPeopleMergeRecords` adds the missing one for each merge made on or after that date, from the `PeopleMerged`
  events in People's own outbox. The event doesn't say whether the account took the name's night presentation, so
  undoing one of these leaves the account's presentation as it is.

What a merge moves on a night is in [game-nights](../game-nights/behaviour.md#undoing-a-merge),
[selection](../selection/behaviour.md#a-hosts-games-by-number) and [seating](../seating/behaviour.md#a-nights-policies).

### Night presentation

People keeps each known person's choice, `whole-night` or `guided`. [Which view
opens](../selection/behaviour.md#which-view-opens) is in Selection.

### App feedback

- **Who can give it.** Anyone the app knows, signed in or a name-only member by the attendee cookie, can say how the app
  could be better.
- **What is kept:** the question, the moment it was asked (in the system's own words, never a page's name), the answer
  (at most 1000 characters), whether they're happy to be contacted, who and when. Empty text with no tick keeps nothing.
- **Who reads it.** Only system admins, newest first.
- **How long it lasts.** It goes with the club export, moves with a merge, is deleted with the person, and is deleted
  365 days after it was given.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Sign-in | Auth0; Development (local and tests only) | `src/People/SignIn/` |

## Related

- Rules: [Taking part, Roles, Privacy and visibility](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Members, roles and privacy).
