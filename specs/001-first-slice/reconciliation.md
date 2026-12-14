# Slice 1 reconciliation — 14 December 2026

Martin explicitly authorised updating the specification, design and completion plan with all answers Q01–Q46, followed by showing remaining designs before product fixes. [Decision ledger](decisions-2026-12-13.md) records those answers; [completion plan](completion-plan.md) owns delivery ordering; [review gallery](../../docs/design-canvas/review-2026-12-13/README.md) records approved R01/R02 and pending R03–R24/C01.

## Current decision status

| Register | Status after this chat | Remaining gate |
|---|---|---|
| RQ-01 | Closed Q02: 12h/5h/1h each Email+Browser, respecting preferences; no manual-close reminders | Reminder configuration visuals/implementation |
| RQ-02 | Closed Q04: weekly Tuesday03:00 club-local/30days, configurable | Backup/recovery implementation/rehearsal |
| RQ-03 | Closed Q03/Q22/Q23/Q37: eligible name-only multi-browser opt-in; select existing name on each browser; current-browser revocation on sign-out | Device/preference visuals and secure owning implementation |
| RQ-04 | Closed Q10: canonical import_club_history with temporary deprecated old alias | Contract/code rename and compatibility evidence |
| RQ-05 | Closed Q05/Q06: pending contact confirmation; prior active until replaced/removed; organiser status only | Revised account states and implementation |
| RQ-06 | Behaviour closed Q16–Q18: attendance first, hidden source tags, real/manual times, stable night-ID route | Guidance visual approval; not approved by these answers alone |
| RQ-07 | Closed Q11: optional own BGG entry is required capability; own want-to-play later and requires username; host counts stay Slice1 | Verify current capability and preserve release boundary |
| RQ-08 | Slice1 behaviour closed Q13–Q15/Q19–Q44/Q46; details in ledger. Later History/Collection choices remain later | Revised desktop/phone designs and implementation-level policy proposals; later-release decisions not Slice1 blockers |
| RQ-09 | Closed Q12: deployment-managed providers; Admin readiness/guidance only | Safe readiness design/API/MCP |
| RQ-10 | Closed Q01: frozen night policy order, explicit organiser changes permitted | Freeze settings/order and test parent changes |
| NM-41 | Q45: Development does not count; second production sign-in feature002 | Release2 second-option sequencing stays later |
| New messaging | Q06–Q09: all/night/individual audiences; plain subject/Markdown body; reviewed safe send to email/all enabled browsers | New approved visual design and complete owner/API/MCP delivery |
| New target-four preference | Q44/Q46: configurable snapshotted soft target, game bounds/recommendations and stronger policies win; organiser final say | Design/policy implementation, not just existing estimate |

## Scope, preservation and verification

- This change edits documentation and draft review assets only. Martin's pre-existing staged app.css is preserved, as are all old task implementation ticks and all original canvas exports. R01/R02 are approved in the repository register; other candidates stay DRAFT. Original canvas exports are preserved as provenance, not claimed refreshed.
- Spec, plan, data model, four contract documents, tasks T255–T271, quickstart and affected root/src READMEs are reconciled. Existing code still has identity/series/export/architecture/platform and responsive defects; documentation does not fix them.
- Verification for this change is the read-only speckit-analyze pass, local Markdown/link/scope/decision traceability checks, rendered gallery inspection and fresh independent review. Its final result is recorded in [analysis-2026-12-14.md](analysis-2026-12-14.md); do not reuse the older historical validation below as evidence for this revision.
- Approved documentation is integrated, validated, independently reviewed and committed before the next design is shown. Local built preview approval must precede separately authorised push; PR/deployment consent remains separate. Hosted CI and real-data/physical-device/pilot SC-001–008 gates remain. No acceptance criterion is waived.


## Canonical-document acceptance

- One current design and one current specification: approved requirements are integrated into their owning sections; historical clarification/checklist/reconciliation transcripts are explicitly non-normative. Decision IDs remain traceable without acting as competing override rules.
- R01/R02 are visually approved. R03–R24/C01 remain pending. Document commits do not mark code tasks complete or satisfy hosted acceptance.
- The approved workflow is integrate → reconcile supporting documents → validate → independent review → commit → next design. No push/deploy is authorised. Martin’s staged CSS remains excluded.
