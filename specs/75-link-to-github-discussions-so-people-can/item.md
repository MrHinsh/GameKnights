---
purpose: Anyone using the app, signed in or not, can reach the project's GitHub Discussions from every page to send feedback, issues and possible bugs.
paths:
  - src/Hosts/GameKnights.Web/Shared/MainLayout.razor
  - src/Hosts/GameKnights.Web/wwwroot/app.css
  - src/Hosts/README.md
  - docs/specs/hosts/README.md
  - docs/design-canvas/**
  - tests/E2E/**
  - specs/75-link-to-github-discussions-so-people-can/**
---

# #75 Link to GitHub Discussions so people can send feedback, issues and possible bugs

Run: 1fb815c6

## Sources read
- Issue #75: "Need a link to https://github.com/MrHinsh/GameKnights/discussions for discussions feedback / issues / and possible bugs so that folks can submit them."
- docs/specs/lexicon.md: no term exists for feedback or a discussion link. "Visitor", "Member", "Welcome page" are used as defined.
- docs/specs/systems.md: the item touches `hosts` (src/Hosts/) only.
- docs/specs/hosts/README.md: "Footer on every page" is a stated behaviour: "Powered by BGG" (to boardgamegeek.com), "Built with GameKnights" (to the repository) and the version. This is where the link belongs.
- docs/specs/architecture.md: layout is shared in `GameKnights.Web`; no page names a colour or font; screens follow the approved boards in `docs/design-canvas/`.
- docs/specs/rules.md: no rule about feedback. Nothing in the weekly cycle is affected.
- src/Hosts/GameKnights.Web/Shared/MainLayout.razor:136-140: `SiteFooter` is one shared fragment, rendered for signed-in and signed-out people alike, holding the BGG chip and "Built with [GameKnights](https://github.com/MrHinsh/GameKnights) · open source on GitHub · version". The repository URL is already written there as a literal.
- .specify/memory/constitution.md: IX Parity, XIII No Design No Page, XIV (conversation stays in the club's own channels; no free-text comments in the app), XV open source, XII accessibility, VI help on every screen.
- AGENTS.md: the repo is public; private values go to `private/` or Key Vault; no colour or font on a page; no page without an approved design; docs changes reconcile the whole spec.

## Scope
- In: one link, "Feedback and issues" (wording to be settled with the design), to https://github.com/MrHinsh/GameKnights/discussions in the shared site footer, so it shows on every page for everyone. It opens GitHub; the app stores and sends nothing. The footer line in docs/specs/hosts/README.md and src/Hosts/README.md updated to match. A test that the footer carries the link.
- Out: any feedback form, comment box or in-app message (XIV forbids free-text comments); an MCP tool or API operation for feedback (see Parity); changing the existing GameKnights repository link; making the URL a per-deployment setting (see Q-1); creating or configuring the GitHub Discussions categories on GitHub; any change to the help blocks.

## Rubber duck
A person on any page of the app scrolls to the footer. Today they see "Powered by BGG" and "Built with GameKnights · open source on GitHub · version". After this change they also see a link that takes them to the project's Discussions on GitHub, where they can post feedback, an issue or a possible bug. The footer is a single fragment in `MainLayout.razor` used by both the signed-in and signed-out layouts, so one edit covers every page and both phone and desktop. Nothing in the weekly cycle changes, no data is read or written, and no role matters: it is a plain external link.

Gaps the explaining showed:
- **Design.** The footer is on every approved board, and none shows this link (Notifications.dc.html is the only one with a link, a placeholder to GitHub). A new visible element on every page needs a design Martin has approved at phone and desktop first (XIII, AGENTS.md). Open: see Q-2.
- **Who it is for.** Another group runs its own copy of this app. Their members would be sent to the upstream project's Discussions rather than to their own organiser. The issue names the upstream URL, and the footer already points at upstream, so the same holds today for the repository link. Open: see Q-1.
- **Wording.** "Feedback" vs "Report a problem" vs "Discussions". The lexicon has no term. Settled with the design.
- **External link behaviour.** The existing footer links do not open a new tab; the new one should match them. A phone user leaves the app to reach GitHub, where posting needs a GitHub account; the link text should not promise otherwise.
- **Parity.** This is a link in the shared layout, not a journey moment: nobody does something in the app that has an API operation or an MCP tool. The journey list (`tests/Architecture/ParityTests.cs`) therefore needs no entry, and no entry should be added to exempt it. An assistant user who wants to report a bug has no tool; they use the same link. Stated so the parity test is not read as a gap.
- **Help.** HelpTests need a help block per page, not per footer; unaffected.
- **Footer width on a phone.** The footer already carries three items; a fourth may wrap. The design must show the phone footer.

## Intent and outcome
Today a person who finds a bug or has an idea has no route from the app to the project; they would have to know the repository and find Discussions themselves. Afterwards they can reach Discussions in one tap from any page. Hypothesis: with a visible link, feedback arrives from people who use the app but are not already in the maintainer's channels. Signal: new Discussions threads, or a visit count to the Discussions page from the app, after release. Nobody can see where the link was followed from unless GitHub shows referrers; the outcome is judged by the number of new Discussions posts.

## Vertical slice
### Step 1: A person on any page can open the project's Discussions from the footer
- Shows: the site footer on every page, signed in or out, phone and desktop.
- Screen: a link in the shared `SiteFooter` in `MainLayout.razor`, styled with the existing footer link style (theme roles only), to the Discussions URL.
- API: not needed: it is an external link, not a journey moment, so there is no operation (see Parity above).
- MCP: not needed: no journey moment, so no tool; an assistant's user uses the same link.
- Data: not needed: nothing is stored or read.

## Permanent names
- Public URL target https://github.com/MrHinsh/GameKnights/discussions: the project's Discussions page on GitHub. Right because it is the address the issue names and is on the same repository the footer already links; GitHub owns it, so it is not ours to rename.
- No route, table, column, configuration key, resource, package or tool is created.

## Architecture check
- API is the only way in: not broken; no use case or query is added.
- Two front ends, parity (IX): not broken, provided it is accepted that a footer link is not a journey moment; settled in the Parity gap above. No new `ParityTests` entry.
- Modular monolith, capability folders, contracts, options and strategies: not broken; only `src/Hosts/GameKnights.Web` is touched, and Hosts own layout.
- Every capability and option folder has a README: `src/Hosts/README.md` and `docs/specs/hosts/README.md` describe the footer and must change with it, or the docs disagree.
- Look and layout / XII: no colour or font named on the page; reuse the footer's theme roles. It must pass WCAG 2.2 AA contrast under both themes and have a clear link name.
- XIII No Design, No Page: breaks the rule if built before the footer design is approved. Settled by getting the design approved first (Q-2).
- XIV conversation stays in the club's channels: not broken; the app holds no comment, only a link out.
- XI one club per deployment / configuration: a hard-coded upstream URL is not a club id, but sends other groups' members upstream. Settled by Q-1.
- Public repo and privacy (AGENTS.md): the URL is public project data, not a deployment value, so it needs neither `private/` nor Key Vault.
Open findings: 2

## Decisions
- D-1 The link goes in the existing shared footer, not a new page or the Me menu. Settled by: the issue wants it for "folks" generally, and the footer is the one element on every page for signed-in and signed-out people (docs/specs/hosts/README.md, "Footer on every page").
- D-2 No API operation or MCP tool. Settled by: it is an external link, not a journey moment (constitution IX; lexicon "Journey moment").

## Questions
- Q-1 Should the Discussions URL stay fixed on the upstream project (MrHinsh/GameKnights), as the footer's repository link already is, or can a deployment point it at its own place for feedback? The fixed link is the smaller change. A setting would add a club or deployment setting, a settings page entry and a new permanent name. open
  Reviewed: refine step, 2026-12-15
- Q-2 What should the link say, and where in the footer should it sit on a phone? This needs Martin's approved design before any page change. open
  Reviewed: refine step, 2026-12-15
