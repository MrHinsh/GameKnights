# Web Push channel

Sends browser notifications (board 19) with Web Push: VAPID-signed requests to each browser's push service, the
payload encrypted with aes128gcm. The keys come from Key Vault (`WebPush--PublicKey`, `WebPush--PrivateKey`);
`Setup-Environment.ps1` makes them once. Without keys it makes a pair for the run, so local runs work.
