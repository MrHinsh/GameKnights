# Azure Blob backups

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Full recovery must preserve all application-owned state/files and test external key/authentication/storage dependency recovery. Secrets remain in approved stores. Default weekly Tuesday03:00 club-local/30days and maintenance/exact-name/pre-backup/readiness workflow belong to the owning use case, not this storage adapter. Existing code does not yet establish all amended outcomes.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

Keeps the club's backups in Azure Blob Storage: the container named by `Database__BackupContainer` on the account at `Storage__BlobEndpoint` (both public names, set by `infra/main.bicep`). It signs in with `DefaultAzureCredential`, so on App Service it uses the site's system-assigned managed identity, which `infra/main.bicep` gives Storage Blob Data Contributor on the `backups` container; there are no keys or connection strings. The host uses it when both settings are present, and a folder otherwise.
