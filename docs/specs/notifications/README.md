# notifications

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Notifications/` ([README](../../../src/Notifications/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- Messages.
- Each member's choices of which messages they get, and how: email, a browser notification or both.
- The browsers that receive messages, each belonging to one person at a time.
- The club's email setup.

It handles other systems' domain events and is called by none. It reads each night's times and reminders from Selection
(`ISelectionQueries`), and the club's reminder times, for the list of a person's messages, from GameNights
(`IGameNightQueries.GetClubPhaseScheduleAsync`).

The app sends no messages from organisers to the club, and none for day-of changes. The "closes soon" reminder times are
[set in Club settings](../game-nights/behaviour.md#phase-schedule).

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Notifications | `/me/notifications` (`/me/emails` and `/me/channels` redirect here) | Members, with an account or name-only |
| Email | `/admin/email` | System admins |

The organisers' [WhatsApp reminder](behaviour.md#whatsapp-reminder) is on Organise, composed in the API.

## API and MCP tools

| Moment | API | MCP tool |
| --- | --- | --- |
| Choose which notifications I get, by email and in the browser | `GET`, `PUT /api/me/notifications` | `get_my_emails`, `set_my_email`, `set_my_browser_notification` |
| See my browsers that receive messages | `GET /api/me/notifications/browsers` | `list_my_browsers` |
| Turn messages on or off in this browser | `POST`, `DELETE /api/me/notifications/browsers` | None: only a browser can do it |
| See the club's email setup | `GET /api/club/email` | `get_email_setup` |
| Set up the mail account; switch email on or off | `PUT /api/club/email` | `set_email_setup` |
| Send a test email | `POST /api/club/email/test` | `send_test_email` |
| Copy the WhatsApp reminder | `GET /api/game-nights/{id}/reminder/whatsapp` | Part of `get_organiser_dashboard` |

### Browsers and links

- **My browsers** (a `BrowserPushDto`; the API's is a `BrowserPushView`) gives the `publicKey` a browser needs to turn
  messages on, and `browsers`, a list of `BrowserDto`:
  - `kind` is `Desktop` or `Phone`, worked out by the API when the browser is turned on, and kept (`Kind` on
    `PushSubscription`). It is empty for a browser turned on before kinds were kept, until it is turned on again.
  - `isThisBrowser` is known by the endpoint the browser sends, so it is false for all when none is sent, as from
    `list_my_browsers`.
- **Whose they are.** Turning a browser on for someone else moves it to them. Who the caller of these operations and of
  `GET` and `PUT /api/me/notifications` is comes from the host through the port `IBrowserOwner` (in Notifications'
  Contracts, answered from `NightViewer`): the signed-in person, or the name-only member the current club link's cookie
  remembers. Nobody else is accepted. A name-only member is given, and can set, only browser choices.
- **`set_my_browser_notification`** is for account holders, as every tool is.
- **The links in messages,** and in the reminder Organise copies, come from the host through `IMessageLinks`, because
  the host knows the site's address and the club link. The host call's is `HostCallLinkAsync`.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Notification channels | Email, Web Push | `src/Notifications/Channels/` |

## Related

- Rules: [Phases, Privacy and visibility](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Notifications and scheduling).
