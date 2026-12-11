# Stats page research (GameKnights / SSBG)

Read: README, docs/design.md, specs/001-first-slice/spec.md and data-model.md, and the header and label
cells of private/club-import/raw/*.csv. No person's name is in this file.

## 1. What SSBG's sheet already tracks

| Tab (raw file) | What it keeps |
|---|---|
| Games played (games-2025) | Per game: play count, BGG id, year published, weight, type, play time, player count, designers |
| SSBG Stats (hosts-2025, hosts-2026) | Monday sessions; main games played and unique main games; expansions played and unique expansions (2026); unique attendees; unique hosts; average tables a night; average hours playing; top N most frequent hosts; top designers by unique games; top 3 games by play streak; most popular night (by tables in 2025, by attendees in 2026); newest game; most played publication year; longest game; first session and its attendance; first game played and its winner; this year against last year |
| Stat Data (seats-2026) | Game x person seat rows by date; plays with and without expansions; per host a count; per attendee: nights attended, cancellations, cancel %; per night: tables, attendees, cancellations, cancel % |
| Check (check) | Attendee name check (merge duplicates), game-to-BGG link check, and per-play questions (for example which expansions were used) |
| Sign-up, Vote Stats | Host nominations, top-3 votes, comments; points 3/2/1 and 0.5 (spec, confirmed 2026-12-09) |

The sheet keeps no scores and no winners, apart from the one "first game and winner" line. The design
already plans a yearly summary ("SSBG Wrapped") for release 4 with its stats "not decided".

## 2. What others offer

| Source | Stats | URL |
|---|---|---|
| BG Stats app | Recent play counts, top scores, head-to-head (who you play with and who wins more), score progress, graphs per game, play and player | https://www.bgstatsapp.com/ |
| BG Stats (store listing) | H-index; fives, dimes, quarters, centuries; win %; cost per play; play-time graphs; pie charts; shareable insight images. Paid extras: Challenges (10x10, H-index goals), Deep Stats (winning streaks, new-player and starting-player stats, stats for a chosen group of players, by player count) | https://apps.apple.com/us/app/id892542000 |
| BG Stats guild on BGG | Confirms H-index, fives/dimes/quarters/centuries, personal win % | https://boardgamegeek.com/guild/view/2246 |
| BGG guilds | Search found no built-in guild play stats: a guild page has members, forums, a collections link and a calendar. Group stats come from outside tools | https://boardgamegeek.com/guild/view/4017 |
| BGG logging wiki | BGG logs plays per user (date, players, scores, winner, new-to-game flag); lists outside tools: Friendless's Extended Stats, Geek Group app, Board Game Charts | https://boardgamegeek.com/wiki/page/logging |
| Board Record | Win % and score by role; imports from BGG, BG Stats, ScorePal | https://apps.apple.com/us/app/board-record/id1598527865 |
| Play-tracking write-up | Nickels, dimes, quarters as the common language for depth of play | https://opinionatedgamers.com/2019/06/28/10000-plays-and-counting/ |

Not confirmed by search: a "nemesis" stat by that name in any app (head-to-head is the nearest). The
gap all of them share: they are per person. None gives a club its nominations, votes, hosts or
whether people got the game they voted for. That is where GameKnights is different.

## 3. Recommended set

"Held?" is against data-model.md. Privacy: P = shows something about a named person to others.

### Club

| Stat | Shows | Needs | Held? | Value |
|---|---|---|---|---|
| Games played | Plays and unique games, this year and all time | Published tables | Yes | Martin's ask; replaces the sheet |
| Most played | Top games by tables run | Published tables | Yes | Martin's ask |
| Most nominated | Top games by nominations, and nominated-but-never-run | Nomination | Yes | Martin's ask; shows what hosts keep offering |
| Most wanted | Top games by vote points | Ballot, points settings | Yes | What members want, not what ran |
| Hidden gems | High points per offer, rarely or never run | Ballot, tables | Yes | Tells hosts what to bring next |
| Attendance trend | Attendees and tables per night; busiest night; average tables | Registration, tables | Partly (sign-ups, not check-ins) | Organiser planning |
| Cancellation rate | Withdrawals per night | Registration.Withdrawn | Yes | Organiser planning; club total only |
| Host leaderboard (P) | Most frequent hosts; unique hosts | Table.HostPersonId | Yes | Thanks the hosts; the sheet already publishes it |
| Teaching count (P) | Tables run as "Willing to teach", by host | Nomination.Teaching | Yes | Thanks the teachers |
| First plays | Games new to the club this year; newest game | Tables, history | Yes | Discovery |
| Weight trend | Average weight of games run, by month | Game.Weight | Yes | Is the club getting heavier? |
| Vote-versus-seated | Share seated at their 1st, 2nd, 3rd choice or none | Ballot, tables | Yes | The fairness number; no other tool has it |
| Play streak | Games run most weeks in a row | Tables | Yes | Sheet parity |
| Newcomer retention | Of first-timers, how many came back within 4 and 8 weeks | Registration, first night | Partly (sign-ups; name-only duplicates) | Organiser's health check; totals only |
| Top designers, publication year | Top designers by unique games | Designers, year | No (Game holds neither) | Sheet parity |
| Hours played, longest game | Hours at the table | Actual durations | No (only BGG playing time) | Sheet parity; an estimate at best |
| Expansions played | Count and unique | Nomination.Expansions | Partly (free text) | Sheet parity |

### Me

| Stat | Shows | Needs | Held? | Value |
|---|---|---|---|---|
| Nights attended and streak | Count, longest and current run of weeks | Registration | Partly (sign-ups) | The hook that brings people back |
| My games played | Count, unique, most played; fives and dimes; H-index | Seats | Yes | Martin's ask, for me |
| My nominations | Offered, run, hit rate | Nomination, tables | Yes | For hosts |
| Hosted and taught | Tables hosted; teaching tables | Table, Nomination.Teaching | Yes | Recognition |
| New to me | Games first played at the club, per year | Seats | Yes | Discovery |
| Got my pick | How often I was seated at my 1st, 2nd, 3rd choice | Ballot, seats | Yes | Fairness, seen by the person it is about |
| Most played with (P) | People I shared the most tables with; people I have never played with | Seats | Yes | Mixing; show to me only |
| My weight profile | Average weight I vote for against what I play | Ballot, Game.Weight | Yes | Taste |
| Wish list | Games I ranked and never got to play | Ballot, seats | Yes | Feeds my next vote |
| Wins, win %, nemesis (P) | Who beats me most | Winners per play | No | Fun, and contentious |
| Scores, personal best | Score per play | Scores | No | Only for those who care |

Privacy notes: anything ranking people (host leaderboard, teaching count) should show a top N and
never a bottom. Cancellations, retention and "missed their pick" stay as club totals, with names for
organisers only. "Most played with" is the member's own view. Keep-apart pairs must never be
inferable: no "never seated together" list visible to others. Name-only people have no sign-in, so
"my stats" through the club link is open to anyone with the link who picks that name.

## 4. Slice 1 or later

**From data already held (slice 1 entities):** games played, most played, most nominated, most
wanted, hidden gems, attendance and cancellation (by sign-up), host leaderboard, teaching count,
first plays, weight trend, vote-versus-seated, play streak, and all of Me except wins and scores.
All are reads over Nomination, Ballot, Registration and the Published tables, as the design says
club night history is.

**Needs something new:**

| Need | Unlocks | Planned? |
|---|---|---|
| Imported sheet history as past nights and tables | Anything before the app went live (2025 and 2026) | Import sits in System admin; whether it lands as Published tables is not stated |
| Check-in | True attendance, streaks, retention | Later (data-model: "until check-in is built") |
| Play records with corrections, second games | Who really played | Play history, release 3 |
| Winners and scores | Win %, nemesis, bests | Not planned anywhere |
| Designers, year, type on Game | Top designers, publication year | Not held; BGG gives them |
| Actual duration | Hours played, longest | Not planned |

## 5. Open questions for Martin

1. Does the Stats page come before Play history (release 3), reading the published tables as club
   night history does, or wait for it? And is it the same feature as the yearly summary (release 4)
   or a page of its own?
2. Does the sheet's 2025 and 2026 history get imported as past nights, so the page has two years on
   day one, or does it start from the app's first night?
3. Does the club want winners and scores recorded at all? The sheet keeps none, and it changes the
   feel of the club.
4. Which stats about named people may every member see (host leaderboard, teaching count), and
   which are for the person or the organisers only?
5. Must the page match the sheet's SSBG Stats line for line (designers, hours, expansions), or only
   the stats worth keeping?
