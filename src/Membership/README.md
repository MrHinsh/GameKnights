# Membership

## Why it exists

A club has members, organisers and its own look. Membership holds who belongs and who may do what, and records changes so organisers can see who did what.

## What it owns

The club's details, settings and look (name, theme); members and roles; invites; the audit trail.

Projects: `GameKnights.Membership` (Domain/, Application/, Data/ and Api/), `GameKnights.Membership.Contracts` (requests, responses, events, queries and slot interfaces), and `GameKnights.Membership.Razor` (screens).

## Slots

None yet.

## Shared screens

- Members (`/organiser/members`): the organiser's list of members, name-only members and the open link. An organiser makes a member with an account an organiser, or steps an organiser down, themself included; a name-only member can't be one until they have an account. The club never has no organiser, and once it has two it keeps at least two. Each change is in the audit trail and takes effect on the person's next request.
- The invite link (`/join/{invite}`): no sign-in needed. The person types or picks their name and joins as a name-only member, landing on the club's list of game nights; "Sign in instead" joins them with an account, which only protects their own entries. Without the link (or the attendee cookie), the home page only says to get the link from an organiser.
