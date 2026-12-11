# 07 Design and spec gap analysis

## Built differently from the spec or design (the site contradicts the documents)

| Gap | Document says | Site does | Finding |
|---|---|---|---|
| G1 | "Join the club" never shows to a signed-in member (spec 799, 829; FR-055d) | Signed-in member sees "No account needed. Add your name…" | UX-0002 |
| G2 | The claim step shows once, only to an unlinked signed-in member (spec 820-832) | It shows to a linked organiser, above the night | UX-0003 |
| G3 | Short club link with Copy (README, board 11) | Token of about 140 characters, different per render | UX-0008 |
| G4 | Layout C: Past nights under Nights, no Collection in the header (design.md:824-843) | Past nights and Collection sit at the right of the header | UX-0013 |
| G5 | Phone targets of 44 px (board 16b); WCAG 2.2 AA (FR-033) | 33 controls under 24 px on the night page | UX-0010 |

## Gaps in the documents themselves

- **D1. No loading or feedback rule anywhere** (design.md, spec). UX-0001 exists partly because nothing asks for progress feedback.
  - Proposed: add an FR along the lines of the acceptance criteria in UX-0001.
- **D2. No performance budget.** SC-001 (60 s) is the only time-based criterion, and there's no per-page budget.
- **D3. No rule on how long a page may get.** Nothing limits the night page as the club grows to about 50 people and 30+ games.
- **D4. Publishing with zero tables isn't covered.** "Warnings never block" (design.md:768) technically allows it.
- **D5. Showing names to anyone with the link** (UX-0009). No recorded decision weighs this against principle 4.
- **D6. The claim step has no board** (design-canvas README:107-111). Its built form, a wall of buttons, was never designed.
- **D7. J13's route for published tables is undecided** (tasks.md:816).
