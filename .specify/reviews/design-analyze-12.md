# Design analyze 12: #137 A2–A4 against docs/specs

Behaviour drawn in A2 (hero once tables are out: seated, no seat, moved), A3 (You're done on the 3rd pick) and A4
(hero first on a phone), compared with `docs/specs` (rules.md, notifications/behaviour.md, seating/behaviour.md,
game-nights/behaviour.md).

## Agrees

- Members see tables only once published (rules.md "Tables stay a draft until published"): every A2 case is Step 4,
  Tables out.
- Moved after publishing ↔ notifications "Your seat changed: a later publish changes a person's table or game", and
  rules.md "A later publish tells only the people whose table or game changed".
- You're done: "You can change them until" the close of picking matches picks being editable until voting closes
  (rules.md line 16); tables-out time is the night's Tables out by (game-nights/behaviour.md line 95).
- A4: the hero holding the one action agrees with game-nights/behaviour.md line 34 ("I'm coming" and "Host games" sit
  in the hero).

## Findings

1. **No seat is never told** — rules.md and notifications/behaviour.md: the first publish tells *everyone seated*;
   nobody unseated gets a message. A2 makes the hero the only place a person learns they have no seat. Either that is
   intended (then the spec should say so) or the unseated need a message. **Fix:** decide with Martin; record it in
   notifications/behaviour.md ("Tables published" also goes to people not seated, saying so) or in
   game-nights/behaviour.md (the Night page hero is how an unseated person learns it).

2. **No seat: the stated cause and the promise** — the hero says "More people picked than there were places" and
   "Robin will find you a game when you arrive". rules.md gives other causes (did not vote, hard placement rules) and
   no spec says an organiser seats someone on arrival; seating/behaviour.md only has organisers seating from Not
   seated, with late sign-ups there. **Fix:** spec the rule in seating/behaviour.md ("someone not seated is seated by
   an organiser from Not seated, on the night if need be") and make the hero's cause either generic or derived from
   the real reason.

3. **Game swapped at the same table** — "Your seat changed" also fires when a person's *game* changes with their
   table (swap a table's game, seating/behaviour.md line 29). A2 draws only a move between tables ("Your table changed
   … you were at Table 1"). **Fix:** state in the NightPage note and spec what the hero says when the game changes at
   the same table (for example "Your game changed. Table 1 is now playing X.").

4. **Seated after having no seat** — when an organiser later seats someone who had no seat and publishes, rules.md
   counts that as a change ("table or game changed"), so "Your seat changed" is sent, but the hero's moved line says
   "you were at Table n", which has no value. **Fix:** spec and note that the moved wording omits "you were at" when
   the person had no seat before (or uses "You now have a seat").

5. **game-nights/behaviour.md is behind the canvas** — line 24 still says "You're coming ✓ · Change", while the
   approved canvas says "Can't come?"; and it has no Step 4 hero behaviour (your table / no seat / moved) or the
   You're done card. Per AGENTS.md a design approval must be integrated into the spec. **Fix:** update
   game-nights/behaviour.md (hero per step, Tables out cases) and selection behaviour (You're done on the 3rd pick),
   then reconcile plan, tasks and READMEs.

## Settled by Martin 2026-12-21 ("An organiser might ask a host to change or someone to hold at the last minute. The organiser sets that up." then "Approved, build")

1. Normally everyone is seated before publishing. If not, Publish names them and reads Publish anyway; they get "No table yet" (notifications/behaviour.md).
2. The organiser sorts it (swap a game, add a table, ask someone to host): seating/behaviour.md Publishing; no promise to find a game on arrival.
3. Game swapped: hero names the new and old game; "Your seat changed" covers it.
4. Seated after publishing: "You have a seat now"; "Your seat changed" covers it.
5. game-nights/behaviour.md Night page: steps, Can't come?, You're done, your table in every case, hero first on a phone.

Open findings: 0
