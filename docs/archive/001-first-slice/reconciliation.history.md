# Historical reconciliation — 11 December 2026

Non-normative prior evidence; current status is in [reconciliation.md](reconciliation.md).



The following text is retained as history. Its “open” statuses and validation refer to that earlier revision and are superseded on answered subjects by the table above.

# Slice 1 documentation reconciliation — 2026-12-11

This is a documentation change against the latest explicitly approved decisions. It does not
approve a new feature, change code, mark an implementation gap complete or waive acceptance.
The source revision inspected was `937ad18`; existing CSS and test changes are outside this change.

## Acceptance checklist

| Requirement for this change | Owning documents | Preserved constraint | Evidence |
|---|---|---|---|
| R1: reconcile the platform | design, constitution, plan, READMEs | Apply the already approved Auth0/SMTP/SQLite/App Service choices; preserve the core principles | Constitution technology section and plan section 2 agree with design Technology choices |
| R2: reconcile notification scope | spec, data model, contracts, Notifications README | Browser Web Push is Slice 1; default channels and accountless opt-in are not silently approved | FR-056 agrees with Assumptions; RQ-01 and RQ-03 remain open |
| R3: reconcile STV compatibility | design, FR-019b, plan, contracts, STV README | Apply the approved T254 rule; do not mutate ballots or lower acceptance criteria | OK-mark ballots cannot preview/use STV; ranked-only switch remains allowed |
| R4: reconcile account identity | design, spec, data model, plan, People READMEs | Provider/subject identity; separate notifications email; retain explicit test-only prelinks | Earlier same-email rules marked superseded; NM-39 proposals remain proposals |
| R5: reconcile admin access and naming | design, spec, plan, contracts, Membership/Hosts READMEs | System admin alone authorises import/export; preserve unresolved naming choice and whole-club export fidelity | J21/J22 and page rows agree with current contracts; RQ-04 remains open |
| R6: distinguish decisions from delivery | tasks, journey table, READMEs | Preserve SC-001–008, J17 withdrawal and J31/J32 exclusions; never infer acceptance from code or task ticks | Read-only speckit-analyze, Markdown link/diff checks and independent review |

## Current decision precedence

- `docs/archive/design.md` is primary. The latest explicitly approved dated decision for a subject wins
  over its earlier description. Mark superseded descriptions rather than treating them as active
  alternatives. An implementation fact or recommendation is not an approval.
- Auth0, SMTP configured in the app, SQLite everywhere and always-on Linux App Service B1 are
  the chosen platform (design Technology choices; plan section 2). The constitution's technology
  wording is reconciled to those decisions; its five core principles remain unchanged.
- Browser Web Push and email are Slice 1 channels (FR-056/NM-25). Lead times 12h, 5h and 1h are
  approved. Default channels remain open. Existing account-only subscription contracts do not
  establish an approved name-only subscription journey.
- T254's approved 2026-12-11 compatibility rule supersedes ignore-OK STV wording: show STV with
  a reason and refuse preview/adoption when collected ballots contain OK marks. A ranked-only
  night can switch after voting closes. The low-rank warning remains nonblocking.
- FR-027b/T251 identifies an account by Auth0 provider and subject, never email. A notifications
  email is separate, optional and member-editable; verified first-sign-in email supplies its
  initial value when present. No automatic same-email account join is authorised by this baseline.
  FR-038d's private test-scenario prelinks are the explicit exception, not a production rule.
- Import and export require the system-admin role, not an additional organiser role (NM-38,
  approved 2026-12-11). The import tool-name choice remains open. Whole-club export must preserve
  non-BGG games and their references too; missing representation is a contract/delivery gap.
- Policies inherit until changed and freeze for a night when it opens (FR-044a). Later default
  changes do not silently rewrite that night's policy settings. The organiser may change that night.
- Board 22 v3 is approved. NM-39's email-confirmation and organiser-visibility proposals are not
  approved merely because its design is approved. Boards 35–36b/NM-40 still gate new guidance.
- Approval, implementation, local test pass, deployed verification and operator acceptance are
  separate states. SC-008 excludes withdrawn J17 and explicitly later J31/J32. New approved Stats
  additions T249/T253 are not the organiser-published yearly summary deferred to release 4.

