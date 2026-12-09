# Notifications

## Why it exists

Members need to be told when to act and where they sit, without checking the app. Notifications sends each message through the channels each member chose.

## What it owns

Messages and each member's channel choices.

Projects: `GameKnights.Notifications` (Domain/, Application/, Data/ and Api/), `GameKnights.Notifications.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Notifications.Razor` (screens).

## Extension points

- [Channels](Channels/README.md): how a message reaches a member.

## Shared screens

- Your emails (`/me/channels`): a member chooses which emails they get.
