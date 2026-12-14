# Slice 1 completion plan — 13 December 2026

Status: **documentation and proposed designs only; product fixes not started**. This plan supersedes the older proposed remaining-work order in tasks.md and the local audit's preliminary recommendations. [Martin's 46 decisions](decisions-2026-12-13.md) are the acceptance baseline alongside spec/design/constitution. [Review register](../../docs/design-canvas/review-2026-12-13/README.md): R01/R02 visually approved; R03–R24/C01 pending. Implementation and acceptance remain separate gates.

## Starting evidence

Audit revision `97d33a7c6f6ee7961c1f3b18b0568c725e06f995`, plus Martin's pre-existing staged shared CSS (SHA256 `9E4D550C1D4CE327B870663CFC7DE5F8BBAD5B988436722748AB29253FE64C73`). Preserve it. Current checkout is main; do not create/switch a branch or PR without explicit consent. Martin authorises reconciling, validating, independently reviewing and committing approved documentation now and after each subsequent design approval. Product fixes remain on hold; push, PR creation and deployment require separate consent. Preserve unrelated staged changes.

The prior normal build passed 467 unit, 3 property and 520 architecture tests (990 total). Local E2E: 279 passed, 1 failed, 1 skipped; the reproduced failure is an old import-warning assertion, not demonstrated lost tables. Integration: 43 passed, 4 errors (two SQL/Aspire fixture startup and two cleanup failures). Those are historical audit results, **not new results for this document change or proof of acceptance**. Local logs/screens remain ignored audit artifacts.

Populated local audit: 43 attendees/33 nominations; Points proposal seated 40 at 13 tables, was adopted/published and closed phases. SMTP off, recorded BGG stub: “40 told” is not real delivery evidence. Primary screens were compared at 1280×900 desktop and 390×844 phone, with targeted 375/641/768 checks. Theme colours as built are accepted; narrower column acceptance is specific to Build tables. Exported boards lack their original support renderer, so no pixel-golden claim was made.

## Known gaps requiring delivery

| ID | Gap / owner | Acceptance evidence / task |
|---|---|---|
| F01 | People auto-links verified email despite provider+subject requirement; old test protects it | Distinct identities sharing email remain distinct; inspect existing wrongly linked data before agreed remediation; T256 |
| F02 | Web series edit omits and clears configured strategy/table overrides; controls incomplete | Configure via API/MCP, edit name in web, preserve untouched settings; approved complete editor; T256 |
| F03 | Whole-club export drops custom games/references and schedule overrides | Semantic mixed-data export fidelity; portable profile/contact/preferences boundary; compatible additive import separately; T257 |
| F04/F05 | Proxy journey and proposal analyses lack required human surfaces | Approved designs then complete reachable UI/API/MCP; T269/T270 |
| F06 | Required indexed game-type storage missing | Indexed query evidence, not a waiver; T267 |
| F07/V01/V02 | Phone picks clips Remove and covers games; teaching helper contrast ~1:1 in both themes | R01 revised 2026-12-14 approved by Martin: always-visible ranks and reordering even at three picks; transient multiselect; internal-container, long-content, keyboard/touch/contrast verification; T094/T095/T269 |
| F08 | Manual merge undo promised but implemented undo is claim-only | Preserve approved reversible merge behaviour; full module restoration tests; T256 |
| F09/F10 | Historical replay, privacy/axe/load and real success evidence incomplete | T077/T078/T079/T081/T082 and SC gates; T271 |
| F11 | AppHost/integration still SQL despite SQLite decision; startup/outbox diagnostics | Normal local SQLite workflow, meaningful durable tests and clean readiness; T255 |
| F12 | Scheduled reminder config lacks designed UI and per-reminder channels | Config snapshot/contracts/defaults 720/300/60 Email+Browser, no manual-close sends; T259 |
| A01 | Cross-module use-case calls, ignored registration refusal, handler/inbox ownership mismatch | Owning transaction/event boundaries; refusal/retry/restart/idempotency tests; T258 |
| A02 | Selection ignores night mode override; Seating reads live default; policy settings fallback live (rule data is intentionally read at proposal build) | Freeze mode/default sets/order/settings; parent configuration mutations do not change open night; capture live rule data in each immutable proposal input; T258 |
| A03 | Central phase/message/concrete strategy knowledge and incomplete rename/seams | Mode/strategy-owned contracts and contributor tests; T258/T259 |
| V03/V05 | Phone system-admin email/actions unreadable; first Stats tooltip clips left | R02 approved / R19 pending, with both-theme boundary/large-text checks; T263/T269 |
| V04/V07 | No-email notification state missing; false organiser-edit copy; Dashboard lacks intended CTA | R03/R05/R06; correct navigation/privacy/help and parity; T261/T269 |
| V08/V09/V10 | Restore/claim behaviour reconciled by decisions; full scoped policies lack discoverable links | Implement Q13/Q14 and linked club→series→night editors, including reset; old picker already has a reset action; T256/T264/T269 |

## Dependency-ordered packages

