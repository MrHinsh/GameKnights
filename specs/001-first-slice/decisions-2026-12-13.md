# Slice 1 decisions — 13 December 2026

These are Martin's explicit answers Q01–Q46 in this chat. They are decision provenance, integrated into the unified design/spec; they are not a second requirement set, implementation claims or blanket visual approval. Later explicit answers override earlier recommendations. The original audit examined `97d33a7`; this reconciliation starts from `295fdf1`. Product implementation status is tracked separately; the pre-existing staged CSS is excluded from the documentation commit.

The [completion plan](completion-plan.md) sequences delivery. [Review designs](../../docs/design-canvas/review-2026-12-13/README.md) have R01/R02 approved, with R03–R24/C01 pending. Existing approved designs remain authoritative except for these explicit behavioural changes; a design candidate is not approved because its requirements are agreed.

## Approved decisions and traceability

| Q | Decision | Requirement / owner | Delivery task |
|---|---|---|---|
| 01 | An opened night keeps its captured policy order; organisers may explicitly change that night. Later club order changes do not silently reorder it. | FR-044a; Seating | T258 |
| 02 | Scheduled-close reminders default to 12h, 5h and 1h, each email plus browser, respecting preferences; no reminders for manual closes. | FR-056; Selection configuration / Notifications delivery | T259 |
| 03 | Name-only participants may explicitly enable notifications on every browser they use. Each browser selects their existing name through the club link, then subscribes; no pairing code/account requirement. | FR-056a; GameNights access / Notifications subscriptions | T260 |
| 04 | New-club backup default: weekly Tuesday, 03:00 in the club's time zone, retain 30 days; configurable. | FR-054; Membership Backups | T264 |
| 05 | Confirm replacement notification email before activation. Keep the previous confirmed address active until confirmation unless explicitly removed. A verified first-sign-in address counts as confirmed. Without an active confirmed address, no email delivery. | FR-027b/027c; People | T261 |
| 06 | Organisers see email availability/delivery status, not addresses, and cannot edit another person's settings. Organisers can message everyone or individuals. | FR-027c/028a; People visibility / Notifications | T261, T262 |
| 07 | Messaging audiences: all club members, everyone attending a selected night, or selected individuals. | FR-028a; Notifications use case, owning-module recipient queries | T262 |
| 08 | Organiser messages default to email plus every enabled browser; respect preferences. Preview reachable/unreachable counts without revealing addresses. | FR-028a/056a; Notifications | T262 |
| 09 | Message subject is plain text; body is Markdown (Martin's explicit amendment). Preview audience and rendered content before Send; no attachments initially. Render safely without executable HTML. | FR-028a; Notifications | T262 |
| 10 | Canonical MCP name `import_club_history`; temporarily retain `import_club_data` as a deprecated alias calling the same use case. No removal date is assumed; removal requires a later compatibility decision. | FR-052; import composition / MCP | T257 |
| 11 | Slice 1 must support setting one's own BGG username; it is not mandatory for participation. A personal want-to-play list requires a BGG username and remains later scope. Existing host want-to-play counts remain Slice 1. | FR-007, M110/M114/M115; People / Library | T267 |
| 12 | Sign-in configuration stays deployment-managed. Admin shows readiness and setup guidance, not editable provider credentials. | FR-050a; host authentication composition | T266 |
| 13 | Claim suggestions: zero to five relevant eligible names; name search and “I'm new” always available. Never force unrelated matches. | FR-006a; People | T256 |
| 14 | Restore stays clickable. Empty/wrong club name produces inline feedback; UI and server permit restoration only on an exact match. Avoid the previous immediate-click timing race. | FR-054; Membership Backups | T264 |
| 15 | During restore show maintenance and block normal use/writes until restoration and readiness checks succeed. | FR-054b; recovery host adapter / Membership workflow | T264 |
| 16 | Newcomer guidance starts with attendance, marked complete if already joined. Subsequent steps come from chosen extensions and the night snapshot. | FR-062; GameNights attendance / Selection guidance | T265 |
| 17 | Technical “from:” source tags are hidden from all product users; retain provenance in design/review evidence. | FR-062; guidance presentation | T265 |
| 18 | Night guide page: `/n/{link}/nights/{nightId}/how`, using existing stable night identity/access. Club guide remains `/how-it-works`. Times come from actual settings; manual phases say “until an organiser closes it”. | FR-062; guidance composition | T265 |
| 19 | A system admin may remove their own role only while another remains; immediately revoke Admin access and return to normal home. Last-admin safety is atomic under concurrent requests. | FR-054a; Membership | T263 |
| 20 | Confirm both adding and removing system admins, identifying the person and exact change. Explicit intent also applies to API/MCP; server authorisation/audit remains mandatory. | FR-054a; Membership | T263 |
| 21 | Ending a series previews affected nights, cancels future nights with no sign-ups and preserves nights with sign-ups for explicit organiser handling. Stop generating new occurrences; preserve history. | FR-009; GameNights | T256 |
| 22 | Sign-out clears both sign-in and remembered club access on the current browser, returning to public welcome; other browsers unaffected. | FR-055e; host access composition | T260 |
| 23 | Sign-out disables that browser's notification subscription, not the participant's other subscriptions. Switching person on a shared browser cannot retain previous-person delivery. | FR-055e/056a; Notifications / host access composition | T260 |
| 24 | Public views use first names; surname initials appear only for collisions. Use one privacy-aware display policy across attendance, picks and tables. Organiser views may show authorised full names. | FR-032; People display contract | T267 |
| 25 | History import creates name-only members, never sign-in ownership or account roles. Imported contact data cannot bind an identity; normal sign-in/claim rules apply. | FR-052; People / import composition | T257 |
| 26 | Import makes no anonymity claim. Show factual file contents, counts and validation results; do not infer privacy from example-looking names or addresses. | FR-052; import presentation | T257 |
| 27 | Portable export includes profiles, notification addresses and preferences, excluding sign-in bindings, browser subscriptions and deployment secrets. Imported addresses require confirmation before activation; backup is distinct and includes everything needed for recovery. | FR-053/054b; owning-module export contracts | T257, T264 |
| 28 | Full recovery covers all application-owned data/files, account bindings, subscriptions and durable state, plus a tested procedure for external Key Vault, authentication and storage dependencies. Secrets stay in their approved stores; portable export is not a backup. | FR-054b; Membership / host recovery adapters | T264 |
| 29 | Restore uses maintenance notices and an admin completion report, with no automatic member broadcast. An organiser may explicitly send one after recovery. | FR-054b; Membership / Notifications | T264 |
| 30 | Portable filename `<club>-YYYY-MM-DD-HHmmssZ.json` in UTC; explicit format version. | FR-053; export composition | T257 |
| 31 | No separate welcome banner in Slice 1; use club logo and configured welcome content. | FR-001e/038; Membership / shared layout | T267 |
| 32 | Public phone tabs hidden until remembered club-link access or sign-in. Thereafter show only authorised destinations; navigation never grants access. | FR-055; shared layout | T267 |
| 33 | Selecting a theme previews the current page/shared layout locally in that browser. Save applies club-wide; Cancel reverts. No unsaved global mutation. | FR-051; host theme presentation / Membership setting | T266 |
| 34 | Readable audit labels with actor, time, subject and origin (screen/API/MCP); owning capabilities emit structured facts. | FR-031a; Membership audit projection | T263 |
| 35 | Expand relevant before/after facts, redacting sensitive values. Capture at change time, not by reconstructing from current state. No notification addresses/secrets in organiser audit views. | FR-031a; owning capabilities / Membership audit | T263 |
| 36 | Audit list says keep-apart pair added/removed; only authorised organisers may expand names. Public seating explanations never reveal pairs. | FR-031a/046; Seating / Membership audit | T263 |
| 37 | Enabled browsers may receive all applicable night-notification kinds, with per-kind/channel preferences. Not sign-in codes or email-confirmation links. | FR-028/056a; Notifications | T259, T260 |
| 38 | Generic MCP connection guide plus client-specific walkthroughs only for clients actually tested in acceptance. | FR-050a; host assistant page | T266 |
| 39 | Concise assistant examples plus expandable/searchable catalogue generated from registered tool contracts and filtered by caller authorisation. | FR-050a; host / MCP discovery | T266 |
| 40 | History import adds missing data, preserves existing values and club settings, reports conflicts. It is not replacement/restore. | FR-052; import composition / owning modules | T257 |
| 41 | Group errors/warnings with affected sections/records and explanations. Errors block import; warnings explain skipped/preserved data. Same structured results through screen/API/MCP. | FR-052; shared import use case | T257 |
| 42 | Export previews counts by section and included/excluded-data summary, generated from the exact export document. Counts are not completeness proof. | FR-053; export composition | T257 |
| 43 | Email setup gives actionable field errors and safe connection/authentication failures from structured adapter categories. No credentials/raw exceptions returned. | FR-051a; Notifications | T266 |
| 44 | Header shows an explicitly labelled table-size estimate only with enough attendance for a meaningful calculation, from applicable night configuration. Never promise seats. | FR-055c/046b; GameNights query / Seating preference | T267, T268 |
| 45 | Development sign-in does not count as the second production-capable sign-in option. Deliver the second real option in feature 002, preserving release sequencing. | FR-040, NM-41; People SignIn | T267 |
| 46 | Prefer tables of four for estimates and automatic seating, respecting game-supported/recommended player counts and stronger policies. Configurable soft preference, frozen for the night; organiser retains final say. The host counts once in four. | FR-046b; Seating policy | T268 |

## Explicit limitations and remaining approvals

- These answers do not approve unseen screens. The review gallery includes proposed desktop/phone designs for messaging, proxy actions, analyses, guidance, print and changed responsive/admin/account surfaces.
- Existing architecture/data defects remain delivery work; this record does not mark old task checkboxes as acceptance evidence.
- Later History/Collection refinements and release-2 extension choices remain outside Slice 1. No new collection/request/sale features are inferred from these answers.
- Local build and phone/desktop verification, independent review and Martin's local preview approval precede any push. Push, PR creation and deployment each retain their explicit authorisation boundaries. Hosted/real-data SC-001–008 acceptance follows controlled authorised deployment; local preview is not a waiver.
- No new numeric input-length limits, retention periods beyond those chosen, or Markdown dialect are silently approved here. Proposed contract details in the review package are labelled separately; existing canonical constraints remain in force.
