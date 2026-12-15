# 13 Re-assessment, 2026-12-15

**Run details:**
- **Site:** https://ssbg-glasgow.azurewebsites.net, the current deployed version.
- **Browser:** Microsoft Edge 160.
- **Mode:** read-only, as before. No data changed, no messages sent.

**The account:**
- The browser was already signed in.
- `/me` says "Signed in with the development sign-in as hannah.hughes@example.test".
- The header shows **Hannah Hughes**. Members and System admins show the same account as **MrHinsh**.

**What's not comparable:**
- The site's state differs from 2026-12-11.
- The next night is now Saturday 19 December, with 0 coming and only the host call open.
- Monday 14 December has passed with "No tables".
- So the busy night page and Build tables could not be judged like for like with 43 people.

## Status of earlier findings

| Finding | 11 Dec | 15 Dec | Evidence |
|---|---|---|---|
| UX-0001 Loading feedback | High | **Partly fixed, still High** | A 3 px progress bar (`.nav-progress`) now shows during navigation, and buttons get `aria-busy`. The bar is `aria-hidden` and nothing announces it to screen readers. The server is as slow or slower: night page first byte at 6.6 s; Home 3.4 s; Export 4.8 s; Past nights 2.7 s; Collection 2.1 s |
| UX-0002 "No account needed" shown to signed-in member | High | **Fixed** | The box now reads "Coming along? I'm coming / Host games" |
| UX-0003 Claim list shown to a linked account | High | **Fixed (not shown)** | The night page opens straight on the night |
| UX-0004 Night page too long | High | **Not re-testable** | The night is empty: 1,896 px on desktop, 2,832 px on a phone. The page structure is unchanged (full people and games lists), so the risk remains once people sign up |
| UX-0005 Build tables busy | Medium-High | **Much improved** | Redesigned: one toolbar (night switcher, status chips, By hand / Points / Runoff, Undo/Redo, Checks, History). The duplicate not-seated paragraph is gone, and with no tables there are no nested scroll areas. Its home tile no longer claims "Opens when voting closes". With 0 people the tray says "Everyone has a seat." (see UX-0016) |
| UX-0006 Publish with 0 tables | Medium | **Fixed** | Publish is `disabled`, with "Nothing to publish: no tables yet." |
| UX-0007 Same first names | Medium | **Fixed** | Past-night tables use initials ("Willow C.", "Eve V.", "Lily N.") |
| UX-0008 Long club link | Medium | **Not fixed** | Still a 137-character token (181 with the night). The header and tile links still differ |
| UX-0009 Every member's name shown to visitors | Medium | **Not fixed, and larger** | The anonymous "Pick your name" list now holds 273 full names |
| UX-0010 Small touch targets | Medium | **Improved** | 0 controls under 24 px on the night page, Members, Collection, Build tables and Stats at 390 px. One remains: "‹ Past nights", 23 px tall |
| UX-0011 Members not paged | Medium | **Worse** | 273 name-only and 3 account holders: 830 controls, 208 KB, and 39,733 px tall on a phone |
| UX-0012 Header wraps at tablet width | Low | **Fixed** | At 768 px the header is Nights · Organise · Admin · name menu, on one line |
| UX-0013 Header differs from layout C | Low | **Unchanged on desktop** | Past nights, Collection and now **Stats** sit in the header's right. At tablet width they move off the header |
| UX-0014 Home rule with two active nights | Low | Unchanged | — |

Structure checks were re-run on 20 routes: all have `lang`, one h1, alt text, named buttons and labelled inputs. One new issue: `/collection` skips a heading level.

## New findings

### UX-0015 A name not in the scenario appears on the live site — High (privacy), confidence Medium — **Withdrawn 2026-12-15:** Martin confirmed approved, matched account names are fine.
- **Fact:** "Lauren Monaghan" is an account holder and organiser in Members. They're offered as a choice in System admins, and shown as the host of Table 1 on Monday 7 December.
- **Fact:** The name isn't in `tests/assets/senario-democracy-01.json`. Every other name follows the scenario's pattern.
- **Judgement:** It is probably a real person's sign-in name. The brief says real names must never appear on the site.
- **Acceptance:** Martin confirms who this is. If it's a real name, the live site shows only placeholder names, and new account holders take a display name rather than their sign-in provider's name.

### UX-0016 The signed-in identity reads differently in different places — Medium, confidence High
- **Fact:** The header menu says "Hannah Hughes". Members and System admins call the same account "MrHinsh" ("MrHinsh · You · hannah.hughes@example.test"). `/me` says the account uses the **development sign-in**.
- **Judgement:** A member can't tell who they are signed in as.
- **Judgement:** A development sign-in identity holding organiser and admin rights on the live site needs checking. Anonymously, `/dev/sign-in` returns 404 and `/sign-in` redirects off-site, so the route doesn't appear open now. This is flagged for Martin to check, not as a confirmed security hole.
- **Acceptance:** One display name everywhere for an account. The live site holds no development sign-in identities.

### UX-0017 Empty tray says "Everyone has a seat." when nobody is coming — Low, confidence High
- **Acceptance:** With 0 people coming, the tray says "Nobody has signed up yet."

### UX-0018 Past nights list repeats its count — Low, confidence Medium
- **Fact:** "102 past nights." appears above the page heading and again under the filters.
- **Acceptance:** It appears once, or the first copy is visually hidden as a live region.

## Journeys newly reachable
- **J13 and J29 (published tables):** seen on a past night (Monday 7 December). Tables show in three columns on desktop, with game, host, player count and seated names. The current night has no published tables, so the live "find your table" moment still wasn't seen.
- **The rest:** the other write journeys remain blocked for the same reason as before (03).

## Summary
- **Fixed:** 6 of 14 findings (UX-0002, -0003, -0006, -0007, -0012, and UX-0005 largely).
- **Improved:** 2 (UX-0001, UX-0010).
- **Unchanged or worse:** 5 (UX-0008, -0009, -0011, -0013, -0014).
- **Couldn't be re-tested:** 1 (UX-0004).
- **New:** 4 (UX-0015 to UX-0018). UX-0015, a possible real name on the live site, is the one to look at first.
