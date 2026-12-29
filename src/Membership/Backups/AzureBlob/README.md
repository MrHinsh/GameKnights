# Azure Blob backups

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Keeps the club's backups in Azure Blob Storage: the container named by `Database__BackupContainer` on the account at `Storage__BlobEndpoint` (both public names, set by `infra/main.bicep`). It signs in with `DefaultAzureCredential`, so on App Service it uses the site's system-assigned managed identity, which `infra/main.bicep` gives Storage Blob Data Contributor on the `backups` container; there are no keys or connection strings. The host uses it when both settings are present, and a folder otherwise.
