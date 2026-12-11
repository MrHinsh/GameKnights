# 12 Evidence and limitations register

## Evidence (captured 2026-12-11, https://ssbg-glasgow.azurewebsites.net, signed in as MrHinsh)

| ID | What | How |
|---|---|---|
| E-01 | After the click, Home stayed on screen with no indicator while the night page loaded | Screenshot right after the click; the next screenshot showed the night page |
| E-02 | Night page: server response started at 2,600 ms; DOM content loaded at 2,765 ms | Navigation Timing API |
| E-03 | Server response times, cached session, read-only fetch: Home 3,374 ms; Build tables 2,636 ms; Members 2,208 ms; Export 1,562 ms; Audit 1,110 ms; Club settings 943 ms; most others 100–800 ms | fetch() timing |
| E-04 | Night page text, signed in: "Coming along? No account needed. Add your name, then pick your top 3. You're coming." | DOM text |
| E-05 | Night page: the claim step "Are you one of these people?" comes first; 249 buttons; 11,194 px tall | DOM query, screenshot |
| E-06 | Build tables: "0 of 43 seated · 0 tables", Publish tables enabled, "You can still publish."; 3 scroll areas | Screenshot, page text |
| E-07 | Build tables at 390 px: skeleton still showing at 8 s, page loaded by 18 s (two pages were loading at once) | Iframe screenshot |
| E-08 | At 390 px: night page 22,305 px tall with 33 controls under 24 px; Members 22,990 px tall; no horizontal overflow | Iframe measurements |
| E-09 | At 768 px, header items wrap | Iframe screenshot |
| E-10 | 20 routes: lang, one h1 each, no skipped heading levels, alt text present, no unnamed buttons or unlabelled inputs | DOMParser checks |
| E-11 | Anonymous HTML of /, the nights list and the night page; the nights list lists all name-only members | fetch with credentials omitted |

Screenshots are saved in Claude's local tool-results folder. They are not committed, because they show the whole scenario member list.

## Limitations

- **Browser.** Chrome via Claude in Chrome. Microsoft Edge was not available. The Chrome window couldn't be resized. Tablet and phone widths were tested by loading pages in same-origin frames of 768 and 390 px. That reproduces CSS breakpoints, but not touch input, a mobile user agent, or a real device's speed.
- **Read-only.** No sign-ups, picks, nominations, phase changes, table runs or publishes, merges, settings, admin actions or downloads. 8 journeys are blocked and 13 partial (03).
- **One account.** Only an organiser and system admin was available. The views of a plain member, a host who isn't an organiser, and a first-run organiser weren't seen. Access control (T229) wasn't tested.
- **The data's state.** Voting is open and no tables have been published, so J13 and J29 couldn't be seen.
- **Measurements.** Timings come from one network at one time and may include cold starts. They aren't averages.
- **Contrast.** An automated check covered rendered text on 9 pages. Two contrast failures it reported came from a colour-format parsing bug in the check itself and were discarded. Focus visibility and keyboard order weren't checked by hand on every page.
- **No users.** No reactions or statistics come from users (see 11).
- **ssbg-sandbox.azurewebsites.net didn't load.** The assessment used ssbg-glasgow, the address the brief calls the live site.
