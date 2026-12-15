# Bug Assessment: Audit trail misses club-link nominations and mislabels withdrawals

- **Slug**: 54-the-audit-trail-misses-nominations-made
- **Created**: 2026-12-15
- **Source**: GitHub issue #54 (read with `gh issue view 54`, this repository; no external URL fetched)
- **Verdict**: valid
- **Severity**: medium

## Report (verbatim or summarized)

"The audit trail misses nominations made through the club link and mislabels withdrawals."
Steps: with the club link as a person with no account, add a name, Host games, nominate a game; withdraw it; open `/organiser/audit`.
Expected: both changes listed with actor, channel "club link", time (FR-031; SC-006: 100% of club-link changes are in the audit trail).
Actual (from the code): the nomination has no entry; the withdrawal is listed as made signed in. Reproduced on the deployed test site (see Reproduction).

## Symptom

A nomination made through the club link never reaches the audit trail, and a withdrawal reaches it labelled `SignedIn` whoever made it. Expected: every club-link change listed with channel `OpenLink`.

## Reproduction

1. Open the club link as a name-only person, nominate a game, then withdraw it.
2. As an organiser, open `/organiser/audit`.
3. Observe: no nomination row; the withdrawal row shows channel SignedIn.

Reproduced on: the deployed test site, 2026-12-15 16:12 UTC, through the club link in a browser with no account. A new name, "Audit Test 54", registered for Christmas Games Day, nominated Azul and withdrew it. `get_audit_log` for that night listed only `Registered` (OpenLink) and `NominationWithdrawn` with channel SignedIn. The nomination had no row.

## Suspected Code Paths

