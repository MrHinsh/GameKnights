# 06 Findings register

Severity: Critical / High / Medium / Low. Confidence: High (observed and measured), Medium (observed once, or inferred from markup), Low (indirect).
Observed facts are marked **Fact**; judgements are marked **Judgement**. Evidence IDs (E-nn) are in 12-evidence-and-limitations.md.

## UX-0001 No loading feedback while slow pages load — High, confidence High
- **Fact:** The server took 2.6 s to start responding for the night page and 3.4 s for Home (E-02, E-03). The night page took 2.6 s for its first byte (E-02). After clicking "See who's coming and pick games", the old Home page stayed on screen, unchanged, with no indicator (E-01). Build tables shows a skeleton only while its interactive part re-renders. At phone width that skeleton stayed for more than 8 s (E-07).
- **Judgement:** People can't tell whether their tap worked, so they tap again or give up. This works against SC-001 (sign up and vote in under 60 s on a phone). It confirms Martin's report.
- **Spec gap:** Neither design.md nor spec.md has a rule for loading or feedback (07).
- **Acceptance:** Any navigation or action over 300 ms shows visible progress within 100 ms. Pages that take more than 1 s render their shell first. A test on a throttled 4G phone shows progress on every route.

## UX-0002 Signed-in member who is already coming is told "No account needed. Add your name" — High, confidence High
- **Fact:** On the night page, signed in as MrHinsh, who is already signed up, the sign-up box reads: "Coming along? No account needed. Add your name, then pick your top 3. You're coming." (E-04)
- **Fact:** FR-055d and spec 799/829 say the "Join the club" step never shows to a signed-in member.
- **Judgement:** It contradicts itself, telling the person both to join and that they're coming. This confirms Martin's report.
- **Acceptance:** A signed-in member sees only their own status ("You're coming", with Change picks and Can't make it). The "Add your name" copy and its controls render only for a browser with no name.

## UX-0003 "Are you one of these people?" claim list shows to an already-linked member — High, confidence High
- **Fact:** MrHinsh is linked as organiser and system admin (private/test-accounts.json). Even so, the night page opens with the claim step. It lists about 130 name-only members as buttons, and it sits above the night's title (E-05).
- **Fact:** Spec 820-832 says the step shows once, only to a signed-in member who isn't linked yet, and that it ends with a pick or "None of these, I'm new".
- **Judgement:** The first screen is a wall of other people's names. Picking one by mistake merges identities.
- **Acceptance:** A linked account never sees the step. An unlinked account sees it once, and it doesn't return after a pick or "None of these". The step offers a search box rather than all names at once.

## UX-0004 The night page is extremely long and dense — High, confidence High
- **Fact:** The page is 11,194 px tall on desktop and 22,305 px at 390 px wide. It has 249 buttons and 320 interactive controls (E-05, E-08).
- **Fact:** All 43 people's picks and all 33 offered games render in full, one after the other.
- **Judgement:** The main task, "say I'm coming and pick 3", is hard to find, especially on a phone. That breaks principle 1, "No harder than the sheet".
- **Acceptance:** On a 390 px phone, the person's own status and the primary action are visible without scrolling. The people and games lists are collapsed or paged, with search kept.

## UX-0005 Build tables is visually busy and its status is inconsistent — Medium-High, confidence High
- **Fact:** The page has three scroll areas: the games list (its own scroll), the tray of people not seated (sticky, with a horizontal scrollbar), and the page itself (E-06).
- **Fact:** The not-seated list appears twice, as a long paragraph and again as the tray.
- **Fact:** Home's Build tables tile says "Opens when voting closes", yet the page is fully usable while voting is open.
- **Judgement:** This confirms Martin's report that the page is busy. The tile's wording misleads organisers.
- **Acceptance:**
  - one scroll area per pane;
  - the not-seated paragraph replaced by a count that links to the tray;
  - the tile states the true state, e.g. "Voting still open: drafts only".

## UX-0006 "Publish tables" is active with 0 tables and 0 seated — Medium, confidence Medium (not pressed)
- **Fact:** With 0 of 43 seated, the page shows "Publish tables" and "You can still publish." (E-06)
- **Judgement:** The design says warnings don't block publishing (design.md:768). Even so, publishing an empty plan is almost certainly a mistake. It notifies members, so it can't be quietly undone.
- **Acceptance:** Publishing with 0 tables is impossible. When people are not seated, publishing asks for confirmation and names the count.

## UX-0007 People are identified inconsistently; duplicate first names can't be told apart — Medium, confidence High
- **Fact:** The night page lists people by first name only. "Bella" appears twice, one of them hosting, and Alex appears four times in Members. Build tables and the claim list use full names.
- **Acceptance:** Wherever two people share a first name, the night page adds a surname initial or more.

## UX-0008 The club link is about 140 characters long and differs each time a page is rendered — Medium, confidence Medium
- **Fact:** The links behind Nights in the header and on the Home tile are different tokens of about 140 characters (`/n/CfDJ8…`), and both work.
- **Fact:** The README promises a short shareable link (e.g. `ssbg.club/j/7Kq2mR`, board 11).
- **Judgement:** The link is hard to share in WhatsApp and can't be read aloud. Because the tokens differ, a member can't tell whether a link is "the" club link.
- **Acceptance:** One short, stable club link, shown with a Copy button.

## UX-0009 Anyone with the club link sees every member's full name — Medium (privacy), confidence High
- **Fact:** Without signing in, the nights list's "Been before? Pick your name" dropdown lists all 184 name-only members by full name. The night page lists everyone coming, with their picks.
- **Judgement:** It may be intended: the sheet showed names too. But it sits uneasily with principle 4 (keep personal data small). It needs an explicit decision.
- **Acceptance:** Martin decides it and records the decision. If names stay visible, the welcome text says so.

## UX-0010 Touch targets below 24 px on the night page at phone width — Medium, confidence Medium
- **Fact:** At 390 px wide, 33 controls on the night page are under 24 px in one dimension. Build tables has 4 and Club settings 6 (E-08).
- **Fact:** WCAG 2.2 SC 2.5.8 (Target Size, Minimum) requires 24 px. Board 16b asks for 44 px.
- **Acceptance:** Every control is at least 24×24 px; primary actions on phones are 44 px.

## UX-0011 Members page renders all 185 members at once — Medium, confidence High
- **Fact:** The page has 743 controls and 141 KB of HTML. It took 2.2 s to respond and is 22,990 px tall at phone width.
- **Acceptance:** It shows the first 25 with search and filters (new, organisers), responds in under 1 s, and its controls are reachable by keyboard without long tabbing.

## UX-0012 Header wraps at tablet width — Low, confidence High
- **Fact:** At 768 px, "Past nights" and "MrHinsh ▾" each wrap onto two lines (E-09).
- **Acceptance:** Header items don't wrap between 641 and 1024 px.

## UX-0013 Header layout differs from layout C — Low, confidence Medium
- **Fact:** "Past nights" and "Collection" sit in the right of the header. Layout C puts Past nights under Nights and has no Collection item. Home also repeats every menu item as a tile, so an organiser and admin sees 18 tiles.
- **Acceptance:** The header matches layout C, or the deviation is recorded as a decision.

## UX-0014 Home doesn't open the current night directly — Low, confidence Medium
- **Fact:** Two nights are active, so the Nights list is the correct destination by design.
- **Fact:** Home shows its own hero ("Next game night") rather than the list.
- **Judgement:** This is consistent with board 6 as built. It is listed only so the two rules for Home stay consistent.
- **Acceptance:** The design records Home's behaviour when two nights are active.

## Positive observations (Facts)
- Every page tested had `lang="en"`, exactly one h1, no skipped heading levels, no images without alt text, no buttons without names, and no unlabelled inputs (E-10).
- The Not found page is themed and offers a way back.
- The phone layout has bottom tabs (Nights, Organise, Me), as layout C requires.
- No horizontal overflow at 390 px on the pages checked.
- Every screen tested has plain-language help text (FR-033a).
- Text on Home, the night page, Dashboard and Club settings passed AA contrast (automated check).