## Decisions still needed from Martin

The detailed record remains [plan.md, section 9](plan.md#9-needs-martin). Do not turn a source-code
default, a proposal or an embedded board `[TBD]` into a product decision.

| ID | Decision still needed | Existing authority / limits |
|---|---|---|
| RQ-01 | Which channels should each 12h/5h/1h reminder use by default: email, browser, or both? | NM-25; lead times and configurability are already decided |
| RQ-02 | What schedule, time of day and retention should a new deployment use for backups? | NM-26/NM-38; SSBG Tuesday/30 days is not automatically the product default. Current daily/30-day/03:00 UTC behaviour is implementation only |
| RQ-03 | Should name-only members be able to opt into browser notifications through the club link? | FR-056 rationale suggests a reach problem, but existing subscription contracts require an account. If yes, its device consent, remembered identity and preference journey needs approval |
| RQ-04 | Rename `import_club_data` to `import_club_history`, or approve the built name? | NM-38; do not rename code or claim either name newly approved in this reconciliation |
| RQ-05 | Must a changed notifications email be confirmed before use, and may organisers see it? | NM-39(a)/(b); provider/subject identity, separate email and board 22 v3 approval are settled |
| RQ-06 | Approve guidance boards 35–36b and resolve close times, fixed first step, source tags and night-guide route | NM-40/T250; guidance must come from chosen extension points and snapshots |
| RQ-07 | When do BGG username / own want-to-play additions become mandatory for Slice 1 acceptance? | NM-31/NM-34 retain that scope question; host want-to-play counts are already Slice 1 |
| RQ-08 | Resolve remaining board details and later extension-point choices | Remaining NM-32/NM-38 details (for example audit wording, theme preview and restore-time site behaviour); NM-41's two-option release sequencing and second sign-in option. Broad board approval does not answer embedded TBDs |
| RQ-09 | Should sign-in-provider setup be exposed in the System admin area? | Design System admin area still leaves this open; the BGG token stays deployment/Key Vault configuration |
| RQ-10 | Does changing the club's policy order reorder an already-open night's frozen list? | FR-044a says both that a night freezes its policies and that order is always the club's. Preserve the approved freeze and flag this narrower ordering interaction instead of choosing it implicitly |

RQ-08 includes the still-open details recorded in NM-32/NM-38: Welcome banner and anonymous
phone tabs; audit kind/channel wording, before/after detail and keep-apart entries; theme preview
and remaining phone views; email error wording; import scenario identification and problem lists;
export counts/file naming; restore-time notices/site pause; system-admin self-removal/confirmation;
assistant-specific instructions/tool listing; Collection card actions and custom-game mechanism
filter treatment; non-reminder browser-message eligibility; and unapproved builder choices in
NM-38 (ending a series with existing nights, sign-out forgetting remembered club access, small
attendance estimates and same-first-name disambiguation). Game-type indexing is an agreed
requirement; any remaining proposal to accept a weaker implementation is not approval to weaken it.
Earlier recommendations do not
decide them. The scope/routes/navigation questions explicitly answered in those rows are closed.

## Delivery gaps, not new decisions

- Implement the identity contract wherever code still joins accounts by verified email.
- Extend the import/export shape for custom games and their current-night references; do not
  redefine “whole club” to excuse omission.
- Implement required organiser proxy screens, series controls and table-analysis screens once
  their designs permit them; do not mark the journeys accepted from API/MCP existence alone.
- Reconcile old task implementation notes against revision-specific evidence before marking
  them complete. The old compliance report is historical, not a current acceptance report.
- Historical Vote Stats replay (T079/SC-005), deployed phone/desktop checks and the measured
  parallel-run criteria remain required. This documentation change supplies none of that evidence.

## Validation record

Passed: Markdown target-link checks across the 22 changed documents, changed-line whitespace
checks against HEAD, and targeted checks for the superseded platform, STV, push, admin-access and
board-approval rules. Independent exact-diff review found three remaining active conflicts; all
were corrected and rechecked. The scoped read-only `speckit-analyze` outcome has no blocking
contradiction for R1–R6. This is not an exhaustive constrained-field/task-citation audit and no
coverage percentage is claimed. No product-code test pass, deployment or push is claimed.