- `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:169` — `GamesOffered` is a plain `DomainEvent`, not `IAuditableEvent`, so nothing audits any nomination.
- `SelectionContracts.cs:172-179` — only `NominatedForMember` (organiser proxy) is audited, with a fixed `Channel.Proxy`.
- `SelectionContracts.cs:181-188` — `NominationWithdrawn.Channel` is hard-coded to `Channel.SignedIn`.
- `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs:278-283` — `NominateCoreAsync` raises `GamesOffered`, and `NominatedForMember` only when an organiser acts for another host.
- `SelectionApplication.cs:289-314` — `WithdrawAsync(nightId, nominationId, actor)` takes no channel.
- `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:98-103` — `INominate` has no channel parameter, so the club-link caller cannot pass one. By contrast, `VotesChanged` carries a `Channel` (`SelectionApplication.cs:215-227`).
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs:314-315` → `HostCallScreen.cs:191-193` (`WithdrawForAsync`) — the club-link path goes through the same call as the signed-in path; the channel is lost.
- `src/SharedKernel/GameKnights.SharedKernel/Events/DomainEvents.cs:11-19` — `Channel.OpenLink` exists.
- `NominationChanged` (`SelectionContracts.cs:194`) has the same shape: only `Proxy` or `SignedIn`, never `OpenLink`. The same defect affects player-range and expansion edits, and these are in scope (see Decisions).
- `SelectionApplication.cs:316-328`: `MarkPreferredAsync` raises no event, so it is never audited.
- `OpenLinkScreen.cs:341`: `var (_, channel)` throws the actor away and passes the host as the person acting.
- `HostCallScreen.cs:182-185`: an organiser withdrawing for a member is also labelled SignedIn.
- `tests/E2E/AuditTrailCoverageTests.cs` — no nomination or withdrawal case (0 matches).

## Root Cause Hypothesis

The nominate and withdraw operations in Selection never learned about the channel. The services take no channel, so the open-link screen cannot say "club link". The nomination event is not audited at all, and the withdrawal event assumes `SignedIn`. Confidence: high (code evidence is direct, and the bug was reproduced on the test site).

## Proposed Remediation

**Fix:** every `INominate` method takes the host and the actor separately, with a required `Channel`, as `IRegister` and `IRankOfferedGames` already do. What anyone may do does not change. Permission follows the shape of `Permissions.CheckAsync` (`GameNightsApplication.cs:46-70`):
  - Allowed when the actor is an organiser; or the channel is the club link and the host is a name-only person; or the actor is the host.
  - Otherwise refused as today: "not-yours", or "organisers-only" for nominating for a member.
  - An organiser's right to act after voting closes still comes from the actor.
- A nomination someone makes for themselves raises a new audited `Nominated` event with Actor and Channel. `GamesOffered` stays a plain event, so its live-count and sign-up handlers are unchanged.
- Nominating for someone else raises `NominatedForMember` only, with no second `Nominated` row.
- The Proxy rule is the one registration and votes use (`GameNightsApplication.cs:125`, `SelectionApplication.cs:213-215`): Proxy only when the actor is an organiser, is not the host, and the channel is not Import. Otherwise the channel passed is recorded. This applies to `Nominated`, `NominationWithdrawn`, `NominationChanged` and `NominationPreferred`.
- Which event a nomination raises:
  - a host for themselves: `Nominated` (SignedIn, or OpenLink through the club link);
  - an organiser for a member, signed in or through the club link: `NominatedForMember` only (Proxy);
  - a signed-in non-organiser through the club link for a name-only person: `Nominated`, OpenLink, with the signed-in person as Actor;
  - the import: `Nominated`, Channel Import, with the importer as Actor.
- Mark preferred raises an audited `NominationPreferred` event.
- Actor: the person signed in when there is one, otherwise the person named through the club link. `AsHostAsync` keeps the actor from `ActorForAsync` instead of throwing it away. The account-holder refusal is unchanged.
- The club import (`ClubImport.cs:778`) passes the host, the organiser who ran it as actor (as lines 245, 814 and 851 do), and `Channel.Import` (`behaviour.md:77`).
- The seeds (`SampleClub.cs:91`, `SheetClub.cs:185`) pass `Channel.System` with no actor.

**Alternatives rejected:**
- Working the channel out in the audit handler from the request: hidden coupling, and wrong for workers and the import.
- Fixing only the two symptoms in the issue: SC-006 requires every club-link change to be audited.
- Making `GamesOffered` auditable: it changes what its handlers receive and duplicates the proxy row.

**Files to change:**
- `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs`
- `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs`
- `src/Hosts/GameKnights.Api/Screens/HostCallScreen.cs`
- `src/Hosts/GameKnights.Api/Screens/OpenLinkScreen.cs`
- `src/Hosts/GameKnights.Api/Screens/ClubImport.cs`
- `src/Hosts/GameKnights.Host/Persistence/SampleClub.cs`
- `src/Hosts/GameKnights.Host/Persistence/SheetClub.cs`
- `src/Selection/README.md`, `docs/specs/selection/**`, `docs/specs/membership/behaviour.md` (hosting is audited)
- tests

**Tests:**
- Through `OpenLinkScreen` and the signed-in host call, not the use cases directly: nominate, change, withdraw and mark preferred. Each reads the audit trail back and checks Origin and Actor.
- An organiser withdrawing for a member is recorded as Proxy, and an organiser nomination for a member appears once, as Proxy.
- A signed-in non-organiser is refused on the for-member nominate and withdraw routes, and on changing another member's nomination.
- A signed-in non-organiser changes and withdraws a name-only person's nomination through the club link. It is allowed as today, and recorded as OpenLink with the signed-in person as Actor.
- A club import gives one Import row per nomination, with the importer as Actor.
- `AuditTrailCoverageTests` gains the same cases. Unit tests cover each event's channel.

## Risks & Considerations

- Changing `INominate` and the event shapes touches every caller (screen, API, MCP, import, tests); the API/MCP parity test must still pass.
- Outbox events already stored use the old shape. They are written with `JsonSerializerDefaults.Web`, which includes the computed `Channel` property, so an old `NominationWithdrawn` payload already carries `"channel"`. When it is read into the new constructor, that value binds to the new `Channel` parameter (SignedIn, the label it had). No migration is needed.
- Past withdrawals stay recorded as SignedIn: the audit trail is a record of what was saved, and AGENTS.md says nothing is lost.
- Double entries if `GamesOffered` becomes auditable alongside `NominatedForMember`.
- Any change to docs or spec wording (FR-031, SC-006) must reconcile the spec, plan, data model, contracts and tasks, then run `/speckit-analyze`.

## Decisions

All settled when the work package was approved (`item.md` Q-1 to Q-3):
- Every nomination edit is in scope: preferred, players, expansions, teaching, table teach and tutorial link. SC-006 requires all of them.
- A nomination for someone else appears once, as Proxy.
- Past rows are left as they are.
- A new `Nominated` event, and the channel is required on every `INominate` method.

## Assumptions

- Old outbox payloads still deliver with their old label. Not validated: inferred from the serializer options (`JsonSerializerDefaults.Web`, `OutboxDispatcher.cs:66`); not run. A unit test in the fix deserialises an old-shape payload to confirm it.
- The audit trail saves any `IAuditableEvent` without a new table. Validated: `WriteAuditTrail` (`MembershipApplication.cs:316`) handles every `IAuditableEvent` and builds the row with `AuditEntry.From` (`Membership.cs:148`).

## Permanent names

- `Nominated` and `NominationPreferred`: audit kinds, stored and filterable. Approved with the work package.

## Open Questions

None.