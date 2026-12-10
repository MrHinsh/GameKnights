using Azure.Identity;
using Azure.Storage.Blobs;
using GameKnights.Membership.Contracts;

namespace GameKnights.Membership.Backups.AzureBlob;

/// <summary>
/// Backups kept in Azure Blob Storage (T195): the container named by Database:BackupContainer on the account at
/// Storage:BlobEndpoint, reached with the site's managed identity (Storage Blob Data Contributor; no keys).
/// </summary>
public sealed class AzureBlobBackupStore(BlobContainerClient container) : IBackupStore
{
    public AzureBlobBackupStore(Uri blobEndpoint, string containerName)
        : this(new BlobServiceClient(blobEndpoint, new DefaultAzureCredential()).GetBlobContainerClient(containerName))
    {
    }

    public async Task SaveAsync(string name, Stream content, CancellationToken ct) =>
        await container.GetBlobClient(name).UploadAsync(content, overwrite: true, ct);

    public async Task<IReadOnlyList<StoredBackup>> ListAsync(CancellationToken ct)
    {
        var list = new List<StoredBackup>();
        await foreach (var blob in container.GetBlobsAsync(cancellationToken: ct))
        {
            list.Add(new StoredBackup(blob.Name, blob.Properties.ContentLength ?? 0));
        }

        return list;
    }

    public async Task<Stream?> OpenAsync(string name, CancellationToken ct)
    {
        var blob = container.GetBlobClient(name);
        return await blob.ExistsAsync(ct) ? await blob.OpenReadAsync(cancellationToken: ct) : null;
    }

    public async Task DeleteAsync(string name, CancellationToken ct) =>
        await container.GetBlobClient(name).DeleteIfExistsAsync(cancellationToken: ct);
}
