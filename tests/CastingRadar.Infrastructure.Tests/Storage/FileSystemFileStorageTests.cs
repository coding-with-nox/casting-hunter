using CastingRadar.Infrastructure.Storage;

namespace CastingRadar.Infrastructure.Tests.Storage;

public sealed class FileSystemFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"files-tests-{Guid.NewGuid():N}");
    private readonly FileSystemFileStorage _storage;

    public FileSystemFileStorageTests() => _storage = new FileSystemFileStorage(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { /* best effort */ }
    }

    private static MemoryStream Bytes(params byte[] b) => new(b);

    [Fact]
    public async Task Save_returns_a_guid_key_and_stores_the_file_directly_under_the_root_without_extension()
    {
        var key = await _storage.SaveAsync(Bytes(1, 2, 3));

        Assert.True(Guid.TryParseExact(key, "N", out _));
        var files = Directory.GetFileSystemEntries(_root);
        var only = Assert.Single(files);
        Assert.Equal(Path.Combine(Path.GetFullPath(_root), key), only);
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(only));
    }

    [Fact]
    public async Task Each_save_gets_a_distinct_key_and_leaves_no_temp_files()
    {
        var a = await _storage.SaveAsync(Bytes(1));
        var b = await _storage.SaveAsync(Bytes(2));
        Assert.NotEqual(a, b);
        Assert.DoesNotContain(Directory.GetFiles(_root), f => f.EndsWith(".tmp"));
    }

    [Fact]
    public async Task Read_returns_the_saved_content()
    {
        var key = await _storage.SaveAsync(Bytes(9, 8, 7));
        await using var s = await _storage.OpenReadAsync(key);
        Assert.NotNull(s);
        using var ms = new MemoryStream();
        await s!.CopyToAsync(ms);
        Assert.Equal(new byte[] { 9, 8, 7 }, ms.ToArray());
    }

    [Fact]
    public async Task Read_of_unknown_key_returns_null()
    {
        Assert.Null(await _storage.OpenReadAsync(Guid.NewGuid().ToString("N")));
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("..\\secret")]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("12345678-1234-1234-1234-123456789012")] // GUID col formato D: ammesso solo N
    public async Task Non_guid_keys_are_rejected_for_read_and_delete(string key)
    {
        Assert.Null(await _storage.OpenReadAsync(key));
        await _storage.DeleteAsync(key); // nessuna eccezione
    }

    [Fact]
    public async Task Path_traversal_cannot_reach_files_outside_the_root()
    {
        var outside = Path.Combine(Path.GetTempPath(), $"outside-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(outside, "secret");
        try
        {
            var rel = Path.Combine("..", Path.GetFileName(outside));
            Assert.Null(await _storage.OpenReadAsync(rel));
            await _storage.DeleteAsync(rel);
            Assert.True(File.Exists(outside));
        }
        finally { File.Delete(outside); }
    }

    [Fact]
    public async Task Delete_removes_the_file_and_is_idempotent()
    {
        var key = await _storage.SaveAsync(Bytes(1));
        await _storage.DeleteAsync(key);
        Assert.Empty(Directory.GetFiles(_root));
        Assert.Null(await _storage.OpenReadAsync(key));
        await _storage.DeleteAsync(key);
        await _storage.DeleteAsync(null);
    }

    [Fact]
    public async Task Cancelled_save_leaves_no_partial_file()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _storage.SaveAsync(Bytes(1, 2), cts.Token));
        Assert.Empty(Directory.GetFiles(_root));
    }
}
