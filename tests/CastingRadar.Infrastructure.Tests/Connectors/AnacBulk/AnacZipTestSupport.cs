using System.IO.Compression;
using System.Text;

namespace CastingRadar.Infrastructure.Tests.Connectors.AnacBulk;

/// <summary>Costruisce in memoria lo zip che ANAC pubblica (una voce CSV): nessun file binario nel repository.</summary>
internal static class AnacZipTestSupport
{
    public static byte[] Zip(string csv, string entryName = "dati.csv", Encoding? encoding = null)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Fastest);
            using var s = entry.Open();
            var bytes = (encoding ?? new UTF8Encoding(false)).GetBytes(csv);
            s.Write(bytes, 0, bytes.Length);
        }
        return ms.ToArray();
    }

    public static byte[] ZipOfEntries(params (string Name, string Content)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries)
            {
                var e = zip.CreateEntry(name);
                using var s = e.Open();
                var b = Encoding.UTF8.GetBytes(content);
                s.Write(b, 0, b.Length);
            }
        return ms.ToArray();
    }
}
