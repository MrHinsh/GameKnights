# notifications: behaviour

What the system does today; anything marked "With #137, not built yet" or "With #139, not built yet" is approved and still to come.

## Messages

| Message | Sent when |
| --- | --- |
| Nominations open | The host call opens |
| Voting open | Voting opens |
| Voting closes soon (first, second, third) | A reminder set on voting's close falls due (the club's phase schedule is GameNights' own) |
| You have a place | Someone on the waiting list gets a place on a night (kind `PlaceOnNight`, from `WaitingListChanged` with the reason `GotPlace`, #113). Its link opens the Night page (`?view=guided`), where you can withdraw. Its help on Notifications: "When you're on the Reserves List and a place comes free." |
| Tables not out yet | With #137, not built yet. To organisers, when the night's tables out by time passes and tables are not published |
| Tables published | The organiser publishes for the first time |
| No table yet | With #137, not built yet. Publishing leaves a person coming without a seat: an organiser is sorting it out, and they will hear when they have a table. With #139 it also tells a person it is their turn to choose a spare seat first, and anyone still without a seat when the spare seats open to everyone. Its help on Notifications: "When tables are out and you have no table, and when you can choose a spare seat." |
| Your seat changed | A later publish seats a person, changes their table or their table's game, or leaves them without the seat they had |
| Night cancelled | An organiser cancels a night |
| Night moved | An organiser moves a night |
| Role changed | Another organiser makes someone an organiser or steps them down |
| Name claimed | To organisers, when a member says which name on the list is theirs. With #137, not built yet, the email says: "If that's wrong, press "Undo merge of Ellis" on their row in Members. Ellis gets back what came with the name, and anything changed since stays as it is.", with the claimed name in place of Ellis |

- The phase messages (nominations open, voting open, the three "closes soon" reminders) are worded by the stage
  strategy that runs the phase and sent for the night's strategies; Notifications keeps no phase list. The others
  are Notifications' own. The Notifications page lists the phase messages first, in the order the strategies
  declare, then Notifications' own.
- Nobody is told that a phase has closed, and a reopened phase is not announced again.
- Publishing closes a phase that is still open or hasn't opened yet: the "tables published" message is the one people get. With #137, not built
  yet: publishing closes no phase (voting has already closed).
- Nobody is told about a role change they made themselves.

## Channels and choices

- **Email** goes only to the member's notifications email, held by People. A member with none gets no emails.
- **Browser notifications** use Web Push. "Turn on notifications" on the Notifications page subscribes that
  browser. Today a subscription needs an account. With #137, not built yet: a name-only participant can turn on browser
  notifications too, for each message, in each browser, after choosing their name through the club link. They get no email.
- On `/me/notifications` a member chooses, for each message, email, a browser notification or both. Email is on
  for every message by default; browser notifications are off until chosen. The three "closes soon" reminders are
  their own rows. With #137, not built yet: only the reminders set in Club settings have a row. One is "Picking closes soon"; two or
  three are numbered, "Picking closes soon · 1st reminder" being the earliest. Each says how long before the close, in days when it is
  two or more whole days, otherwise in hours or minutes.
- **Any email can be turned off.** Every message in the table has its own row on the page. The rows for messages that
  go only to organisers (Name claimed; with #137, not built yet, Tables not out yet) show only to organisers.
- `GET`/`PUT /api/me/notifications` (and `get_my_emails`, `set_my_email`, `set_my_browser_notification`) give each
  row `kind`, `label`, `on`, `browser`, `when` and `help`, in the page's order; `when` and `help` come from the
  message's owner, and the page shows them as given. Since #114 the "closes soon" 2nd and 3rd reminders come 4th
  and 5th, after the 1st, instead of 9th and 10th.
- Only the member changes their own choices; the page says "Only you can change these".
- A member with no confirmed notifications email sees "No confirmed notification email" and a link to set or confirm it in My account.

## Email

- A system admin enters the club's own mail account on `/admin/email`: server, port, from address, user name and
  password, then switches email on and sends themself a test.
- Email is off until this is done, and nobody gets any until then.
- The password is stored encrypted, never shown again and never in the deployment's configuration. A blank
  password keeps the one saved. It is never sent through an assistant.
- Each change is in the audit trail, without the password.

## WhatsApp reminder

Organise gives organisers a ready-made reminder to paste into WhatsApp: the night, the club link and the next
deadline. The app sends nothing to WhatsApp itself.

## Sending

Messages are queued when a domain event arrives and sent by the message worker through each person's channels.
After a restore, events that were waiting in the backup are not turned into messages again: every handler here that
tells people is marked `IMessagesPeople`, and the restore records each as having handled them (#120). Other systems'
handlers of those events still run.

Email (/admin/email) and Notifications (/me/notifications) save through the shared save bar: it lists what changed, and Cancel puts the saved values back.
