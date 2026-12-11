# 02 Journey inventory

Source: specs/001-first-slice/tasks.md:802-835 (J01–J32). Pages and boards are from plan.md §5.

Personas used:
- **First-time anonymous visitor**: has the club link, no name yet.
- **Returning name-only member**.
- **Signed-in member**: experienced.
- **Host**.
- **Organiser**.
- **System admin**.

Signed in as MrHinsh (organiser and system admin), I covered the experienced views of member, organiser and admin. Anonymous views were captured by requesting pages without cookies.

| J | Journey | Actor | Pages | Writes data? |
|---|---|---|---|---|
| J01 | Welcome page and sign in | Visitor | / | No |
| J02 | Club link opens the night or the list | Club-link member | /n/{link} | No |
| J03 | Join the club with a name | Club-link member | night | Yes |
| J04 | Claim a name-only identity | Signed-in member | night | Yes |
| J05 | Signed-in member reaches the night | Signed-in member | /, /n | No |
| J06 | Sign up and pick 1st/2nd/3rd | Member | night, picks | Yes |
| J07 | Host nominates games from BGG | Host | night | Yes |
| J08 | Add a game that isn't on BGG | Host | night | Yes |
| J09 | See who's coming and the games | Member | night | No |
| J10 | First-run organiser setup | Organiser | /setup, /organiser/club | Yes |
| J11 | Series, nights and phases | Organiser | /organiser/nights | Yes |
| J12 | Build and publish tables | Organiser | /organiser/build-tables | Yes |
| J13 | Find your table | Member | night, tables | No (needs published tables) |
| J14 | Nights list with 0 or 2+ active | Anyone | /n/{link} | No |
| J15 | Policies | Organiser | /organiser/placement-rules | Yes |
| J16 | Members: merge, roles, link reset | Organiser | /organiser/members | Yes |
| J17 | (withdrawn) | — | — | — |
| J18 | Audit trail | Organiser | /organiser/audit | No |
| J19 | Theme | System admin | /admin/theme | Yes |
| J20 | Email setup | System admin | /admin/email | Yes |
| J21 | Import | System admin | /admin/import | Yes |
| J22 | Export | System admin | /admin/export | Download |
| J23 | Backups and restore | System admin | /admin/backups | Yes |
| J24 | System admins | System admin | /admin/people | Yes |
| J25 | Notifications | Signed-in member | /me, /me/notifications | Yes |
| J26 | Use with an AI assistant | Signed-in member | /me/ai-assistant | No |
| J27 | Latecomer is seated | Latecomer, organiser | night, build tables | Yes |
| J28 | Organiser acts for a member | Organiser | build tables | Yes |
| J29 | Published tables view | Member | night | No (needs published tables) |
| J30 | BGG username | Signed-in member | /me | Yes |
| J31 | Past nights | Member | /past-nights | No (not slice 1) |
| J32 | Collection | Member | /collection | No (not slice 1) |
