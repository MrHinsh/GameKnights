# notifications

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Notifications/` ([README](../../../src/Notifications/README.md)). Behaviour:
[behaviour.md](behaviour.md).

## What it owns today

Messages, each account holder's choices of which messages they get and how (email, browser notification or both),
browser push subscriptions, and the club's email setup. It handles other systems' domain events and is called by
none. It reads the club's phase schedule from GameNights (`IGameNightQueries.GetClubPhaseScheduleAsync`, #117), not
from Membership.

Not here: the "closes soon" reminder times (with #137, not built yet: set in Club settings), organiser messages to the
club, and messages for day-of changes (Feature issues #13 and #14).

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Notifications | `/me/notifications` (`/me/emails` and `/me/channels` redirect here) | Signed-in members; with #137, not built yet, name-only participants too |
| Email | `/admin/email` | System admins |

The organisers' ready-to-paste WhatsApp reminder is on Organise, composed in the API.

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| Choose which notifications I get, by email and in the browser | my channel operations | `get_my_emails`, `set_my_email`, `set_my_browser_notification` |
| Turn browser notifications on or off in this browser | browser subscription operations | none (only a browser can subscribe) |
| See the club's email setup | `GET /api/club/email` | `get_email_setup` |
| Set up the mail account; switch email on or off | `PUT /api/club/email` | `set_email_setup` |
| Send a test email | `POST /api/club/email/test` | `send_test_email` |
| Copy the WhatsApp reminder | `GET /api/game-nights/{id}/reminder/whatsapp` | part of `get_organiser_dashboard` |

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Notification channels | Email, Web Push | `src/Notifications/Channels/` |

## Related

- Rules: [Phases, Privacy and visibility](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Notifications and scheduling).
