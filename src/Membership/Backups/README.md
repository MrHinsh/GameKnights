# Backups

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Required new default: weekly Tuesday03:00 in club timezone, retained30days, configurable. Restore stays clickable with inline exact-name feedback and server enforcement, pre-backup, maintenance/no normal writes through readiness, recoverable failure and admin completion report; no automatic member broadcast. Complete recovery preserves all app state/files and tests external Key Vault/authentication/key/storage recovery.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

The club's data must never be lost. Backups are copies of the whole club database, taken on a schedule, by a system admin on the Backups page (`/admin/backups`), and automatically before every restore.

## What choosing it decides

Where the copies are kept. The deployment chooses; the schedule, the list, taking one now and restoring are the same whichever is used (Membership's `ManageBackups`, behind the `IBackupStore` and `IClubDatabase` ports in `GameKnights.Membership.Contracts`).

## How the choices differ

Azure Blob Storage keeps the copies off the web app, in the deployment's `backups` container, reached with the site's managed identity. Without it (local runs and tests) the host keeps them in a folder next to the SQLite file (`club.db.backups`, or `Backups:Folder`); that store and the SQLite copy live in `GameKnights.Host/Persistence/Backups.cs`.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [AzureBlob](AzureBlob/README.md) | Keeps backups in an Azure Blob Storage container, through the site's managed identity. | Built |
