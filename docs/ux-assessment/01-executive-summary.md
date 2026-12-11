# 01 Executive summary: GameKnights UX assessment, 2026-12-11

**Scope:**
- **Site:** the deployed site, https://ssbg-glasgow.azurewebsites.net.
- **Journeys:** all 32 slice-1 journeys (J01–J32).
- **Viewports:** desktop, tablet (768 px) and phone (390 px).
- **Account:** signed in as MrHinsh (organiser and system admin), and also viewed without signing in.
- **Method:** read-only. No production data was changed.

**Overall:**
- The structure is sound:
  - role-based menus;
  - help on every screen;
  - clean semantic HTML that passed every automated structure check;
  - phone bottom tabs as designed.
- The member's core path, "open the link, say I'm coming, pick 3", is let down by three things:
  - slow pages with no feedback;
  - steps meant for other people shown to members;
  - a night page that is far too long, especially on a phone.
- Together these put principle 1 ("No harder than the sheet") and SC-001 (sign up in under 60 s on a phone) at risk.

**Martin's three reports, independently confirmed:**
1. **Missing loading indicators** (UX-0001, High). Pages take 2.6–3.4 s to respond, and the old page stays on screen with no sign that anything is happening.
2. **Busy Build tables** (UX-0005, Medium-High). It has three scroll areas and duplicated not-seated lists. Publish is enabled with 0 tables (UX-0006), and Home says it "Opens when voting closes" although it is open.
3. **Confusing "Join the club" for signed-in users** (UX-0002, High). A signed-in member who is already coming reads "No account needed. Add your name… You're coming." The spec forbids this (FR-055d).

**New, high-severity:**
- **UX-0003.** The "Are you one of these people?" claim step lists about 130 names above the night. It shows even to a linked organiser, against spec 820-832.
- **UX-0004.** The night page is 22,305 px tall on a phone, with 320 controls.

**Top 4 actions:**
1. Fix who sees what on the night page (UX-0002, UX-0003). These are small fixes.
2. Add a rule for loading feedback to the spec, and build it (UX-0001).
3. Put the person's own status first on the night page and collapse the long lists (UX-0004).
4. Simplify Build tables and guard Publish (UX-0005, UX-0006).

**Coverage:**
- 10 journeys assessed, 13 partial, 8 blocked, 1 withdrawn.
- Nearly every block is because the journey writes data or sends messages, which needs Martin's OK.
- The rest can be finished on a test copy of the site (03, 12).

Findings: 06. Backlog: 10.
