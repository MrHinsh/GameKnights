# Pages

The one page hierarchy. Every page has one name, used everywhere: boards, specs, routes, menus, breadcrumbs,
tests and code. No other name or wording is used for a page. No page is added, renamed or moved without Martin's
approval of the change to this file.

| Page | Route | Parent | Who | Board |
|---|---|---|---|---|
| Home | `/` | — | Everyone (signed out it welcomes; signed in it is your home) | `game-nights/core/Welcome.dc.html`, `Home.dc.html` |
| Nights | `/n/{link}` | Home | Club members, and anyone not signed in who has the link | `game-nights/core/NightsList.dc.html` |
| Night page | `/n/{link}/nights/{nightId}` | Nights | Club members, and anyone not signed in who has the link | `game-nights/core/NightPage.html`, `selection/modes/democracy/SheetView.dc.html` |
| My picks | `/n/{link}/nights/{nightId}/picks/{personId}` | Night page | Club members, and anyone not signed in who has the link | `selection/participant-choice/ranked-choice/MyPicks.html` |
| Tables | `/n/{link}/nights/{nightId}/tables` | Night page, Past night (its back link returns to whichever opened it) | Club members, and anyone not signed in who has the link | `game-nights/core/Tables.dc.html` |
| Past nights | `/past-nights` | Home | Club members | `game-nights/core/PastNights.dc.html` |
| Past night | `/past-nights/{date}` | Past nights | Club members | `game-nights/core/PastNight.dc.html` |
| Collection | `/collection` | Home | Club members, and anyone not signed in who has the link | `library/core/Collection.dc.html` |
| Stats | `/stats` | Home | Club members | `stats/core/Stats.dc.html` |
| My account | `/me` | Home | Signed-in members | `hosts/core/MyAccount.dc.html` |
| Notifications | `/me/notifications` | My account | Signed-in members, and visitors who have given a name (name-only) | `notifications/core/Notifications.html` |
| AI assistant | `/me/ai-assistant` | My account | Signed-in members | `hosts/core/AiAssistant.dc.html` |
| Organise | `/organiser` | Home | Organisers | `game-nights/core/Organise.html` |
| Night control | `/organiser/nights` | Organise | Organisers | `game-nights/core/NightControl.dc.html` |
| New night | `/organiser/nights/new` | Night control, Series | Organisers | `game-nights/core/NewNight.dc.html` (Cancel returns to whichever page opened it) |
| Build tables | `/organiser/build-tables` | Organise | Organisers | `seating/core/BuildTables.dc.html` |
| Print the night | `/organiser/nights/{nightId}/print` | Night control | Organisers | none yet |
| Series | `/organiser/series` | Organise | Organisers | `game-nights/core/Series.dc.html` |
| Club settings | `/organiser/club` | Organise | Organisers | `game-nights/core/ClubSettings.dc.html` |
| Policies | `/organiser/policies` | Organise | Organisers | `seating/core/Policies.html` (one page, with the Club → Series → This night selector; Series and Night control open it at their scope) |
| Members | `/organiser/members` | Organise | Organisers | `membership/core/Members.dc.html` |
| Audit trail | `/organiser/audit` | Organise | Organisers | `membership/core/AuditTrail.dc.html` |
| Admin | none (menu group) | Home | System admins | A menu group, not a page: Theme, Email, Import, Export, Backups and System admins. The header "Admin" link opens Theme. `shared/OrganiserPhone.dc.html` (phone) |
| Theme | `/admin/theme` | Admin | System admins | `hosts/core/AdminTheme.dc.html` |
| Email | `/admin/email` | Admin | System admins | `notifications/core/AdminEmail.dc.html` |
| Import | `/admin/import` | Admin | System admins | `membership/core/AdminImport.dc.html` |
| Export | `/admin/export` | Admin | System admins | `membership/core/AdminExport.dc.html` |
| Backups | `/admin/backups` | Admin | System admins | `membership/core/AdminBackups.dc.html` |
| System admins | `/admin/people` | Admin | System admins | `membership/core/AdminSystemAdmins.html` |

Notice, Not found and Error (`/notice/{code}`, `/not-found`, `/error`) are system responses, not pages.

## Page parts

A page part is not a page. Page parts are where extensions plug in: each is filled by the extension the club,
series or night chooses for that slot.

| Page part | On | Slot | Board |
|---|---|---|---|
| Join name: the one name step everywhere, when you say you're coming, or join the reserves, with no name in this browser (Nights cards, Sheet view and Tables use it too) | Night page | none (core) | `game-nights/core/JoinName.dc.html` |
| Host games | Night page | Selection › Game offering (Host picks) | `selection/game-offering/host-picks/HostGames.html` |
| Your picks and the Pick, OK and Not for me marks | My picks | Selection › Participant choice (Ranked choice), Selection › Modes (Democracy) | `selection/participant-choice/ranked-choice/MyPicks.html` |
| Sheet view | Night page: the Night page on a Democracy night, laid out as the sign-up sheet | Selection › Modes (Democracy) | `selection/modes/democracy/SheetView.dc.html` |
| Table building | Build tables | Seating › Table building (By hand, Borda, STV) | — |
| Analyses | Build tables | Seating › Analyses (Demand vs seats, Forecast tables) | — |
| Placement rules | Policies | Seating › Placement rules | — |
| Channels | Notifications, Email | Notifications › Channels (Email, Web push) | — |
| Sign in | Home, My account | People › Sign in | — |

Shared parts used on many pages, with no slot: navigation, footer, save bar, compact list, filter sheet, loading.
