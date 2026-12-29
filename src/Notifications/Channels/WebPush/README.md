# Web Push channel

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Sends browser notifications (board 19) with Web Push: VAPID-signed requests to each browser's push service, the
payload encrypted with aes128gcm. The keys come from Key Vault (`WebPush--PublicKey`, `WebPush--PrivateKey`);
`Setup-Environment.ps1` makes them once. Without keys it makes a pair for the run, so local runs work.
When a push service answers that a subscription is gone, that browser's subscription is removed; the person's other browsers keep theirs.
