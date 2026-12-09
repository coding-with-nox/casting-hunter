using System.Text;
using CastingRadar.Infrastructure.Connectors.Common;

namespace CastingRadar.Infrastructure.Tests.Connectors.Common;

public class CsvRecordReaderTests
{
    private static MemoryStream Utf8(string s, bool bom = false) =>
        new(bom ? [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(s)] : Encoding.UTF8.GetBytes(s));

    private static async Task<List<CsvRecord>> ReadAll(Stream s, CsvReaderOptions? o = null)
    {
        var list = new List<CsvRecord>();
        await foreach (var r in CsvRecordReader.ReadAsync(s, o)) list.Add(r);
        return list;
    }

    /// <summary>Stream che restituisce al massimo N byte per Read: forza i confini di chunk.</summary>
    private sealed class TrickleStream(byte[] data, int chunk) : Stream
    {
        private int _pos;
        public long BytesRead => _pos;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => data.Length;
        public override long Position { get => _pos; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(Math.Min(count, chunk), data.Length - _pos);
            Array.Copy(data, _pos, buffer, offset, n);
            _pos += n;
            return n;
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task Reads_header_and_rows_with_default_semicolon()
    {
        var recs = await ReadAll(Utf8("cig;importo\nA1;100\nB2;200\n"));
        Assert.Equal(2, recs.Count);
        Assert.Equal(["cig", "importo"], recs[0].Headers);
        Assert.Equal(["A1", "100"], recs[0].Fields);
        Assert.Equal("B2", recs[1]["cig"]);
        Assert.Equal(1, recs[0].RecordNumber);
        Assert.Equal(2, recs[1].RecordNumber);
    }

    [Fact]
    public async Task Configurable_separator()
    {
        var recs = await ReadAll(Utf8("a,b\n1,2\n"), new CsvReaderOptions { Separator = ',' });
        Assert.Equal(["1", "2"], recs.Single().Fields);

        var tab = await ReadAll(Utf8("a\tb\n1\t2\n"), new CsvReaderOptions { Separator = '\t' });
        Assert.Equal(["1", "2"], tab.Single().Fields);
    }

    [Fact]
    public async Task Wrong_separator_yields_single_column()
    {
        var recs = await ReadAll(Utf8("a;b\n1;2\n"), new CsvReaderOptions { Separator = ',' });
        Assert.Single(recs.Single().Fields);
        Assert.Equal("1;2", recs.Single().Fields[0]);
    }

    [Fact]
    public async Task Quoted_fields_with_separator_quotes_and_newlines()
    {
        const string csv = "id;desc\n1;\"con ; separatore\"\n2;\"dice \"\"ciao\"\"\"\n3;\"riga1\nriga2\"\n4;\"riga\r\ncrlf\"\n";
        var recs = await ReadAll(Utf8(csv));
        Assert.Equal(4, recs.Count);
        Assert.Equal("con ; separatore", recs[0]["desc"]);
        Assert.Equal("dice \"ciao\"", recs[1]["desc"]);
        Assert.Equal("riga1\nriga2", recs[2]["desc"]);
        Assert.Equal("riga\r\ncrlf", recs[3]["desc"]);
    }

    [Fact]
    public async Task Escaped_quote_at_end_of_field_and_empty_quoted_field()
    {
        var recs = await ReadAll(Utf8("a;b\n\"x\"\"\";\"\"\n"));
        var r = recs.Single();
        Assert.Equal("x\"", r.Fields[0]);
        Assert.Equal("", r.Fields[1]);
        Assert.Null(r["b"]); // cella vuota = null per nome
    }

    [Fact]
    public async Task Quote_in_middle_of_unquoted_field_is_literal()
    {
        var recs = await ReadAll(Utf8("a;b\nab\"c;d\n"));
        Assert.Equal("ab\"c", recs.Single().Fields[0]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public async Task Handles_all_line_endings(string eol)
    {
        var recs = await ReadAll(Utf8($"a;b{eol}1;2{eol}3;4{eol}"));
        Assert.Equal(2, recs.Count);
        Assert.Equal(["3", "4"], recs[1].Fields);
    }

    [Fact]
    public async Task Last_record_without_trailing_newline_is_returned()
    {
        var recs = await ReadAll(Utf8("a;b\n1;2"));
        Assert.Equal(["1", "2"], recs.Single().Fields);
    }

    [Fact]
    public async Task Trailing_separator_yields_empty_last_field()
    {
        var recs = await ReadAll(Utf8("a;b\n1;\n"));
        Assert.Equal(["1", ""], recs.Single().Fields);
    }

    [Fact]
    public async Task Skips_empty_lines_by_default_and_keeps_them_when_configured()
    {
        const string csv = "a;b\n1;2\n\n3;4\n";
        Assert.Equal(2, (await ReadAll(Utf8(csv))).Count);

        var kept = await ReadAll(Utf8(csv), new CsvReaderOptions { SkipEmptyLines = false });
        Assert.Equal(3, kept.Count);
        Assert.Equal([""], kept[1].Fields);
    }

    [Fact]
    public async Task Quoted_empty_value_is_not_an_empty_line()
    {
        var recs = await ReadAll(Utf8("a\n\"\"\n"));
        Assert.Single(recs);
        Assert.Equal([""], recs[0].Fields);
    }

    [Fact]
    public async Task Without_header_first_row_is_data_and_names_do_not_resolve()
    {
        var recs = await ReadAll(Utf8("1;2\n3;4\n"), new CsvReaderOptions { HasHeader = false });
        Assert.Equal(2, recs.Count);
        Assert.Null(recs[0].Headers);
        Assert.Null(recs[0]["a"]);
        Assert.Equal("2", recs[0][1]);
    }

    [Fact]
    public async Task Header_only_file_yields_no_records()
    {
        Assert.Empty(await ReadAll(Utf8("a;b\n")));
        Assert.Empty(await ReadAll(Utf8("")));
    }

    [Fact]
    public async Task Indexer_by_name_is_case_insensitive_and_missing_column_is_null()
    {
        var r = (await ReadAll(Utf8(" Cig ;Importo\nA1;5\n"))).Single();
        Assert.Equal("A1", r["CIG"]);
        Assert.Equal("5", r["importo"]);
        Assert.Null(r["inesistente"]);
        Assert.Null(r[7]);
        Assert.Null(r[-1]);
    }

    [Fact]
    public async Task Short_row_missing_columns_resolve_to_null()
    {
        var r = (await ReadAll(Utf8("a;b;c\n1\n"))).Single();
        Assert.Equal("1", r["a"]);
        Assert.Null(r["c"]);
    }

    [Fact]
    public async Task Utf8_bom_is_stripped_from_first_header()
    {
        var r = (await ReadAll(Utf8("cig;x\nA;1\n", bom: true))).Single();
        Assert.Equal("cig", r.Headers![0]);
        Assert.Equal("A", r["cig"]);
    }

    [Fact]
    public async Task Default_encoding_is_utf8_with_accents()
    {
        var r = (await ReadAll(Utf8("nome\nCittà di Perugia – Teatro è\n"))).Single();
        Assert.Equal("Città di Perugia – Teatro è", r["nome"]);
    }

    [Fact]
    public async Task Non_utf8_encoding_latin1_is_decoded_when_configured()
    {
        var bytes = Encoding.Latin1.GetBytes("denominazione;comune\nFondazione Teatro è così;Perù\n");
        var recs = await ReadAll(new MemoryStream(bytes), new CsvReaderOptions { Encoding = Encoding.Latin1 });
        Assert.Equal("Fondazione Teatro è così", recs.Single()["denominazione"]);
        Assert.Equal("Perù", recs.Single()["comune"]);
    }

    [Fact]
    public async Task Latin1_bytes_read_as_utf8_do_not_throw_but_are_replaced()
    {
        // Documenta il comportamento senza Encoding esplicito: byte non UTF-8 -> U+FFFD, nessuna eccezione.
        var bytes = Encoding.Latin1.GetBytes("a\nPerù\n");
        var r = (await ReadAll(new MemoryStream(bytes))).Single();
        Assert.Contains('�', r["a"]!);
    }

    [Fact]
    public async Task Chunk_boundaries_do_not_break_crlf_or_escaped_quotes()
    {
        var csv = "id;desc\r\n1;\"a \"\"q\"\" b\"\r\n2;\"x\r\ny\"\r\n3;fine\r\n";
        var bytes = Encoding.UTF8.GetBytes(csv);
        for (var chunk = 1; chunk <= 5; chunk++)
        {
            var recs = await ReadAll(new TrickleStream(bytes, chunk));
            Assert.Equal(3, recs.Count);
            Assert.Equal("a \"q\" b", recs[0]["desc"]);
            Assert.Equal("x\r\ny", recs[1]["desc"]);
            Assert.Equal("fine", recs[2]["desc"]);
        }
    }

    [Fact]
    public async Task Streams_without_loading_the_whole_file()
    {
        var sb = new StringBuilder("id;v\n");
        for (var i = 0; i < 400_000; i++) sb.Append(i).Append(";valore-").Append(i).Append('\n');
        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        Assert.True(bytes.Length > 5_000_000);

        var stream = new TrickleStream(bytes, 16 * 1024);
        await foreach (var r in CsvRecordReader.ReadAsync(stream))
        {
            Assert.Equal("0", r["id"]);
            Assert.True(stream.BytesRead < 1_000_000, $"letti {stream.BytesRead} byte al primo record");
            break;
        }
    }

    [Fact]
    public async Task Large_file_is_fully_enumerated()
    {
        var sb = new StringBuilder("id;v\n");
        for (var i = 0; i < 50_000; i++) sb.Append(i).Append(";x\n");
        var n = 0L;
        await foreach (var r in CsvRecordReader.ReadAsync(Utf8(sb.ToString()))) n = r.RecordNumber;
        Assert.Equal(50_000, n);
    }

    [Fact]
    public async Task Stream_is_left_open()
    {
        var ms = Utf8("a\n1\n");
        await ReadAll(ms);
        Assert.True(ms.CanRead);
    }

    [Fact]
    public async Task Record_longer_than_limit_throws_InvalidDataException()
    {
        var csv = "a\n" + new string('x', 200) + "\n";
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ReadAll(Utf8(csv), new CsvReaderOptions { MaxRecordChars = 100 }));
    }

    [Fact]
    public async Task Limit_applies_to_multiline_quoted_record_not_to_the_whole_file()
    {
        // Molti record corti sotto il tetto: nessun errore.
        var many = "a\n" + string.Concat(Enumerable.Repeat("0123456789\n", 1000));
        Assert.Equal(1000, (await ReadAll(Utf8(many), new CsvReaderOptions { MaxRecordChars = 50 })).Count);

        // Un campo tra virgolette con newline interni che supera il tetto: errore.
        var runaway = "a\n\"" + string.Concat(Enumerable.Repeat("riga\n", 100)) + "\"\n";
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            ReadAll(Utf8(runaway), new CsvReaderOptions { MaxRecordChars = 100 }));
    }

    [Fact]
    public async Task Unterminated_quote_at_eof_throws_InvalidDataException()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAll(Utf8("a;b\n1;\"mai chiusa\n2;3\n")));
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in CsvRecordReader.ReadAsync(Utf8("a\n1\n"), null, cts.Token)) { }
        });
    }
}
