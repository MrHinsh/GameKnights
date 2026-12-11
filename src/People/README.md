# People

## Why it exists

Everyone who takes part is a person to the app, with or without an account. People keeps one record per person, so a member who signs in a new way, or who first came by name only, is still the same person.

## What it owns

Person, profile (BGG and BGA usernames) and sign-in identities, merged by verified email. Name-only members, who take part through the club link.

Decided by Martin 2026-12-11, not built (FR-027b, T251): a person with an account is identified by their Auth0 identity (provider and subject), never by email; AI assistant (MCP) tokens carry no email. My account shows the sign-in read-only ("Signed in with Google as {name or email}"); it is never changed on the site. A separate notifications email, which the member sees and changes on My account (`PUT /api/me/notifications-email`, tool `set_notifications_email`), is where emails go; it defaults to the email from sign-in. With none, the member gets no emails. Open (plan NM-39): confirming a changed email by a link when SMTP is configured, and whether organisers see it.

A name-only member is merged into an account by an organiser, or, decided 2026-12-10 and not built (FR-006a, T234), once by the member: the first time a signed-in member not yet linked to a name-only member opens a night they are asked "Are you one of these people?" (name-only members only, never an account) or "None of these, I'm new" (decided 2026-12-11: a short card over the night page with a name search, 3 to 5 suggestions and a confirm on pick, never the full list; a member already linked never sees it). A pick merges by the organiser merge's rules (the account's entries win; audited); organisers get a notice and can undo it. Operation `POST /api/me/claim-name` and tool `claim_name`, names not confirmed; the undo's are not named.

Projects: `GameKnights.People` (Domain/, Application/, Data/ and Api/), `GameKnights.People.Contracts` (requests, responses, events, queries and extension point interfaces).

## Extension points

- [SignIn](SignIn/README.md): how someone proves who they are.

## Shared screens

None of its own yet. Its operations are in the screens composed in `GameKnights.Api`.

## AI assistant tools (MCP)

`GameKnights.People.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../specs/001-first-slice/contracts/mcp-tools.md).

- `who_am_i`: your person id, name and role. (`GameKnights.People.Mcp`, `MeTools`)
