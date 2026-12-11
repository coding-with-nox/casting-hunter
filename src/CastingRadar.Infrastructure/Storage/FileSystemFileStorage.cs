using CastingRadar.Application.Interfaces;

namespace CastingRadar.Infrastructure.Storage;

/// <summary>
/// Storage su filesystem. I file hanno come nome un GUID generato qui (mai il nome originale) e non hanno estensione:
/// non sono eseguibili ne' servibili direttamente. Le chiavi non-GUID sono rifiutate (nessun path traversal).
/// </summary>
public sealed class FileSystemFileStorage : IFileStorage
{
    private readonly string _root;

    public FileSystemFileStorage(string rootPath)
    {
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    private string? PathFor(string? key) =>
        Guid.TryParseExact(key, "N", out var g) ? Path.Combine(_root, g.ToString("N")) : null;

    public async Task<string> SaveAsync(Stream content, CancellationToken ct = default)
    {
        var key = Guid.NewGuid().ToString("N");
        var path = PathFor(key)!;
        var tmp = path + ".tmp";
        try
        {
            await using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                await content.CopyToAsync(fs, ct);
            File.Move(tmp, path);
        }
        catch
        {
            try { File.Delete(tmp); } catch (IOException) { }
            throw;
        }
        return key;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        if (path is null || !File.Exists(path)) return Task.FromResult<Stream?>(null);
        return Task.FromResult<Stream?>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true));
    }

    public Task DeleteAsync(string? key, CancellationToken ct = default)
    {
        var path = PathFor(key);
        if (path is not null)
        {
            try { File.Delete(path); } catch (IOException) { /* best effort: il file orfano non e' raggiungibile da alcuna versione */ }
        }
        return Task.CompletedTask;
    }
}
