using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using CastingRadar.Application.Connectors;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Connectors.AnacBulk;

/// <summary>
/// Lettura in streaming del CSV contenuto in uno zip ANAC gia' scaricato in un file temporaneo
/// (<see cref="IPoliteFetcher.DownloadToTempFileAsync"/>). Difese: il file temporaneo e' sempre cancellato
/// (DeleteOnClose), la voce non viene mai estratta su disco (il nome della voce non e' mai usato come percorso),
/// tetto ai byte decompressi contati durante la lettura (non ci si fida della dimensione dichiarata, zip bomb),
/// tetto al numero di voci. Errori di zip/CSV = ConnectorException(Parse).
/// </summary>
internal static class AnacZipCsv
{
    private const int MaxEntries = 20;

    public static async IAsyncEnumerable<CsvRecord> ReadAsync(
        string tempPath, long maxUncompressedBytes, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var file = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous | FileOptions.SequentialScan);

        ZipArchive zip;
        ZipArchiveEntry entry;
        try
        {
            zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count > MaxEntries)
                throw new ConnectorException(ConnectorFailureKind.Parse, $"Zip con troppe voci ({zip.Entries.Count})");
            entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && e.Length > 0)
                ?? throw new ConnectorException(ConnectorFailureKind.Parse, "Zip senza voce CSV");
            if (entry.Length > maxUncompressedBytes)
                throw new ConnectorException(ConnectorFailureKind.Parse,
                    $"CSV decompresso oltre il tetto ({entry.Length} > {maxUncompressedBytes} byte)");
        }
        catch (InvalidDataException ex)
        {
            throw new ConnectorException(ConnectorFailureKind.Parse, "Zip non valido", ex);
        }

        using (zip)
        {
            await using var raw = entry.Open();
            await using var limited = new LimitedReadStream(raw, maxUncompressedBytes);
            await using var e = CsvRecordReader.ReadAsync(limited, new CsvReaderOptions { Separator = ';' }, ct)
                .GetAsyncEnumerator(ct);
            while (true)
            {
                bool has;
                try { has = await e.MoveNextAsync(); }
                catch (InvalidDataException ex) { throw new ConnectorException(ConnectorFailureKind.Parse, $"CSV non valido: {ex.Message}", ex); }
                if (!has) yield break;
                yield return e.Current;
            }
        }
    }

    /// <summary>Colonne obbligatorie presenti nell'header (deriva di schema = Parse).</summary>
    public static void RequireColumns(CsvRecord first, string fileLabel, params string[] columns)
    {
        var headers = first.Headers ?? [];
        var missing = columns.Where(c => !headers.Contains(c, StringComparer.OrdinalIgnoreCase)).ToList();
        if (missing.Count > 0)
            throw new ConnectorException(ConnectorFailureKind.Parse,
                $"{fileLabel}: colonne attese mancanti ({string.Join(", ", missing)}): schema non riconosciuto");
    }

    public static string? Clean(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        var t = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length == 0 ? null : t;
    }

    /// <summary>MAIUSCOLO -> Title Case (it-IT); testo gia' misto invariato. Placeholder "N.A." = null.</summary>
    public static string? Title(string? s)
    {
        var c = Clean(s);
        if (c is null || c is "N.A." or "N.A") return null;
        var it = CultureInfo.GetCultureInfo("it-IT");
        return c.Any(char.IsLower) ? c : it.TextInfo.ToTitleCase(c.ToLower(it));
    }

    /// <summary>Stream che lancia ConnectorException(Parse) oltre il tetto di byte letti.</summary>
    private sealed class LimitedReadStream(Stream inner, long max) : Stream
    {
        private long _total;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) =>
            Count(await inner.ReadAsync(buffer, ct));
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int Count(int n)
        {
            _total += n;
            if (_total > max)
                throw new ConnectorException(ConnectorFailureKind.Parse, $"CSV decompresso oltre il tetto di {max} byte");
            return n;
        }
    }
}
