using System.Runtime.CompilerServices;
using System.Text;

namespace CastingRadar.Infrastructure.Connectors.Common;

public sealed record CsvReaderOptions
{
    public char Separator { get; init; } = ';';
    /// <summary>null = UTF-8 con rilevamento BOM. Per file non UTF-8 usare es. Encoding.Latin1.</summary>
    public Encoding? Encoding { get; init; }
    public bool HasHeader { get; init; } = true;
    /// <summary>Difesa da record anomali: oltre questo numero di caratteri lancia InvalidDataException.</summary>
    public int MaxRecordChars { get; init; } = 1_000_000;
    public bool SkipEmptyLines { get; init; } = true;
}

public sealed class CsvRecord(IReadOnlyList<string>? headers, IReadOnlyList<string> fields, long recordNumber)
{
    private Dictionary<string, int>? _index;

    public IReadOnlyList<string> Fields { get; } = fields;
    public IReadOnlyList<string>? Headers { get; } = headers;
    /// <summary>1-based, header escluso.</summary>
    public long RecordNumber { get; } = recordNumber;

    public string? this[int i] => i >= 0 && i < Fields.Count ? Fields[i] : null;

    /// <summary>Per nome colonna (case-insensitive). Colonna assente o cella vuota = null.</summary>
    public string? this[string column]
    {
        get
        {
            if (Headers is null) return null;
            _index ??= BuildIndex(Headers);
            return _index.TryGetValue(column, out var i) && i < Fields.Count && Fields[i].Length > 0 ? Fields[i] : null;
        }
    }

    private static Dictionary<string, int> BuildIndex(IReadOnlyList<string> headers)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Count; i++) d.TryAdd(headers[i].Trim(), i);
        return d;
    }
}

/// <summary>Lettore CSV RFC 4180 in streaming (virgolette, "" escape, newline dentro i campi). Separatore configurabile.</summary>
public static class CsvRecordReader
{
    public static async IAsyncEnumerable<CsvRecord> ReadAsync(
        Stream stream, CsvReaderOptions? options = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        options ??= new CsvReaderOptions();
        using var reader = new StreamReader(stream, options.Encoding ?? new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024, leaveOpen: true);

        var buf = new char[64 * 1024];
        var field = new StringBuilder();
        var fields = new List<string>();
        var inQuotes = false;
        var fieldWasQuoted = false;
        var pendingQuoteInQuotes = false; // visto '"' dentro virgolette: puo' essere escape o chiusura
        var recordChars = 0;
        IReadOnlyList<string>? headers = null;
        long n = 0;
        var pendingCr = false;

        CsvRecord? Finish()
        {
            fields.Add(field.ToString());
            field.Clear();
            var empty = fields.Count == 1 && fields[0].Length == 0 && !fieldWasQuoted;
            fieldWasQuoted = false;
            recordChars = 0;
            var current = fields.ToList();
            fields.Clear();
            if (empty && options.SkipEmptyLines) return null;
            if (options.HasHeader && headers is null)
            {
                headers = current.Select(h => h.TrimStart('\uFEFF').Trim()).ToList();
                return null;
            }
            n++;
            return new CsvRecord(headers, current, n);
        }

        int read;
        while ((read = await reader.ReadAsync(buf.AsMemory(), ct)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var c = buf[i];
                if (pendingCr)
                {
                    pendingCr = false;
                    if (c == '\n') continue; // CRLF gia' chiuso
                }
                if (++recordChars > options.MaxRecordChars)
                    throw new InvalidDataException($"Record CSV oltre {options.MaxRecordChars} caratteri");

                if (pendingQuoteInQuotes)
                {
                    pendingQuoteInQuotes = false;
                    if (c == '"') { field.Append('"'); continue; }
                    inQuotes = false; // era la chiusura: elabora c come carattere normale
                }

                if (inQuotes)
                {
                    if (c == '"') pendingQuoteInQuotes = true;
                    else field.Append(c);
                    continue;
                }

                if (c == '"' && field.Length == 0 && !fieldWasQuoted) { inQuotes = true; fieldWasQuoted = true; }
                else if (c == options.Separator) { fields.Add(field.ToString()); field.Clear(); fieldWasQuoted = false; }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r') pendingCr = true;
                    var rec = Finish();
                    if (rec is not null) yield return rec;
                }
                else field.Append(c);
            }
        }

        if (inQuotes && !pendingQuoteInQuotes)
            throw new InvalidDataException("CSV non valido: virgolette non chiuse a fine file");
        if (field.Length > 0 || fields.Count > 0 || fieldWasQuoted)
        {
            var rec = Finish();
            if (rec is not null) yield return rec;
        }
    }
}