| Package | Work / owner | Exit evidence and gate |
|---|---|---|
| P0 — unified approved baseline | T255–T271 requirements mapping; R01/R02 approved; review remaining designs R03–R24. Decisions Q01–Q46 closed; later-release choices stay later. | This documentation change passes consistency/link checks and independent review. After each approval, integrate it into canonical sections, reconcile related artifacts, validate and independently review, then commit before showing the next candidate. |
| P1 — trustworthy local platform | T255: Host/AppHost/persistence/integration composition; SQLite everywhere; stale E2E assertion fixed semantically; outbox/readiness/migration/restart diagnostics resolved. | Documented local command runs normally; relevant suites green; migrated copied database and durable retries verified. Keep meaningful tests, not only retire failing fixtures. |
| P2 — identity and preservation | T256/T257: provider+subject only, claim threshold and full merge undo, series non-destructive edits/end preview; complete portable document/additive import. | Exact negative identity case; inspect prior links without automatic destructive correction; untouched web settings survive; semantic custom/BGG/current/history/config/contact round trip into compatible target; old file support and privacy/audit tests. |
| P3 — architecture and frozen execution | T258/T259: module command/effect/inbox ownership, explicit refusals, mode-owned phases, strategy messages/guidance and snapshots, frozen policy settings/order. (T268, the optional "prefer tables of at least N" policy, moved out of slice 1 on 2026-12-14.) | Change parent defaults/order after opening; original configuration stays stable. Read current rule-owned data at each build into an immutable proposal input; later data changes never mutate that existing proposal. Replay/restart exactly-once local effects; no central concrete strategy business rules. |
| P4 — notification/contact journeys | T260–T262: accountless multi-browser opt-in, per-kind/channel preferences, current-browser sign-out revocation, pending email confirmation, organiser safe Markdown messaging with preview/delivery report. | Phone and desktop independently subscribed; both receive eligible events, only signed-out browser stops. Contact addresses hidden from organisers/audit. Preview cannot authorise arbitrary recipients; stale preview/idempotency/Markdown safety tested; no device credential in MCP. |
| P5 — administration and recovery | T263/T264/T266: confirmed atomic admin-role changes, redacted audit, backup local-time/defaults/full recovery/maintenance, unsaved theme preview, actionable SMTP errors, provider readiness and generated authorised assistant catalogue. | Last-admin concurrent removal refused; self-removal loses privileges immediately; exact-name restore remains enforced; recoverable failure/readiness tests; full backup vs portable export distinction; external key/config dependency recovery rehearsed. |
| P6 — complete designed human surfaces | T265/T267/T269/T270: guidance, required username support, indexed types, scoped policy navigation, responsive fixes, proxy, proposal analyses, approved print, claim/arrival/no-access and first-setup designs R20–R24. Some can run alongside P4/P5 after owning contracts and designs are ready. | Each required action is reachable through app links, with UI/API/MCP equivalence or explicit device-only exemption. All approved board states verified locally, no direct page colour/font. |
| P7 — local acceptance candidate | T271: normal suites + E2E/integration/architecture/parity; T077 privacy; T078 accessibility; T079 historical exact replay; T081 ~50 voters/10min/pages<1s; T082 every quickstart scenario recorded. | Both themes, 375/390 and breakpoints, larger text, keyboard/touch, long/error/empty states and actual print/PDF pagination. Fresh independent review against exact diff. Use approved private input for local `Test-GoLive.ps1` rehearsal; no private data in tracked files. |
| P8 — Martin's local approval | Present built local candidate and evidence, desktop/phone, after required checks/review. | **Explicit local approval before push.** Recheck changed evidence after revisions. Local approval is not push/deploy consent. |
| P9 — separately authorised publication | Authorised exact-scope local commit; explicit push consent; single agreed task branch/PR, consent before creating/replacing PR; hosted CI on exact revision. | Report committed/pushed/hosted-CI states separately. Deploy only on separate explicit consent and pre-deployment gates. No manual Azure environment cleanup. |
| P10 — hosted and real-life acceptance | Controlled authorised deployment; real Auth0/BGG/SMTP/Web Push, persistent keys, backup/storage/recovery, physical phone/desktop, all in-scope journeys and SC metrics. | Record exact hosted revision/data/config and outcomes. No local sample can replace these gates. |

Dependencies: P2 preservation fixes need not wait on unrelated visual TBDs. P3 rule-order decision is now resolved; do not erase the already-existing inherited snapshot when correcting live fallback defects. Recovery snapshots retain subscriptions/identities that portable import intentionally excludes. Designs are approved before building their screen; code fixes remain a separate work instruction.

## Unchanged success criteria

| Criterion | Required evidence |
|---|---|
| SC-001 | First-time accountless participant registers and votes from club link in <60s on phone. |
| SC-002 | Organiser publishes for about 50 participants in <20min against their self-timed sheet baseline. |
| SC-003 | ≥80% register and vote for two consecutive parallel-run weeks. |
| SC-004 | Every parallel-run week completes nominate→vote→build→publish without sheet fallback. |
| SC-005 | Each game's historical Vote Stats points exactly match at confirmed 3/2/1/0.5 values. |
| SC-006 | 100% of club-link changes, proxy actions and organiser overrides appear in audit. |
| SC-007 | App rated at least as easy as sheet in monthly three-question poll. |
| SC-008 | All in-scope deployed journeys manually used with real data on phone/desktop and their E2E test passes. J17 withdrawn; J31/J32 later. J30 own BGG support remains in scope; personal want-to-play is later. New messaging/notification moments also require their parity and acceptance evidence. |

## Remaining approvals and bounded design details

1. R01/R02 are approved. Obtain remaining visual approval per [R03–R24](../../docs/design-canvas/review-2026-12-13/README.md), including both widths and listed interaction states. User answers approved behaviour, not these unseen layouts.
2. Proposed implementation-level values (confirmation token expiry/resend rate, message length/Markdown subset and stale-preview lifetime) must be specified and reviewed before implementation. Do not silently impose invented numeric limits while reconciling this document.
3. Later History/Collection actions/filter choices and release-2 second-option sequencing remain explicit later decisions, not missing Slice 1 requirements. The second production sign-in is feature 002; Development does not count.

Confidence: high for the recorded decisions and targeted audit defects; medium for total completeness before the required implementation, visual and real-service acceptance evidence exists.
