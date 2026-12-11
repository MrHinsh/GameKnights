# Backups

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
