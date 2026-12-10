using System.Text.RegularExpressions;

namespace CastingRadar.Infrastructure.Tests.Connectors.Foundation;

/// <summary>Utility per i test architetturali: ricerca nel codice sorgente (commenti e stringhe escluse).</summary>
internal static partial class SourceScan
{
    public static string RepoRoot { get; } = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CastingRadar.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("CastingRadar.slnx non trovato risalendo da " + AppContext.BaseDirectory);
    }

    public static IEnumerable<string> CSharpFiles(string relativeDir) =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot, relativeDir), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    /// <summary>Rimuove commenti // e /* */ e il contenuto dei letterali stringa (i token vietati sono identificatori).</summary>
    public static string StripCommentsAndStrings(string code) => CommentsAndStrings().Replace(code, m =>
        m.Value.StartsWith('/') ? (m.Value.StartsWith("//") ? "" : " ") : "\"\"");

    public static bool ContainsIdentifier(string code, string identifier) =>
        Regex.IsMatch(StripCommentsAndStrings(code), $@"\b{Regex.Escape(identifier)}\b");

    // Ordine: raw string """...""", verbatim @"...", normale "...", char '...', commenti di blocco e di riga.
    [GeneratedRegex(
        "\"\"\"[\\s\\S]*?\"\"\"|@\"(?:[^\"]|\"\")*\"|\"(?:\\\\.|[^\"\\\\\\r\\n])*\"|'(?:\\\\.|[^'\\\\\\r\\n])'|/\\*[\\s\\S]*?\\*/|//[^\\r\\n]*")]
    private static partial Regex CommentsAndStrings();
}
