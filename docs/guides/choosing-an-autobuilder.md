# Choosing an autobuilder

On **Organise** › **Build tables**, an organiser can seat everyone by hand, or have an autobuilder draft the
tables from the night's votes. GameKnights has two autobuilders: **Points (Borda)** and **Runoff (STV)**. Either way
the draft is only a preview: you check it, move anyone, then use it and publish. You always have the final say.

## In short

| | By hand | Points (Borda) | Runoff (STV) |
| --- | --- | --- | --- |
| What decides the games | You | Total points across everyone's picks | Each person's top choice, with runoffs |
| Favours | Whatever you judge best | Games that many people ranked fairly high | Getting each person their own first choice |
| Weak games | You decide | Run if their points are high enough | Dropped, and their voters move to their next choice |
| Ballots it works with | Any | Ranked picks, with OK marks | Ranked picks, with OK marks |
| Good for | Small nights, special nights | Nights where broad appeal matters most | Nights where you want the most people at their first choice |

By hand is the default. Nothing is drafted until you choose an autobuilder and click **Rebuild**.

## How Points (Borda) works

1. Every game gets points from the votes: 3 for a 1st choice, 2 for a 2nd, 1 for a 3rd and half a point for an OK mark, unless your
   club has changed them.
2. The games with the most points run, up to the night's table limit.
3. People are seated in rounds: everyone's 1st choice where there's room, then their 2nd, then their 3rd, then a game they marked OK.

A pick scores for the place it was given, so a 3rd choice on its own scores 1.

A game's points are fixed before anyone is seated. A game that many people put 2nd or 3rd can beat one that a few
people put 1st.

## People who will play any game

Someone can say they will play any game in place of picks. They add no points and no votes. Both autobuilders seat them after
everyone with picks: first to bring a game that is short of players up to its fewest, so it can run, then wherever there is a
seat. They are never put at a game they marked Not for me. They can also say light, medium or heavy, and then the seat they
get is at a game of that weight with room, or the closest, even when another game is short of players. If keeping to that
would leave someone on any game without a seat, some of them fill the short game instead, whatever its weight.

## How Runoff (STV) works

1. Each person's vote starts on their 1st choice.
2. The most-wanted games are filled first. When a game is full, the extra votes pass on to those voters' next
   choice.
3. When no game can fill, the weakest game is dropped, and its voters' votes move to their next choice.
4. An OK mark counts as an equal last choice: once all of a person's ranked games are out, their vote is split
   equally across their OK games still running.

The number on each table is its votes as the count stands at the end, which is why some have halves (22.5).
Build tables warns when players can rank only 3 or fewer games, as STV works best with more choices.

## The same night, both ways

These drafts are for one night with made-up people: Monday 21 December, 43 people coming, a limit of 14 tables.

| | Points (Borda) | Runoff (STV) |
| --- | --- | --- |
| Seated | 40 of 43 | 40 of 43 |
| Tables | 13 | 12 |
| Got their 1st choice | 19 | 20 |

![Build tables with a Borda draft: 13 tables, 40 of 43 seated, 19 first choices](../images/table-builder-borda.jpg)

![Build tables with an STV draft: 12 tables, 40 of 43 seated, 20 first choices](../images/table-builder-stv.jpg)

What changed between them:

- **Bella N.** picked Galactic Cruise 1st and Amun-Re 2nd. Borda filled Galactic Cruise in an earlier round, so she
  went to Amun-Re, her 2nd choice. STV seats her at Galactic Cruise, her 1st. That is STV's extra first choice.
- **Amun-Re** gets Priya Kemp, at her 3rd choice, in the seat Bella N. had under Borda.
- **Kieran Kemp** offered WunderWaffen, which neither draft runs: under Borda its supporters are seated at games with more points, so it can't reach its
  minimum of 2.
  STV seats him at Luthier, his 1st choice.
- **One fewer table.** STV runs 12 tables to Borda's 13, because it drops a game that can't fill and moves its
  voters on.
- **Small tables remain in both.** Planet Unknown has 2 players either way. Check small tables before you publish.

Both seat the same 40 people. Borda spreads people across more games with broad appeal; STV gets one more person to
their first choice with one fewer game.

## Which to choose

- **Pick Points (Borda)** when you'd rather run games most people are happy with, even if fewer get their top pick.
- **Pick Runoff (STV)** when getting people their own first choice matters most, and you're happy to run fewer
  games.
- **Stay By hand** for small nights, special nights, or when you know something the votes don't.

You can try both on the same night: build one, look, click **Undo**, build the other. Nothing is seen by members until
you publish, and using an autobuilder that isn't the night's default is noted in the club's audit trail.

Policies (keep-apart pairs, newcomers off heavy games and the rest) apply whichever autobuilder you choose. See the
[organisers' guide](organisers.md), and [extension points](../extension-points.md) for every table building
strategy, built and planned.
