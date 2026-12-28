using System.Collections.Concurrent;
using CommerceLab.Application.Files;

namespace CommerceLab.Infrastructure.Integrations.Local;

/// <summary>Files in the memory of this process. They are gone after a restart.</summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, (byte[] Content, string ContentType)> _files = new(StringComparer.Ordinal);

    public async Task<bool> TrySaveAsync(string name, Stream content, string contentType, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        return _files.TryAdd(name, (buffer.ToArray(), contentType));
    }

    public Task<IReadOnlyList<StoredFile>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StoredFile>>(
            [.. _files.OrderBy(file => file.Key, StringComparer.Ordinal).Select(file => new StoredFile(file.Key, file.Value.Content.Length))]);

    public Task<StoredFileContent?> OpenAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(_files.TryGetValue(name, out var file)
            ? new StoredFileContent(new MemoryStream(file.Content, writable: false), file.ContentType)
            : null);
}
