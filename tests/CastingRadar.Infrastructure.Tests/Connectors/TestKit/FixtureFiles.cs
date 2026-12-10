using System.Text;

namespace CastingRadar.Infrastructure.Tests.Connectors.TestKit;

/// <summary>Accesso alle fixture in <c>TestData/</c> (copiate nella cartella di output dal csproj).</summary>
public static class FixtureFiles
{
    public static string PathOf(string relativePath) =>
        Path.Combine(AppContext.BaseDirectory, "TestData", relativePath.Replace('/', Path.DirectorySeparatorChar));

    public static byte[] ReadBytes(string relativePath) => File.ReadAllBytes(PathOf(relativePath));

    public static string ReadText(string relativePath, Encoding? encoding = null) =>
        (encoding ?? Encoding.UTF8).GetString(ReadBytes(relativePath));
}
