---
purpose: Every nomination, withdrawal and change to a nomination made through the club link or signed in appears in the audit trail with its actor, the right Origin and the time.
paths:
  - src/Selection/**
  - src/Hosts/GameKnights.Api/Screens/HostCallScreen.cs
  - src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs
  - src/Hosts/GameKnights.Api/Screens/ClubImport.cs
  - src/Hosts/GameKnights.Host/Persistence/SampleClub.cs
  - src/Hosts/GameKnights.Host/Persistence/SheetClub.cs
  - README.md
  - docs/specs/rules.md
  - tests/**
  - docs/specs/selection/**
  - docs/specs/membership/behaviour.md
  - src/Selection/README.md
---

# #54 The audit trail misses nominations made through the club link and mislabels withdrawals

Run: 546ec16b

## Sources read
- docs/specs/lexicon.md: "Audit trail" is who did what, when and how, kept by Membership; "Origin" is where a change came from: signed in, the club link, for someone else, or the app. "Club link" is the club's one shared link. "Name-only member" takes part through the club link.
- shared lexicon (nkda-speckit `spec/lexicon.md`): not present in this worktree; no term here is defined differently in the repo's own.
- docs/specs/membership/behaviour.md (Audit trail): `/organiser/audit` lists who did what, when and how, with Origin; "Every domain event is saved with where the change came from."
- docs/specs/rules.md and architecture.md: audit is enforced in the API; every change is audited.
- .specify/memory/constitution.md: Parity (IX), Architecture Rules (API only way in, queries one way, one DbContext per use case, Contracts the only shared code).
- src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:169-199: `GamesOffered` is not auditable; `NominatedForMember` is auditable but raised only for an organiser acting for someone else; `NominationWithdrawn.Channel` is always `SignedIn`; `NominationChanged.Channel` is `Proxy` or `SignedIn`, never `OpenLink`.
- src/Selection/GameKnights.Selection/Application/SelectionApplication.cs:238-390: `INominate` methods take no channel. `MarkPreferredAsync` raises no event.
- src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs:307-368: `AsHostAsync` works out the channel with `ActorForAsync` and then throws it away (`var (_, channel)`), except for the account-holder check. `HostCallScreen` is shared with the signed-in path.
- `VotesChanged` and registration already carry a `Channel` and are the pattern to follow (tests/E2E/AuditTrailCoverageTests.cs:74-103).

## Scope
- In: the host call's changes by a person: nominate, withdraw, mark preferred, set players, add and remove an expansion, set teaching, table teach and tutorial link. Each is audited with Actor, the Origin it really came from (signed in, club link, or for someone else) and the time, whether it came through the club link or signed in. The E2E audit coverage test gains a nomination and a withdrawal through the club link (and signed in). The spec and README text for Selection and the audit trail agree with it.
- Out: votes and registration (already audited); the audit page's layout; any change to what the club link may do.
- Rules the fix follows:
  - Actor: the person signed in when there is one, otherwise the person named through the club link. The account-holder refusal in `AsHostAsync` stays as it is, apart from this.
  - Origin: club link, signed in, or for someone else. Nominating for someone else raises `NominatedForMember` only, with no second `Nominated` row. A withdrawal or change records "for someone else" when the actor is an organiser who is not the host and the channel is not Import, as `GameNightsApplication.cs:125` does; otherwise it records the channel passed. That covers an organiser withdrawing for a member (`HostCallScreen.cs:182-185`).
  - The club import: `ClubImport.cs:778` passes `Channel.Import` with the person who ran the import as Actor (`behaviour.md:77`), so each imported nomination gets one Import row.
  - Seeds: `SampleClub.cs:91` and `SheetClub.cs:185` pass `Channel.System` with no actor.

## Reproduction

1. Open the club link as a name-only person, nominate a game, then withdraw it.
2. As an organiser, open `/organiser/audit`.
3. Observe: no nomination row; the withdrawal row shows channel SignedIn.

[NEEDS CLARIFICATION: not run on a live site; confirmed by code reading only.]

## Rubber duck
A person hosts a game on a night. Today the nomination is saved and `GamesOffered` goes to the outbox for live counts and to sign the host up, but nothing says who nominated or how, so the audit trail is blind to the most common host action for both name-only members (club link) and account holders (signed in). Withdrawing and changing a nomination do reach the audit trail but claim "signed in" even from the club link, because the event hard-codes the channel and the use case is never told the channel. The channel is known in the API screen (`ActorForAsync`) and is passed for votes and registration; hosting just never got it.

Gaps the explanation showed:
- Selection's `INominate` has no way to learn the Origin. It has to be given one, as `IRegister` and `IRankOfferedGames` are (a `Channel` parameter), or each screen must raise the audit. The first matches the existing pattern.
- `GamesOffered` also drives live counts and host sign-up; it must stay a plain event for those handlers. Whether the audited fact is a new event (like `NominatedForMember`) or `GamesOffered` itself becoming auditable is open (Q-2).
- `MarkPreferred` raises no event, so it is unaudited and has nowhere to put an actor and channel.
- `NominatedForMember` (proxy) overlaps with a self-nomination event; both would exist for an organiser nominating for a member unless one replaces the other.
- Existing audit rows saved with the wrong channel stay as they are (the audit is a record of what was saved); no migration of past rows is proposed.
- Name-only members have no account, so the Actor is the host's own person; the audit list must show that name (as it does for votes).
- API/MCP parity: no new screen or journey moment, so no new API operation or MCP tool; the existing host-call operations keep their shape, the channel is decided server side. MCP calls always come from an account, so they are signed in.
- Permanent names: the new audited event's `Action` string is stored in the audit table and becomes a filter value ("kind").

## Intent and outcome
After this, an organiser opening `/organiser/audit` sees who nominated, withdrew or changed a nomination, and whether that was through the club link, signed in or for someone else. Today they cannot see nominations at all and are told withdrawals were signed in. Hypothesis: every club-link host action is accounted for (FR-031; SC-006: 100% of club-link changes are in the audit trail). Signal: the E2E audit coverage test lists a club-link nomination, change and withdrawal with Origin "Club link", and a signed-in one with "Signed in".

## Vertical slice
### Step 1: An organiser can see every nomination, change and withdrawal in the audit trail with where it came from
- Shows: `/organiser/audit` (and the audit MCP/API read of it), filtered by night or person.
- Contracts (Selection): the audited nomination event, `Channel` on the nominating, withdrawing and changing use cases, and `MarkPreferred` raising an audited event.
- Application (Selection): the use cases accept the channel and raise audited events with Actor, Channel, Before and After.
- Data: not needed: the audit saves any `IAuditableEvent` already; no new table or column. Confirm the stored kind value needs no migration.
- API: the open-link and signed-in host-call screens pass the channel they already work out (`AsHostAsync`, `AsMeAsync`).
- Screen: not needed: `/organiser/audit` already lists every audited event; no page changes.
- MCP: not needed: `get_audit_log` already returns every audited event, and the nominate tools call the same signed-in operations. Parity: unchanged.
- Docs: the Selection README and docs/specs for Selection and the audit trail say hosting is audited; the root README is checked.
- Tests: tests through `OpenLinkScreen` and the signed-in host call (not the use cases directly) for nominate, change, withdraw and mark preferred, plus an organiser withdrawing for a member and a club import. Each reads the audit trail back and checks Origin and Actor. E2E `AuditTrailCoverageTests` gains the same cases, and unit tests cover each event's channel.

## Permanent names
- The audit `Action` value for a self-made nomination (proposed `Nominated`; stored and filterable in the audit trail). The existing `NominatedForMember`, `NominationWithdrawn`, `NominationChanged` stay. If mark preferred is audited, `NominationPreferred` (proposed). Open until the spec is agreed (Q-2).

## Architecture check
- API is the only way in, audit enforced there: holds; the API screens decide the channel and the use case records it.
- Contracts are the only shared code / modules reach each other by events: holds; the new event and the channel parameter live in `GameKnights.Selection.Contracts`, which `Api/Screens` already references.
- Each use case commits to one DbContext with its outbox: holds; the audited event goes to the Selection outbox in the same save.
- Handlers idempotent: `GamesOffered` handlers are untouched; the new event is only audited.
- Parity (IX): holds; no journey moment is added or changed.
- Changing `INominate`'s signature touches every caller (`HostCallScreen`, `ClubImport`, `SampleClub`, `SheetClub`; MCP goes through the screens). Settle by giving the channel a default of signed in only if that cannot hide a missed caller; otherwise make it required. Settled by Q-3: required.
Open findings: 0

## Principles check
- I. No Harder Than the Sheet: not affected.
- II. Rules, Not AI: not affected.
- III. Organisers Have the Final Say: holds; organisers see every host change in the audit trail.
- IV. Keep Data Small, Keep It Fixable: holds; no new table or column, and past rows are kept.
- V. Named After the Club's Work: holds; `Nominated` and `NominationPreferred` are the club's own words.
- VI. Help on Every Screen: not affected.
- VII. Login Required Is Shown, Not Hidden: not affected.
- VIII. Open Votes, Private Reasons: not affected.
- IX. Parity: holds; no screen or journey moment is added or changed.
- X. Two Working Options at Every Extension Point: not affected.
- XI. One Club per Deployment: not affected.
- XII. Accessible on Phone and Desktop: not affected.
- XIII. No Design, No Page: not affected.
- XIV. The App Carries the Workflow, Not the Conversation: not affected.
- XV. Free and Open Source: not affected.
## Decisions
- Past audit rows are not rewritten (the audit records what was saved). Settled by the rule "At no time lose anything" in AGENTS.md.

## Questions
- Q-1 Are mark preferred and the other changes (players, expansions, teaching, table teach, tutorial) in scope with nominate and withdraw, or only the two in the issue? Settled: all. SC-006 requires 100% of club-link changes in the audit trail, so leaving any out would keep the bug.
  Reviewed: Claude (refine), 2026-12-15
- Q-2 Should a self-made nomination be a new audited event (`Nominated`), or should `GamesOffered` itself become auditable? Settled: a new event. Making `GamesOffered` auditable would change what its live-count and sign-up handlers receive and would duplicate the proxy entry; only the new event leaves both unchanged.
  Reviewed: Claude (refine), 2026-12-15
- Q-3 Should the channel be a required parameter on every `INominate` method? Settled: required. A default could hide a missed caller and save a wrong Origin, which is this bug again.
  Reviewed: Claude (refine), 2026-12-15

## End-to-end scenarios
- `tests/E2E/NominationAuditTests.cs` (on the `AuditTrailCoverageTests` app): a club-link nomination, change, preferred mark and withdrawal, a signed-in one, one by a signed-in member through the club link for a name-only person, an organiser acting for a member, and the refusals, each listed on `/organiser/audit` with the right Actor, Origin and time (the item's own proof).
- `tests/E2E/AuditJourneyTests.cs`: the organiser reads the audit trail and filters it by night or person, so the new nomination rows show and filter.
- `tests/E2E/HostCallJourneyTests.cs`: hosting a game signed in (nominate, players, expansion, teaching, withdraw) still works with the channel now required.
- `tests/E2E/OpenLinkJourneyTests.cs`: a name-only person hosts through the club link and the account-holder refusal still holds.
- `tests/E2E/NominationSignsUpHostTests.cs`: a nomination still signs the host up, since `GamesOffered` is unchanged.
- `tests/E2E/ClubImportTests.cs`: an imported nomination gets one Import row with the importer as Actor.
- `tests/E2E/McpJourneyTests.cs`: nominating through MCP is signed in and `get_audit_log` returns it (parity unchanged).

## Spec

Working spec: `specs/54-the-audit-trail-misses-nominations-made/assessment.md` (the bug assessment the operator approves).

## Cause

Cause: The nominate and withdraw operations in Selection never learned about the channel. The services take no channel, so the open-link screen cannot say "club link". The nomination event is not audited at all, and the withdrawal event assumes SignedIn. Confidence: high (code evidence is direct; not run live).

The nominate and withdraw operations in Selection never learned about the channel. The services take no channel, so the open-link screen cannot say "club link". The nomination event is not audited at all, and the withdrawal event assumes `SignedIn`. Confidence: high (code evidence is direct; not run live).


## Proposed fix

Fix: Preferred: Thread a Channel through INominate the way VotesChanged does. Make GamesOffered auditable (or add an audited NominationMade event) that carries the actor and channel. Make NominationWithdrawn take its channel from the caller instead of fixing it to SignedIn. OpenLinkScreen passes Channel.OpenLink; signed-in callers pass SignedIn; organiser proxy actions keep Proxy. Apply the same channel to NominationChanged. Keep the NominatedForMember proxy entry from double-listing: either fold it into the new audited nomination event (Proxy channel) or leave the plain event unaudited when a proxy entry exists.

**Preferred**: Thread a `Channel` through `INominate` the way `VotesChanged` does. Make `GamesOffered` auditable (or add an audited `NominationMade` event) that carries the actor and channel. Make `NominationWithdrawn` take its channel from the caller instead of fixing it to `SignedIn`. `OpenLinkScreen` passes `Channel.OpenLink`; signed-in callers pass `SignedIn`; organiser proxy actions keep `Proxy`. Apply the same channel to `NominationChanged`. Keep the `NominatedForMember` proxy entry from double-listing: either fold it into the new audited nomination event (Proxy channel) or leave the plain event unaudited when a proxy entry exists.

**Alternatives**:
- Derive the channel in the audit handler from ambient request context. Smaller change, but hidden coupling, and workers and imports would be unreliable.
- Only change the withdrawal label and the nomination event. Fixes the issue's two symptoms but leaves `NominationChanged` inconsistent.

**Files likely to change**:
- `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs`
- `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs`
- `src/Hosts/GameKnights.Api/Screens/HostCallScreen.cs`
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`
- `src/Hosts/GameKnights.Api/Screens/ClubImport.cs` (import callers, `Channel.Import`)
- `src/Selection/README.md` and `src/Membership/README.md` if they list audited events
- `tests/E2E/AuditTrailCoverageTests.cs`

**Tests to add or update**:
- E2E in `AuditTrailCoverageTests`: club-link nomination is listed with channel OpenLink and the right actor and time.
- E2E: club-link withdrawal is listed as OpenLink, not SignedIn.
- E2E: signed-in nomination and withdrawal are listed as SignedIn; organiser proxy nomination appears once, as Proxy.
- Unit: `NominationChanged` over the club link reports OpenLink.


Design approved: not needed: no page changes; `/organiser/audit` already lists every audited event.

## Code check
Checked against `main` at 51e9975. Everything the spec asks for is unbuilt:
- Audited self-made nomination (`Nominated`): not built. `GamesOffered` is a plain event (`SelectionContracts.cs:169`), and the test site showed no row.
- Channel and actor on `INominate`: not built. No method takes a channel (`SelectionContracts.cs:98-115`).
- Withdrawal and change labelled with their real Origin: not built. Fixed to SignedIn or Proxy (`SelectionContracts.cs:183`, `:194`).
- Mark preferred audited: not built. No event is raised (`SelectionApplication.cs:316-328`).
- Club-link screen keeps the actor: not built. `var (_, channel)` (`OpenLinkScreen.cs:341`).
- Tests through the screens: not built. `AuditTrailCoverageTests.cs` has no nomination case.

## Docs updated
- selection: `docs/specs/selection/behaviour.md`: Every nomination, preferred mark, change and withdrawal is in the audit trail
- membership: `docs/specs/membership/behaviour.md`: Hosting is audited
- hosts: `docs/specs/hosts/README.md`: The club link's host call passes Selection who acts and how

## Docs reconciled
- docs/specs/: changed. `selection/behaviour.md` says every nomination, preferred mark, change and withdrawal is audited with who and how; `membership/behaviour.md` lists the hosting audit kinds; `hosts/README.md` says the club link, import and seeds pass the actor and channel. `rules.md` not needed: its Audit section already says every auditable change records how it was made. `lexicon.md` not needed: "Audit trail", "Origin" and "Club link" are unchanged.
- docs/guides/: not needed: no guide describes the host call's audit rows.
- src/Selection/README.md: changed: every `INominate` call names who acts and its channel, and the audit kinds.
- src/Hosts READMEs: not needed: no README under src/Hosts describes nomination auditing; `docs/specs/hosts/README.md` carries it.
- README.md (root): not needed: "Audit trail: organisers see who did what, when and how" already holds.
- `/speckit-analyze`: not applicable: a Bug item has no plan.md or tasks.md.

Slice reached: Step 1: Shows: `/organiser/audit` lists the new rows, made true by `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs` (audited events with actor and channel) and `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs` (`Nominated`, `NominationPreferred`, channel on withdrawn and changed). Screen: not needed: `/organiser/audit` already lists every audited event. API: `src/Hosts/GameKnights.Api/Screens/HostCallScreen.cs`, `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`, `src/Hosts/GameKnights.Api/Screens/ClubImport.cs`. MCP: not needed: `get_audit_log` already returns every audited event and the nominate tools call the signed-in operations. Data: not needed: the audit trail saves any `IAuditableEvent`; no table or column changes.

## Output done evidence
- Automated: unit 492/492, architecture 535/535 (parity included), API 88/88, and the item's E2E scenarios 28/28 (NominationAuditTests, AuditJourneyTests, HostCallJourneyTests, OpenLinkJourneyTests, McpJourneyTests), plus ClubImportTests, NominationSignsUpHostTests, HostAfterVotingTests, BallotJourneyTests and AuditTrailCoverageTests. NominationAuditTests failed before the fix (no Nominated row; withdrawal SignedIn) and passes after.
- By hand, run locally (Build.ps1 -Target Run, this branch at 0c9d0b2), no account: through the club link as Jo on Monday 4 January, nominated Azul, changed its players and teaching, withdrew it. Signed in as the organiser, `/organiser/audit` lists `Nominated`, `Nomination changed` and `Nomination withdrawn` for Jo with How "Club link"; before the fix (seen on an older build) the nomination had no row and the withdrawal said "Signed in".
- Not checked by hand: a signed-in member acting through the club link for a name-only person, and an organiser acting for a member; both are covered by NominationAuditTests through the HTTP API.
Confidence: 92%
Reasons:
- The fix is shown red before and green after by its own E2E tests, and every suite passes.
- The club-link path was run by hand end to end and the audit rows read correctly.
- Less than 100%: the two proxy paths were checked only through the API tests, not by hand.

## Feature check
- Club link host call (nominate, players, teaching, withdraw), desktop 1024 wide: works; matches the design (no page changed). Screenshot: `C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-fervent-lewin-e735e4\b726d2fb-d057-443f-8a82-632a24a0710e\tool-results\mcp-Claude_Browser-blob-1797361342611-mrrvi4.jpg`.
- `/organiser/audit` desktop: works, the new rows show with Who, How "Club link" and What; matches the design. Screenshot: `C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-fervent-lewin-e735e4\b726d2fb-d057-443f-8a82-632a24a0710e\tool-results\mcp-Claude_Browser-blob-1797361377910-h3ffo1.jpg`.
- `/organiser/audit` phone 375x812: works, the rows show as cards with "Club link"; matches the design. Screenshot: `C:\Users\MartinHinshelwoodNKD\.claude\projects\D--source-repos-BoardGameClub--claude-worktrees-fervent-lewin-e735e4\b726d2fb-d057-443f-8a82-632a24a0710e\tool-results\mcp-Claude_Browser-blob-1797361385286-isctnu.jpg`.
- The Kind filter lists the new "Nominated" kind. Seeded nominations now show as "Nominated" by "The app".
Confidence: 90%
Reasons:
- The host call and the audit page were used by hand on desktop and phone, and they match the design (no page changed).
- Less than 100%: checked on a local run, not yet on the deployed test site.