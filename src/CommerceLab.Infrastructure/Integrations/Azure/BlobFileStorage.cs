using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using CommerceLab.Application.Files;

namespace CommerceLab.Infrastructure.Integrations.Azure;

public sealed class BlobFileStorage(BlobServiceClient client) : IFileStorage
{
    private const string ContainerName = "files";

    private BlobContainerClient Container => client.GetBlobContainerClient(ContainerName);

    public async Task<bool> TrySaveAsync(string name, Stream content, string contentType, CancellationToken cancellationToken)
    {
        await Container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        try
        {
            await Container.GetBlobClient(name).UploadAsync(
                content,
                new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                },
                cancellationToken);
            return true;
        }
        catch (RequestFailedException exception) when (exception.ErrorCode == BlobErrorCode.BlobAlreadyExists)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<StoredFile>> ListAsync(CancellationToken cancellationToken)
    {
        var files = new List<StoredFile>();
        try
        {
            await foreach (BlobItem blob in Container.GetBlobsAsync(cancellationToken: cancellationToken))
            {
                files.Add(new StoredFile(blob.Name, blob.Properties.ContentLength ?? 0));
            }
        }
        catch (RequestFailedException exception) when (exception.ErrorCode == BlobErrorCode.ContainerNotFound)
        {
            // Nothing has been uploaded yet.
        }

        return files;
    }

    public async Task<StoredFileContent?> OpenAsync(string name, CancellationToken cancellationToken)
    {
        try
        {
            BlobDownloadStreamingResult download =
                await Container.GetBlobClient(name).DownloadStreamingAsync(cancellationToken: cancellationToken);
            return new StoredFileContent(download.Content, download.Details.ContentType);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return null;
        }
    }
}
