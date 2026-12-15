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
- API: not needed: external link, not a journey moment, so there is no operation (see Parity above).
- MCP: not needed: footer link is not a journey moment, so no tool; an assistant's user uses the same link.
- Data: not needed: nothing is stored or read.

## Feature changed
- Existing feature: "Footer on every page" (docs/specs/hosts/README.md), today holding "Powered by BGG", "Built with GameKnights · open source on GitHub" and the version.
- What changes: the footer gains one link to the project's GitHub Discussions (https://github.com/MrHinsh/GameKnights/discussions) for feedback, issues and possible bugs. Nothing else in the footer changes.

## Permanent names
- Public URL target https://github.com/MrHinsh/GameKnights/discussions: the project's Discussions page on GitHub. Right because it is the address the issue names and is on the same repository the footer already links; GitHub owns it, so it is not ours to rename.
- No route, table, column, configuration key, resource, package or tool is created.

## Architecture check
- API is the only way in: not broken; no use case or query is added.
- Two front ends, parity (IX): not broken, provided it is accepted that a footer link is not a journey moment; settled in the Parity gap above. No new `ParityTests` entry.
- Modular monolith, capability folders, contracts, options and strategies: not broken; only `src/Hosts/GameKnights.Web` is touched, and Hosts own layout.
- Every capability and option folder has a README: `src/Hosts/README.md` and `docs/specs/hosts/README.md` describe the footer and must change with it, or the docs disagree.
- Look and layout / XII: no colour or font named on the page; reuse the footer's theme roles. It must pass WCAG 2.2 AA contrast under both themes and have a clear link name.
- XIII No Design, No Page: holds, because no page code changes until Martin approves the footer design at phone and desktop; that approval is a step of this item before Building (Q-2 is settled there).
- XIV conversation stays in the club's channels: not broken; the app holds no comment, only a link out.
- XI one club per deployment / configuration: settled by Q-1. Martin chose to keep the URL fixed upstream, like the footer's repository link, so no setting is added.
- Public repo and privacy (AGENTS.md): the URL is public project data, not a deployment value, so it needs neither `private/` nor Key Vault.
Open findings: 0

## Principles check
- I. No Harder Than the Sheet: not affected.
- II. Rules, Not AI: not affected.
- III. Organisers Have the Final Say: not affected.
- IV. Keep Data Small, Keep It Fixable: not affected; nothing is stored.
- V. Named After the Club's Work: holds; the link text names what it is for (feedback and issues), settled in the design.
- VI. Help on Every Screen: not affected; help blocks are per page, not per footer.
- VII. Login Required Is Shown, Not Hidden: holds; the link is shown to everyone, and its wording does not hide that GitHub asks for a GitHub account to post.
- VIII. Open Votes, Private Reasons: not affected.
- IX. Parity: holds; a footer link is not a journey moment, so it needs no API operation or MCP tool.
- X. Two Working Options at Every Extension Point: not affected; no extension point is added.
- XI. One Club per Deployment: holds; the URL is fixed upstream by Martin's answer to Q-1 and is not a club setting.
- XII. Accessible on Phone and Desktop: holds; the link uses the footer's theme roles, a clear link name, and must meet WCAG 2.2 AA contrast in both themes.
- XIII. No Design, No Page: holds; the footer design is approved before any page change.
- XIV. The App Carries the Workflow, Not the Conversation: holds; the conversation happens on GitHub, the app only links out.
- XV. Free and Open Source: holds; it points people at the open-source project's own Discussions.

## Decisions
- D-1 The link goes in the existing shared footer, not a new page or the Me menu. Settled by: the issue wants it for "folks" generally, and the footer is the one element on every page for signed-in and signed-out people (docs/specs/hosts/README.md, "Footer on every page").
- D-2 No API operation or MCP tool. Settled by: it is an external link, not a journey moment (constitution IX; lexicon "Journey moment").

## Challenge resolutions
- F1 every page: checked. `MainLayout` is the only `LayoutComponentBase` in src/ and is the router's `DefaultLayout`; `Error.razor` and `NotFound.razor` render in it. The test asserts the link on a signed-out page, a signed-in page and the not-found page.
- F2 Discussions enabled: checked with `gh api repos/MrHinsh/GameKnights` (`has_discussions: true`); categories include General, Q&A and Ideas. Before deploy, the release check repeats that call; the maintainer owns the repository setting.
- F3 other groups' members: the label names the GameKnights app and GitHub, not the club, and the design shows a short cue that posts there are public (no names, emails or club links).
- F4 measurement: attribution is not available (GitHub shows no referrer). Record the Discussions thread count at release and read it again eight weeks later; the outcome is stated as indicative only.
- F5 phone footer: the design must show the phone footer at narrow width and with enlarged text, the link as its own tap target meeting WCAG 2.2 target size.
- F6 wording: the label names GitHub (for example "Feedback and issues on GitHub"), final words approved in the design.
- F7 why Discussions, why a separate link: Discussions is the route the issue names and the contributor route CONTRIBUTING.md already sends people to (#74); the existing "Built with GameKnights" text links to the repository for a different purpose, so a separate, plainly named link is clearer than overloading it.
- F8 tab behaviour: the link opens in a new tab with `rel="noopener noreferrer"`, so a mis-tap never discards unsaved input or the Blazor circuit; the label or its accessible name says it opens in a new tab.

## Questions
- Q-1 Should the Discussions URL stay fixed on the upstream project (MrHinsh/GameKnights), as the footer's repository link already is, or can a deployment point it at its own place for feedback? The fixed link is the smaller change. A setting would add a club or deployment setting, a settings page entry and a new permanent name. answered: keep the URL fixed upstream (Martin, 2026-12-15)
  Reviewed: refine step, 2026-12-15
- Q-2 What should the link say, and where in the footer should it sit on a phone? This needs Martin's approved design before any page change. open
  Reviewed: refine step, 2026-12-15
