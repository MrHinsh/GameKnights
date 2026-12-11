# 03 Coverage matrix

Assessed means the screens were opened and inspected end to end, up to the point of saving. Partial means it was viewed but the final action wasn't taken. Blocked gives the reason.

Write actions were not performed: the brief forbids creating, changing or deleting production data and sending messages without Martin's OK. That is the main coverage limit.

The viewport columns are Desktop (2552 px), Tablet (768 px) and Phone (390 px).

| J | Status | Desktop | Tablet | Phone | Findings | Blocked / limit reason |
|---|---|---|---|---|---|---|
| J01 | Assessed (anonymous HTML) | ✓ | — | — | UX-0009 | Sign-in round trip not run (would sign Martin out) |
| J02 | Assessed | ✓ | — | — | UX-0008 | — |
| J03 | Partial | ✓ (text) | — | — | UX-0002, UX-0009 | Would create a member |
| J04 | Assessed (defect) | ✓ | ✓ | ✓ | UX-0003 | Picking a name would merge identities |
| J05 | Assessed | ✓ | ✓ | ✓ | UX-0014, UX-0001 | — |
| J06 | Partial | ✓ | — | ✓ (structure) | UX-0002, UX-0004, UX-0010 | Changing picks writes data; 60 s timing (SC-001) not measured |
| J07 | Blocked | — | — | — | — | Nominating writes data and signs up the host |
| J08 | Blocked | — | — | — | — | Writes data |
| J09 | Assessed | ✓ | — | ✓ | UX-0004, UX-0007 | — |
| J10 | Blocked | — | — | — | — | First run already done; /setup token not available |
| J11 | Partial | ✓ | — | — | — | Phase changes alter the live night |
| J12 | Partial | ✓ | ✓ | ✓ | UX-0005, UX-0006, UX-0001 | Running a strategy and publishing would notify members |
| J13 | Blocked | — | — | — | — | No published tables for the current night; route undecided in the spec |
| J14 | Assessed (2 active) | ✓ | — | — | — | The 0-active state couldn't be produced |
| J15 | Partial | ✓ | — | — | — | Save not pressed |
| J16 | Partial | ✓ | — | ✓ (structure) | UX-0011 | Merge, roles and link reset are writes |
| J17 | Withdrawn | — | — | — | — | NM-35 |
| J18 | Assessed | ✓ | — | — | — | — |
| J19 | Partial | ✓ | — | — | — | Saving the theme changes the live look |
| J20 | Partial | ✓ | — | — | — | Turning email on would send mail |
| J21 | Partial | ✓ | — | — | — | Importing writes data |
| J22 | Partial | ✓ | — | — | — | The export file wasn't downloaded (download needs OK) |
| J23 | Partial | ✓ | — | ✓ (structure) | — | Back up now and restore are writes |
| J24 | Partial | ✓ | — | — | — | Adding an admin is a write |
| J25 | Partial | ✓ | — | — | — | Switches are writes |
| J26 | Assessed | ✓ | — | — | — | Connecting an assistant not tried |
| J27 | Blocked | — | — | — | — | Needs a new sign-up |
| J28 | Blocked | — | — | — | — | Proxy edit is a write |
| J29 | Blocked | — | — | — | — | No published tables |
| J30 | Partial | ✓ | — | — | — | Saving a username is a write |
| J31 | Assessed | ✓ | — | ✓ (structure) | — | Not slice 1 |
| J32 | Assessed | ✓ | — | ✓ (structure) | — | Not slice 1 |

Totals: 10 assessed (1 of them with only anonymous HTML), 13 partial, 8 blocked, 1 withdrawn. Every journey has a status and a reason.

Not covered by role:
- a non-organiser signed-in account (design.md:871 notes a known gap, T229: organiser pages are only behind sign-in);
- a host who is not an organiser.

Neither was covered because no such test account is mapped.
