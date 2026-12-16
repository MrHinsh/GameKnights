# Slice 1 design review — started 13 December 2026

**R01 and R02 visually approved 14 December 2026; R05, R19 and parts of R03 and R09 approved 15 December 2026 (bug #52); the rest await Martin's visual approval.** These candidates apply the [46 agreed decisions](../../archive/001-first-slice/decisions-2026-12-13.md) and preserve navigation C, theme roles, shared table cards and later accepted board changes. They are a separate review package, not an update to the original canvas's approval state. Original exports are preserved.

Open the [local gallery](http://127.0.0.1:5193/review/index.html). It pairs **1280×900 desktop** with **390×844 phone**, lets you switch SSBG/Neutral and open full-size designs. To restart locally:

```powershell
python docs/design-canvas/review-2026-12-13/serve.py --port 5193
```

The server binds loopback and serves only this review folder and existing shared web assets. The HTML is static design material: no app/API calls, account changes, sends, imports or restores. Illustrative fixtures use example.test addresses. Buttons only demonstrate local states. Design approval does not establish automated, real-service, native-print or physical-device acceptance.

## Approval inventory

Rows marked Pending remain **DRAFT**; R01 and R02 are approved as recorded below. Approval names the relevant ID and covers the listed phone/desktop layouts and states, subject to requested revisions. An accepted behaviour does not automatically approve a new layout.

| ID | Candidate / proposed change | Requirements and decisions | Approval |
|---|---|---|---|
| R01 | Always-visible numbered ranking with direct arrow/drag reordering, including three picks; compact Save/Cancel summary; transient multiselect | FR-016/018a/033/038c; V01/V02; preserve ranked/OK/teach behaviour | Approved by Martin 2026-12-14 |
| R02 | System-admin responsive cards, named add/remove confirmation and last-admin protection | Q19/Q20; FR-054a | Approved by Martin 2026-12-14 |
| R03 | Build-table analyses comparison integrated with T254 preview/adopt; Dashboard direct actions/year | FR-041; V07; Q01/Q46 | Dashboard page (`r03-dashboard.html`) approved by Martin 2026-12-15; the builder page (`r03-builder.html`) was not shown and stays Pending |
| R04 | Organiser audience → plain subject/Markdown body → preview → explicit send → outcomes | Q06–Q09; FR-028a | Pending |
| R05 | Name-only/account browser opt-in and revocation, per-kind/channel pairs and no-email state | Q02/Q03/Q22/Q23/Q37; FR-056a; V04 | Approved by Martin 2026-12-15 (`r05-notifications.html` and `r05-notifications-name-only.html`); bug #52 built the no-email state and copy, not yet the enabled-browsers list or the name-only page (they need API and MCP) |
| R06 | My account active/pending email, confirm/resend/clear/expired/no-SMTP states; optional BGG field | Q05/Q06/Q11; FR-027c | Pending |
| R07 | Members proxy person/night context for sign-up/nominate/picks; merge review and undo | FR-027/J28; F08 | Pending |
| R08 | First steps and night guide, plus public club-default guide; no technical tags | Q16–Q18; FR-062; revised35–36b | Pending |
| R09 | Complete series controls/end preview; discoverable scoped policy editor and target-four preference | Q01/Q21/Q46; FR-008/039/044a/046b | Policies page (`r09-policies.html`) approved by Martin 2026-12-15, with a Club → Series → This night trail added at the top; `r09-series.html` and `r09-night-control.html` were not shown and stay Pending |
| R10 | Stacked phase/reminder editor with independent timer/channels and manual-close state | Q02/Q37; FR-056 | Pending |
| R11 | Full recovery schedule/coverage/exact-name restore; maintenance, admin success/failure | Q04/Q14/Q15/Q28/Q29; FR-054b | Pending |
| R12 | Import preservation/errors/warnings/conflicts and portable export contact/count/version boundary | Q10/Q25–Q27/Q30/Q40–Q42; FR-052a/053a | Pending |
| R13 | Readable audit origin and redacted before/after; organiser-only expanded pair | Q34–Q36; FR-031a | Pending |
| R14 | Current-page unsaved shared-layout theme preview Save/Cancel | Q33; FR-051b | Pending |
| R15 | Email setup field/connection/authentication feedback and corrected enable/save/test wording | Q43; FR-051a | Pending |
| R16 | Deployment-managed provider readiness and setup guidance, no credential editor | Q12/Q45; FR-050a | Pending |
| R17 | Generic/tested-client assistant guides, examples and generated authorised searchable catalogue | Q38/Q39; FR-050a | Pending |
| R18 | A4 portrait printable selected-night tables/registrations with repeated table headers | FR-030; previously missing print board | Pending |
| R19 | Phone Stats tabs/year order and contained focus/tap date/count tooltip | FR-033; V05/V11 | Approved by Martin 2026-12-15 |
| R20 | Public welcome reading order/no banner/no public tabs; member home tile density and contact wording | Q31/Q32; board6b/23/23b; V08/V11 | Pending |
| R21 | Shared invalid-link, not-found and safe error states | FR-038a/038c; no previously dedicated approved boards | Pending |
| R22 | First organiser setup and used/invalid setup-link states | FR-035/036; previously no approved setup board | Pending |
| R23 | Name-claim card, relevant/zero suggestions, search, explicit confirmation and always-visible I’m new | Q13; FR-006a/J04 | Pending |
| R24 | Night header with meaningful/omitted estimate; existing-name selection before device opt-in | Q03/Q24/Q44/Q46; FR-055c/056a | Pending |

R01/R02/R03/R05/R08/R09/R11/R12/R20/R21/R23/R24 have companion states/pages in the gallery. Use Previous/Next to inspect them; approval of a row must include its companion pages, or explicitly exclude one. Others use expandable controls/dialogs to reveal review states. Gallery context describes exactly which are demonstrated versus specified; no hidden state is claimed approved. There are 40 illustrative views across 24 approval groups.

## Behaviour and state acceptance checklist

- R01: empty/one/three picks; numbered ranking always visible, direct arrow/drag reorder and removal, independently of configured K (three or thirty uses the same interaction); optional teaching outside sticky bar; Save/Cancel explicit; closed voting retains ranks with editing disabled. Game type multiselect closes on pointer leave after 400 ms (approved starting delay; implementation usability verification required), cancels closing on re-entry, closes on outside tap/click or Escape, and remains usable from the keyboard. Larger text and long game names cannot clip controls. Preserve privacy and withdrawal confirmation. Draft game cards/filtering remain illustrative, not evidence of product completeness.
- R02/R07: identify person and action before privileged/proxy/merge change; last admin protected; account personal settings absent from organiser proxy; manual merge and claim undo remain distinct and fully recoverable.
- R04: all/night/individual audiences; content and reachable/unreachable counts; safe Markdown/plain subject; no addresses; changing content/audience invalidates prior preview; explicit idempotent Send and honest queued/failure/unreachable outcomes. Channel recipient counts may overlap.
- R05/R06: no account required for eligible NameOnly device opt-in; independently enable phone and desktop; current-browser sign-out only; permission denied/unavailable/expired endpoint guidance; no confirmed email and pending/expired/cleared/confirmed replacement states; organiser receives status only.
- R08/R09/R10: current applicable mode and real/manual deadlines, fixed attendance first, stable IDs; series override preservation; policy settings/order freeze at opening, rule-owned data read into each immutable build snapshot; prefer-four never defeats game recommendations/limits or stronger policies; manual closes have no reminder timers.
- R11/R12: no overwrite/restore through history import, no anonymity claims/account ownership creation; full portable custom/BGG/history/config/contact fidelity; backup includes the non-portable identity/subscription/durable data and external recovery coverage. Exact-name server check independent of clickable button; maintenance until ready; no automatic broadcast.
- R13–R19: role/privacy-safe audit/catalogue/readiness, local-only unsaved preview, meaningful sanitised errors, actual A4/PDF pagination and clamped keyboard/tap tooltip. Responsive design is not proof of native permission, printer or physical-phone behaviour.

## Proposed implementation details for review — C01 (not yet approved)

The following values were not among Q01–Q46. They are **proposals**, presented explicitly so they cannot become accidental requirements. Accept/revise C01 separately before implementation:

| Concern | Proposed contract detail | Reason |
|---|---|---|
| Message content | Subject1–160 trimmed characters; body1–8000 characters; Markdown paragraphs/headings/lists/emphasis/code/safe http(s) links; no raw HTML, remote images or attachments | Bounded readable announcements and a testable sanitisation contract |
| Preview validity | 10minutes, bound to actor/content/authorised resolved audience/version; changes or new recipients require re-preview | Explicit intent without silently expanding a broadcast |
| Email confirmation | 24hour single-use token; store hash, bind pending address/version; invalidate on replacement/clear; resend no more than once/minute | Testable lifecycle without modifying sign-in identity |
| Export format | New output version2, read supported unversioned legacy shape as version1; document migration and reject unsupported future versions | Preserve old files while adding custom references/contact/settings |
| Recovery details | Confirm exact restore target/name, preflight dependency availability and backup integrity, pre-backup, maintenance, verified switch/readiness; resumable admin failure state and prevention of replayed external sends | Full recovery rather than database-copy success alone |

Approval is not requested for product deployment. After visual approval and a separate implementation instruction, the [completion plan](../../archive/001-first-slice/completion-plan.md) requires local built validation/independent review and Martin's local preview approval before push, then separately authorised publication/deployment and hosted acceptance.

### R01 approval record — 2026-12-14

Martin approved the revised desktop and phone visuals, including always-visible ranked picks, direct reordering at three picks, aligned Up/Down/Remove controls and multiselect dismissal. Applies to the presented populated/empty/voting-closed candidate states; does not approve unseen designs R02–R24 or certify implementation, native drag, pointer timing, accessibility or production acceptance. The 400 ms dismissal is the approved design starting point; verify its usability locally during implementation.

Approved candidate file fingerprints (SHA256; approval label updated to NEW without layout changes):

- `r01-picks.html`: `b301cb15d80dc8917ff8bc5e1cde4e1b54a4cf05d5dc3862c2af5dae60fadf72`
- `r01-picks-empty.html`: `30b51704145f6bebfd3e7b0fcc503db4710cac264bb8b8eb7b95583660ecb225`
- `r01-picks-closed.html`: `3467aa741a5ac50211b656fd90c01c0ff2968ae8ec1b23677de585918ba2b3d4`
- `r01-ranking.css`: `44f1f47857d64dd054b24e7897276c150c4d88cdd7e2d6f2e4d9d7818760697d`
- `r01-ranking.js`: `a86e0a61b486a5348b11da40dba11599892b30dba8bb1daa1f6d90d2b3450348`


### R02 approval record — 2026-12-14

Martin explicitly approved R02 phone and desktop designs: system-admin cards, named add/remove confirmation and last-admin guard. This records visual approval only; implementation and acceptance verification remain outstanding. R03–R24 remain pending.
