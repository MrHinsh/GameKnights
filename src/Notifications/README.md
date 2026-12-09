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

## AI assistant tools (MCP)

`GameKnights.Notifications.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../specs/001-first-slice/contracts/mcp-tools.md).

- `get_my_emails`, `set_my_email`: which club emails you get. (`EmailTools`)
