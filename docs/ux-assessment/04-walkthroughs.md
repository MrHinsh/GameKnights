# 04 Cognitive walkthroughs

Each step asks four questions:
- Q1: Will the user try to do the right thing?
- Q2: Will they see the control?
- Q3: Will they connect it to their goal?
- Q4: Will they see that it worked?

## W1. First-time visitor signs up (J01–J03, J06), phone
1. **Opens `/` without the link.**
   - The welcome page explains: "Get the link from an organiser". Q1–Q3 pass.
   - With no link, the person correctly hits a dead end.
2. **Opens the club link, about 140 characters, from WhatsApp.**
   - They land on the nights list (two nights active).
   - "Join the club" is near the top. Q2 passes.
3. **Types a name and picks 3 games.**
   - The night page is 22,305 px tall on a phone. The games to pick from are far down the page.
   - Q2 is at risk: UX-0004.
4. **After each tap, there's a 1–3 s wait with no indicator.**
   - Q4 fails: UX-0001.
5. **Not done:** the timed 60 s run of SC-001, because it writes data.

## W2. Signed-in experienced member checks their picks (J05, J09)
1. **Home shows "Your picks: 3 of 3 picked".** Q1–Q4 pass. Clear.
2. **Taps "See who's coming".**
   - There's no feedback for about 2.6 s.
   - Then the page opens on "Are you one of these people?", with about 130 names. Q3 fails: UX-0003.
3. **Scrolls down to the sign-up box.**
   - It reads "No account needed. Add your name… You're coming."
   - The message is mixed: UX-0002.
4. **Finds their own row.**
   - It's first in "Who's coming", marked 🔒 "You". This works well.

## W3. Organiser builds tables (J12), laptop
1. **Opens Organise, then Build tables.**
   - The Home tile says "Opens when voting closes", but the page opens anyway.
   - Q1 is confused: UX-0005.
2. **"Games by points: tick to run" with 33 games.**
   - The idea of ticking games to make tables is learnable. The tip "Tick games on the left to make tables" helps.
3. **Seats people from the tray.**
   - The tray scrolls sideways inside a sticky footer.
   - The same names are also printed as a paragraph above it.
   - It's dense: UX-0005.
4. **Publish.**
   - It's enabled at 0 seated: UX-0006.
   - Not pressed, because publishing notifies members.

## W4. System admin checks backups (J23)
- The Admin side menu is clear, and the Backups page shows the schedule and the list of backups.
- The Home tile shows "Daily · kept 30 days". It's consistent with the page. No issues seen.
- The actions were not run.
