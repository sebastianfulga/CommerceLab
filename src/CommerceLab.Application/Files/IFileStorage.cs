namespace CommerceLab.Application.Files;

public interface IFileStorage
{
    /// <returns>False when a file with that name already exists.</returns>
    Task<bool> TrySaveAsync(string name, Stream content, string contentType, CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredFile>> ListAsync(CancellationToken cancellationToken);

    /// <returns>Null when there is no such file. The caller disposes the content.</returns>
    Task<StoredFileContent?> OpenAsync(string name, CancellationToken cancellationToken);
}

public sealed record StoredFile(string Name, long Size);

public sealed record StoredFileContent(Stream Content, string ContentType);
