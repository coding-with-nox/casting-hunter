using System.Reflection;
using System.Text.RegularExpressions;
using CastingRadar.Application.Connectors;
using CastingRadar.Domain.Entities;
using CastingRadar.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CastingRadar.Infrastructure.Tests.Connectors.Foundation;

/// <summary>
/// Test architetturali WP0 (design §9.3 punti 2 e 3, §9.4 TLS). Valgono per tutti i connettori presenti e futuri:
/// vengono scoperti per riflessione sull'assembly Infrastructure, quindi nessun WP deve registrarli qui.
/// </summary>
public partial class ConnectorArchitectureTests
{
    private static readonly Assembly InfraAssembly = typeof(DependencyInjection).Assembly;

    private static readonly string[] ForbiddenInConnectors = ["HttpClient", "IHttpClientFactory", "HttpMessageHandler", "DbContext", "CastingRadarDbContext"];

    /// <summary>Connettori legacy: adattatori verso gli scraper esistenti, esentati dai requisiti di seed dei connettori nuovi.</summary>
    private static readonly HashSet<string> LegacyTypes = new(
        [LegacyConnectorTypes.Bando, LegacyConnectorTypes.Casting], StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<Type> ConnectorTypes() =>
        InfraAssembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDataSourceConnector).IsAssignableFrom(t));

    // ---------- Punto 2: nessun HttpClient / IHttpClientFactory / DbContext ----------

    [Fact]
    public void Connector_constructors_do_not_take_HttpClient_HttpClientFactory_or_DbContext()
    {
        var violations = new List<string>();
        foreach (var type in ConnectorTypes())
            foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                foreach (var p in ctor.GetParameters())
                    if (IsForbidden(p.ParameterType))
                        violations.Add($"{type.FullName}({p.ParameterType.Name} {p.Name})");

        Assert.True(violations.Count == 0,
            "I connettori non possono ricevere HttpClient/IHttpClientFactory/DbContext: usare ConnectorContext.Http (IPoliteFetcher). Violazioni: "
            + string.Join("; ", violations));
    }

    [Fact]
    public void Connector_fields_and_properties_do_not_hold_HttpClient_HttpClientFactory_or_DbContext()
    {
        var violations = new List<string>();
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var type in ConnectorTypes())
        {
            foreach (var f in type.GetFields(all)) if (IsForbidden(f.FieldType)) violations.Add($"{type.FullName}.{f.Name}");
            foreach (var p in type.GetProperties(all)) if (IsForbidden(p.PropertyType)) violations.Add($"{type.FullName}.{p.Name}");
        }
        Assert.True(violations.Count == 0, "Membri vietati nei connettori: " + string.Join("; ", violations));
    }

    [Fact]
    public void Connector_sources_do_not_reference_HttpClient_IHttpClientFactory_or_DbContext()
    {
        var files = SourceScan.CSharpFiles(Path.Combine("src", "CastingRadar.Infrastructure", "Connectors")).ToList();
        var violations = new List<string>();
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (var token in ForbiddenInConnectors)
                if (SourceScan.ContainsIdentifier(code, token))
                    violations.Add($"{Path.GetRelativePath(SourceScan.RepoRoot, file)}: {token}");
        }
        Assert.True(violations.Count == 0, "Riferimenti vietati in Infrastructure/Connectors/**: " + string.Join("; ", violations));
    }

    [Fact]
    public void Scan_covers_the_connectors_folder_so_the_check_is_not_vacuous()
    {
        var names = SourceScan.CSharpFiles(Path.Combine("src", "CastingRadar.Infrastructure", "Connectors"))
            .Select(Path.GetFileName).ToList();
        Assert.Contains("CkanApi.cs", names);
        Assert.Contains("CsvRecordReader.cs", names);
    }

    [Theory]
    [InlineData("var c = new HttpClient();", true)]
    [InlineData("public X(IHttpClientFactory f) {}", true)]
    [InlineData("public X(CastingRadarDbContext db) {}", true)]
    [InlineData("// usa HttpClient qui\nvar x = 1;", false)]
    [InlineData("/* HttpClient */ var x = 1;", false)]
    [InlineData("var s = \"HttpClient\";", false)]
    [InlineData("var s = @\"HttpClient\";", false)]
    [InlineData("var s = \"\"\"HttpClient\"\"\";", false)]
    [InlineData("var http = ctx.Http; // IPoliteFetcher", false)]
    public void Detector_flags_code_but_not_comments_or_strings(string code, bool expectViolation)
    {
        var hit = ForbiddenInConnectors.Any(t => SourceScan.ContainsIdentifier(code, t));
        Assert.Equal(expectViolation, hit);
    }

    // ---------- TLS: nessuna eccezione alla validazione ----------

    [Fact]
    public void Source_code_never_disables_tls_validation()
    {
        var banned = new[] { "DangerousAcceptAnyServerCertificateValidator", "ServerCertificateCustomValidationCallback" };
        var files = SourceScan.CSharpFiles("src").ToList();
        Assert.NotEmpty(files);
        var violations = new List<string>();
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (var token in banned)
                if (SourceScan.ContainsIdentifier(code, token))
                    violations.Add($"{Path.GetRelativePath(SourceScan.RepoRoot, file)}: {token}");
        }
        Assert.True(violations.Count == 0, "La validazione TLS non va mai aggirata: " + string.Join("; ", violations));
    }

    [Theory]
    [InlineData("h.ServerCertificateCustomValidationCallback = (a,b,c,d) => true;", true)]
    [InlineData("HttpClientHandler.DangerousAcceptAnyServerCertificateValidator", true)]
    [InlineData("// mai usare DangerousAcceptAnyServerCertificateValidator", false)]
    [InlineData("var m = \"ServerCertificateCustomValidationCallback\";", false)]
    public void Tls_detector_flags_code_but_not_comments(string code, bool expected)
    {
        var hit = SourceScan.ContainsIdentifier(code, "DangerousAcceptAnyServerCertificateValidator")
                  || SourceScan.ContainsIdentifier(code, "ServerCertificateCustomValidationCallback");
        Assert.Equal(expected, hit);
    }

    // ---------- Punto 3: completezza del seed ----------

    [Fact]
    public void Connector_types_are_unique_kebab_case()
    {
        using var provider = TestServices.Build();
        var connectors = provider.GetServices<IDataSourceConnector>().ToList();
        var types = connectors.Select(c => c.ConnectorType).ToList();
        Assert.Equal(types.Count, types.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var t in types)
            Assert.Matches(KebabCase(), t);
        // Il registry si costruisce senza duplicati e risolve ogni connettore.
        var registry = provider.GetRequiredService<ConnectorRegistry>();
        foreach (var c in connectors) Assert.Same(c, registry.Get(c.ConnectorType));
    }

    [Fact]
    public void Every_connector_seed_is_complete_and_valid()
    {
        using var provider = TestServices.Build();
        var problems = new List<string>();
        var seen = new HashSet<(DataSourceKind, string)>();

        foreach (var c in provider.GetServices<IDataSourceConnector>())
        {
            var isLegacy = LegacyTypes.Contains(c.ConnectorType);
            if (c.Seeds.Count == 0 && !isLegacy)
                problems.Add($"{c.ConnectorType}: nessun seed dichiarato");

            foreach (var s in c.Seeds)
            {
                var id = $"{c.ConnectorType}/{s.Name}";
                if (string.IsNullOrWhiteSpace(s.Name)) problems.Add($"{id}: nome mancante");
                if (!seen.Add((s.Kind, s.Name))) problems.Add($"{id}: (Kind, Name) duplicato tra connettori");
                if (isLegacy) continue;

                // Il seed non deve inventare dati: ma deve dichiarare licenza, politiche, schedulazione e verifica robots.
                if (string.IsNullOrWhiteSpace(s.LicenseName)) problems.Add($"{id}: LicenseName mancante (usare \"n.d.\" se ignota)");
                if (s.UserAgentPolicy == UserAgentPolicy.Browser && string.IsNullOrWhiteSpace(s.UserAgentExceptionReason))
                    problems.Add($"{id}: UserAgentPolicy=Browser senza UserAgentExceptionReason");
                if (s.RobotsPolicy == RobotsPolicy.Ignore && string.IsNullOrWhiteSpace(s.RobotsExceptionReason))
                    problems.Add($"{id}: RobotsPolicy=Ignore senza RobotsExceptionReason");
                if (s.ScheduleMode == ScheduleMode.Interval && s.IntervalMinutes is not > 0)
                    problems.Add($"{id}: ScheduleMode=Interval senza IntervalMinutes > 0");
                if (s.ScheduleMode == ScheduleMode.Cron)
                    problems.Add($"{id}: Cron non implementato in WP0 (solo Manual/Interval)");
                if (string.IsNullOrWhiteSpace(s.Notes) || !IsoDate().IsMatch(s.Notes))
                    problems.Add($"{id}: Notes deve riportare la data (aaaa-mm-gg) di verifica del robots.txt");
                if (s.BaseUrl is not null && !(Uri.TryCreate(s.BaseUrl, UriKind.Absolute, out var u) && u.Scheme is "http" or "https"))
                    problems.Add($"{id}: BaseUrl non assoluto http/https");
                if (s.LicenseUrl is not null && !Uri.TryCreate(s.LicenseUrl, UriKind.Absolute, out _))
                    problems.Add($"{id}: LicenseUrl non valido");
                if (s.Kind != c.Kind)
                    problems.Add($"{id}: Kind del seed ({s.Kind}) diverso da quello del connettore ({c.Kind})");

                // Le opzioni di default devono essere accettate dal connettore stesso.
                try { c.ValidateOptions(s.OptionsJson); }
                catch (Exception ex) { problems.Add($"{id}: OptionsJson di default rifiutato da ValidateOptions ({ex.Message})"); }

                // Il seed deve produrre un'entita' valida (reason obbligatorie, schedulazione coerente).
                try { s.ToEntity(c.ConnectorType); }
                catch (Exception ex) { problems.Add($"{id}: ToEntity fallisce ({ex.Message})"); }
            }
        }

        Assert.True(problems.Count == 0, "Seed incompleti:\n" + string.Join("\n", problems));
    }

    [Fact]
    public void Connector_outputs_are_declared_and_consistent_with_kind()
    {
        using var provider = TestServices.Build();
        foreach (var c in provider.GetServices<IDataSourceConnector>())
        {
            Assert.NotEqual(ConnectorOutputs.None, c.Outputs);
            var expected = c.Kind switch
            {
                DataSourceKind.Bando => ConnectorOutputs.Bando,
                DataSourceKind.Lead => ConnectorOutputs.Lead,
                DataSourceKind.PageMonitor => ConnectorOutputs.PageChange,
                DataSourceKind.Casting => ConnectorOutputs.Casting,
                _ => ConnectorOutputs.None,
            };
            Assert.True(c.Outputs.HasFlag(expected), $"{c.ConnectorType}: Outputs non include l'output primario {expected}");
        }
    }

    // ---------- Registrazione per scansione ----------

    [Fact]
    public void AddConnectors_registers_every_concrete_connector()
    {
        using var provider = TestServices.Build();
        var registered = provider.GetServices<IDataSourceConnector>().Select(c => c.GetType()).ToHashSet();
        Assert.True(ConnectorTypes().ToHashSet().SetEquals(registered),
            "AddConnectors deve registrare tutti e soli i connettori concreti dell'assembly Infrastructure");
    }

    [Fact]
    public void Every_connector_module_has_a_parameterless_constructor()
    {
        var bad = InfraAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IConnectorModule).IsAssignableFrom(t))
            .Where(t => t.GetConstructor(Type.EmptyTypes) is null)
            .Select(t => t.FullName).ToList();
        Assert.True(bad.Count == 0, "IConnectorModule senza costruttore senza parametri (non verrebbe applicato): " + string.Join(", ", bad));
    }

    private static bool IsForbidden(Type t)
    {
        var u = Nullable.GetUnderlyingType(t) ?? t;
        if (u.IsGenericType) return u.GetGenericArguments().Any(IsForbidden);
        return u == typeof(HttpClient) || u == typeof(IHttpClientFactory) || typeof(HttpMessageHandler).IsAssignableFrom(u)
               || typeof(DbContext).IsAssignableFrom(u);
    }

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCase();

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}")]
    private static partial Regex IsoDate();
}
