# notifications: behaviour

What the system does. When phases open and close, and what is announced, is in [rules.md](../rules.md#phases).

## Messages

| Message | To | Sent when |
| --- | --- | --- |
| Offering opens | Members | The host call opens |
| Picking opens | Members | Voting opens |
| Picking closes soon (first, second, third) | Members | A reminder set on the night's voting close falls due |
| You have a place | The person | They get a place on a night they were waiting for |
| Tables published | Everyone at a table | The organiser publishes for the first time |
| No table yet | The person | Publishing leaves them coming without a seat, or the spare seats open to them |
| Your seat changed | The person | A later publish seats them, or changes their table or their table's game |
| Night moved | Those coming | An organiser moves a night |
| Night cancelled | Those coming | An organiser cancels a night |
| Your role changed | The person | Another organiser makes them an organiser or steps them down |
| Tables not out yet | Organisers | The night's tables out by time passes and tables are not published |
| A member claimed a name | Organisers, except the member who claimed it | A member says which name on the list is theirs |

- **The phase messages** (offering opens, picking opens and the three "picking closes soon" reminders) are worded by the
  stage strategy that runs the phase, and sent for the night's strategies. Notifications keeps no phase list. The other
  messages are its own.
- **Every message about a night links to that night.** The host call's opens its Night page with hosting open.
- **You have a place** is kind `PlaceOnNight`, from `WaitingListChanged` with the reason `GotPlace`. Its link opens the
  Night page (`?view=guided`), where the person can withdraw.
- **No table yet** is kind `NoTableYet`, to the people in `NewlyUnseated` on Seating's `TablesPublished` ([who they
  are](../rules.md#table-rules-every-draft-keeps)). Someone a later publish leaves without the seat they had gets it,
  and not Your seat changed. It says an organiser is sorting it out, and that they will hear when they have a table. It
  also tells a person it is their turn to choose a [spare seat](../seating/behaviour.md#spare-seats) first, and goes to
  anyone still without a seat when the spare seats open to everyone.
- **Tables not out yet** is kind `TablesNotOutYet`, from Selection's `TablesOutByPassed`. It is not sent if Seating says
  the night's tables are published by then.
- **Your role changed.** Nobody is told about a change they made themselves.
- **A member claimed a name.** The email says: "If that's wrong, press "Undo merge of Ellis" on their row in Members.
  Ellis gets back what came with the name, and anything changed since stays as it is.", with the claimed name in place
  of Ellis.

## Notification channels and choices

### Email and browser

- **Email** goes only to the member's [notifications email](../rules.md#privacy-and-visibility).
- **Browser notifications** use Web Push. "Enable notifications" on the Notifications page subscribes that browser.
- **A name-only member** has browser notifications only. They can turn them on for each message, in each browser, after
  choosing their name through the club link. They have a row for every member message except Your role changed.
- **Signing out, or "Forget me on this device",** ends this browser's messages. The page unsubscribes the browser
  (`push.js`) and calls `DELETE /api/me/notifications/browsers` with its endpoint while the caller is still known, then
  goes on, even if that call fails. An unsubscribed browser gets nothing, and Notifications removes it when the push
  service next answers that it is gone.
- **Resetting the club link** ends browser notifications for every name-only member.
- **When a name is merged into an account,** its browsers go to the account, and go back if the merge is undone.

### The Notifications page

- **Each message has its own row,** where the member chooses email, a browser notification or both. Email is on for
  every message by default, and any can be turned off. Browser notifications are off until chosen.
- **The order.** The phase messages come first, in the order the strategies declare, then Notifications' own, in the
  order of the table above.
- **Organisers' messages** (Tables not out yet and A member claimed a name) come last, and have rows only for
  organisers.
- **"Your enabled browsers"** lists the person's browsers by kind ("Desktop · enabled"). The page turns off only the one
  in use.
- **The "closes soon" reminders** are their own rows, and only the reminders set in Club settings have one. One is
  "Picking closes soon"; two or three are numbered, "Picking closes soon · 1st reminder" being the earliest. Each says
  how long before the close, in days when it is two or more whole days, otherwise in hours or minutes.
- **Help.** You have a place says "When you're on the Reserves List and a place comes free." No table yet says "When
  tables are out and you have no table, and when you can choose a spare seat."
- **Only the member changes their own choices.** The page says "Only you can change these".
- **With no notifications email** the page says "No notifications email" and "Ticked emails aren't sent until you set
  one. Browser notifications still work.", with a link to My account. A name-only member gets a link to sign in instead.
- **It saves through the shared save bar,** which lists what changed; Cancel puts the saved values back.

`GET` and `PUT /api/me/notifications`, and the tools, give each row `kind`, `label`, `on`, `browser`, `when` and `help`,
in the page's order. `when` and `help` come from the message's owner, and the page shows them as given.

## Email

A system admin enters the club's own mail account on `/admin/email`: server, port, from address, user name and password.
They then switch email on and send themself a test.

- **Email is off until this is done,** and nobody gets any until then.
- **The password** is stored encrypted, never shown again and never in the deployment's configuration. A blank password
  keeps the one saved. It is never sent through an assistant.
- **Each change is in the audit trail,** without the password.
- **It saves through the shared save bar,** as Notifications does.

## WhatsApp reminder

Organise gives organisers a ready-made reminder to paste into WhatsApp: the night, the club link and the next deadline.
The app sends nothing to WhatsApp itself.

## Sending

Messages are queued when a domain event arrives, and sent by the message worker through each person's notification
channels. Every handler here that tells people is marked `IMessagesPeople`, so [a restore never sends a message
again](../architecture.md#data).
