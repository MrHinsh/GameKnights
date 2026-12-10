# Azure Blob backups

Keeps the club's backups in Azure Blob Storage: the container named by `Database__BackupContainer` on the account at `Storage__BlobEndpoint` (both public names, set by `infra/main.bicep`). It signs in with `DefaultAzureCredential`, so on App Service it uses the site's system-assigned managed identity, which `infra/main.bicep` gives Storage Blob Data Contributor on the `backups` container; there are no keys or connection strings. The host uses it when both settings are present, and a folder otherwise.
