# Web Push channel

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Q03 approves NameOnly opt-in after existing-name selection through club link; every explicitly enabled browser is independent. Revoke current device on sign-out/identity switch and remove expired endpoints, preserving other devices. Applicable night kinds follow per-kind preferences; no sign-in codes/email confirmation links. Permission/key acquisition is device-only, not an MCP command.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

Sends browser notifications (board 19) with Web Push: VAPID-signed requests to each browser's push service, the
payload encrypted with aes128gcm. The keys come from Key Vault (`WebPush--PublicKey`, `WebPush--PrivateKey`);
`Setup-Environment.ps1` makes them once. Without keys it makes a pair for the run, so local runs work.
