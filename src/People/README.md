# People

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Everyone who takes part is a person to the app, with or without an account. People keeps one record per person, so a member who signs in a new way, or who first came by name only, is still the same person.

## What it owns

Person, profile (BGG and BGA usernames), provider/subject sign-in identities and separate notifications email. Email is not an account-matching key. Name-only members, who take part through the club link.

A person with an account is identified by their Auth0 identity (provider and subject), never by email; AI assistant (MCP) tokens carry no email. My account shows the sign-in read-only ("Signed in with Google as {name or email}"); it is never changed on the site. A separate notifications email, which the member sees and changes on My account (`PUT /api/me/notifications-email`, tool `set_notifications_email`), is where emails go; it defaults to the email from sign-in. With none, the member gets no emails, and My account says so. Existing accounts got their sign-in email as their notifications email by the `NotificationsEmail` migration. Notifications reads only this email, for one person (`IPeopleQueries.GetNotificationsEmailAsync`) or for many at once (`GetNotificationsEmailsAsync`). A typed address is format-checked and stored as entered, unconfirmed; a change is audited without the address (`NotificationsEmailChanged`).

A sign-in whose email matches another account makes its own account; joining them is the manual merge. On a test site only, a scenario's people can be linked to testers by verified email ([SignIn](SignIn/README.md)).

A name-only member is merged into an account by an organiser, or once by the member: the first time a signed-in member not yet linked to a name-only member opens a night they are asked "Are you one of these people?" (name-only members only, never an account) or "None of these, I'm new". A pick merges by the organiser merge's rules (the account's entries win; audited); organisers get a notice, and can undo it as they can their own merges. The step is a card over the night (a bottom sheet on a phone): "Type your name" with up to 8 matches, and before typing up to 5 names closest to the sign-in name (`ClaimNameMatching`), never the whole list; a pick is confirmed first. Operations `GET /api/me/claim-name?q=` and `POST /api/me/claim-name`, tool `claim_name`; the undo is "Undo merge" on the member's row in Members, `POST /api/members/{id}/undo-merge` and `undo_member_merge`, which name the merge to undo (`nameOnlyId`). It reverses only that merge, and anything changed since stays: each module keeps a merge record of what it moved and of the entries that lost a clash (nothing is deleted for good). Events `NameClaimed` and `PeopleMergeUndone` (audited); organisers get a line on Organise until dismissed and an email they can turn off. The Organise lines are `GET /api/members/claims` and `DELETE /api/members/{id}/claim-notice`, with the tools `list_name_claims` and `dismiss_name_claim`, so an assistant sees and clears the same notices.

App feedback: `AppFeedback` (Question, Moment, Answer, MayContact, PersonId, GivenAt), given by anyone the app knows (signed in, or a name-only member through the club-link cookie) through `POST /api/app-feedback` (204, no body) and `give_app_feedback`; empty text with no tick keeps nothing, and an answer is at most 1000 characters (`answer-too-long`). Only system administrators read it, newest first: `GET /api/app-feedback` and `list_app_feedback` (403 `not-system-admin` for anyone else), optionally `from` one date `to` another, both included, in the club's local time as in the audit trail (`dates-invalid` when the end is before the start). It goes with the club's data in the export, moves with a merge (`RepointMergedAppFeedback`) and back with its undo (`UndoMergedAppFeedback`, from the merge record of the rows moved), is deleted with the person (cascade) and is purged 365 days after it was given by the minute worker (`IPurgeAppFeedback`, one delete in the database, refused like any write while a backup is restored; `GivenAt` is kept as UTC ticks so SQLite compares it). The night presentation (`INightPresentations`; `GET /api/me/night-presentation` gives it, or the club's when they have none, and `PUT` sets it: 204, no body; `set_my_night_presentation`) is each person's own choice of `whole-night` (Sheet view) or `guided` (the Night page); `set_my_account` does not change it. A merge gives the account the name-only member's presentation only when it has none, and its merge record (People's own, `people_MergeRecord`) lets an undo take it back unless the account changed it since.

Projects: `GameKnights.People` (Domain/, Application/, Data/ and Api/), `GameKnights.People.Contracts` (requests, responses, events, queries and extension point interfaces).

The sign-in check finds a person through the index on their sign-in (`GetBySignInAsync`), and emails are read for many people at once ([people](../../docs/specs/people/README.md#api-and-mcp-tools)).

## Extension points

- [SignIn](SignIn/README.md): how someone proves who they are.

## Shared screens

None of its own. Its operations are in the screens composed in `GameKnights.Api`.

## AI assistant tools (MCP)

`GameKnights.People.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../docs/archive/001-first-slice/contracts/mcp-tools.md).

- `who_am_i`: your person id, name and role. (`GameKnights.People.Mcp`, `MeTools`)
- `give_app_feedback` (says whether it was kept) and `list_app_feedback` (system administrators): app feedback. (`AppFeedbackTools`)
