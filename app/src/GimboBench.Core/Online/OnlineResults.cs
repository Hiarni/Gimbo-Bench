using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GimboBench.Core.Bench;
using GimboBench.Core.Results;
using GimboBench.Core.Settings;
using GimboBench.Core.Util;

namespace GimboBench.Core.Online;

/// <summary>Eine Zeile der Online-Liste: Eckdaten und Punkte. Das ganze Ergebnis lädt <see cref="OnlineResults.LoadRunAsync"/>.</summary>
public sealed class OnlineEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("when")] public string When { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("tv")] public int TestVersion { get; set; }
    [JsonPropertyName("app")] public string App { get; set; } = "";
    [JsonPropertyName("cpu")] public string Cpu { get; set; } = "";
    [JsonPropertyName("gpu")] public string Gpu { get; set; } = "";
    [JsonPropertyName("ram")] public string Ram { get; set; } = "";
    [JsonPropertyName("os")] public string Os { get; set; } = "";
    [JsonPropertyName("board")] public string Board { get; set; } = "";
    [JsonPropertyName("total")] public double Total { get; set; }
    [JsonPropertyName("cat")] public Dictionary<string, double> Cat { get; set; } = [];
    [JsonPropertyName("user")] public string User { get; set; } = "";
    [JsonPropertyName("issue")] public int Issue { get; set; }
    [JsonPropertyName("added")] public string Added { get; set; } = "";

    public double CategoryScore(BenchCategory c) => Cat.TryGetValue(c.ToString(), out var v) && double.IsFinite(v) ? v : 0;

    /// <summary>Punkte für den Vergleich mit einem Lauf dieser Art: Gesamtwert bei Komplett-Tests, sonst der Bereich.</summary>
    public double ScoreFor(string kind) => kind switch
    {
        "cpu" => CategoryScore(BenchCategory.Cpu),
        "gpu" => CategoryScore(BenchCategory.Gpu),
        "mem" => CategoryScore(BenchCategory.Memory),
        "disk" => CategoryScore(BenchCategory.Disk),
        _ => Kind == "all" ? Total : 0,
    };

    public DateTime WhenTime => DateTime.TryParse(When, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : default;
}

public sealed class OnlineIndex
{
    [JsonPropertyName("v")] public int Version { get; set; }
    [JsonPropertyName("updated")] public string Updated { get; set; } = "";
    [JsonPropertyName("results")] public List<OnlineEntry> Results { get; set; } = [];

    /// <summary>Aus dem Zwischenspeicher, weil GitHub gerade nicht erreichbar war.</summary>
    [JsonIgnore] public bool FromCache { get; set; }
}

/// <summary>Ein ähnliches System aus der Online-Liste, mit Grund der Ähnlichkeit.</summary>
public sealed record SimilarHit(OnlineEntry Entry, int Match, string Why);

/// <summary>
/// Online-Ergebnisse aller Nutzer: Liste und einzelne Ergebnisse kommen aus dem öffentlichen Repo Hiarni/Gimbo-Bench-Results
/// (kein eigener Server). Teilen öffnet dort ein vorausgefülltes Issue-Formular; eine Action prüft und nimmt auf.
/// </summary>
public static class OnlineResults
{
    public const string Repo = "Hiarni/Gimbo-Bench-Results";

    /// <summary>Kennzeichen der Daten im Formular; danach gzip + Base64url des Ergebnisses.</summary>
    public const string Prefix = "GB1.";

    /// <summary>Längere Adressen lehnt GitHub ab: dann gehen die Daten über die Zwischenablage.</summary>
    public const int MaxUrl = 7500;

    public static string RepoUrl => $"https://github.com/{Repo}";

    private static readonly string[] Bases =
    [
        $"https://raw.githubusercontent.com/{Repo}/main/",
        $"https://cdn.jsdelivr.net/gh/{Repo}@main/",
    ];

    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public static string CacheFolder => Path.Combine(AppSettings.Folder, "online");

    private static string IndexCache => Path.Combine(CacheFolder, "index.json");

    /// <summary>So lange gilt die zwischengespeicherte Liste, bevor sie neu geladen wird.</summary>
    public static readonly TimeSpan IndexMaxAge = TimeSpan.FromMinutes(10);

    public static HttpClient CreateClient()
    {
        var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GimboBench");
        return http;
    }

    // ------------------------------------------------------------------ Laden

    /// <summary>Online-Liste: aus dem Zwischenspeicher, wenn jünger als <see cref="IndexMaxAge"/>, sonst neu von GitHub (bei Fehler der alte Stand).</summary>
    public static async Task<OnlineIndex> LoadIndexAsync(HttpClient http, bool force, CancellationToken ct = default)
    {
        var cached = ReadIndex(IndexCache);
        if (!force && cached != null && DateTime.UtcNow - File.GetLastWriteTimeUtc(IndexCache) < IndexMaxAge) return cached;
        Exception? last = null;
        foreach (var b in Bases)
        {
            try
            {
                var text = await http.GetStringAsync(b + "index.json", ct);
                var index = ParseIndex(text);
                Directory.CreateDirectory(CacheFolder);
                await File.WriteAllTextAsync(IndexCache + ".tmp", text, ct);
                File.Move(IndexCache + ".tmp", IndexCache, true);
                return index;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        if (cached != null)
        {
            cached.FromCache = true;
            return cached;
        }
        throw last ?? new IOException("index not available");
    }

    private static OnlineIndex? ReadIndex(string file)
    {
        try
        {
            return File.Exists(file) ? ParseIndex(File.ReadAllText(file)) : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Liste lesen und alles Unbrauchbare verwerfen (die Datei kommt aus dem Netz).</summary>
    public static OnlineIndex ParseIndex(string json)
    {
        var index = JsonSerializer.Deserialize<OnlineIndex>(json, Json) ?? throw new InvalidDataException("empty index");
        if (index.Version != 1) throw new InvalidDataException("unknown index version " + index.Version);
        index.Results = (index.Results ?? []).Where(e => e != null && Guid.TryParse(e.Id, out _) && double.IsFinite(e.Total)).ToList();
        foreach (var e in index.Results)
        {
            e.Cpu = Cut(e.Cpu, 200);
            e.Gpu = Cut(e.Gpu, 200);
            e.Ram = Cut(e.Ram, 200);
            e.Os = Cut(e.Os, 200);
            e.Board = Cut(e.Board, 200);
            e.User = Cut(e.User, 60);
            e.Cat ??= [];
        }
        return index;
    }

    private static string Cut(string? s, int max) => s is null ? "" : s.Length <= max ? s : s[..max];

    /// <summary>Ein Ergebnis mit allen Messwerten und dem System-Setup (wird zwischengespeichert, Ergebnisse ändern sich nicht).</summary>
    public static async Task<BenchRun> LoadRunAsync(HttpClient http, string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var guid)) throw new ArgumentException("bad id", nameof(id));
        var file = Path.Combine(CacheFolder, "runs", guid.ToString("D") + ".json");
        if (File.Exists(file))
        {
            try
            {
                return ParseRun(await File.ReadAllTextAsync(file, ct));
            }
            catch (InvalidDataException)
            {
            }
            catch (JsonException)
            {
            }
        }
        Exception? last = null;
        foreach (var b in Bases)
        {
            try
            {
                var text = await http.GetStringAsync($"{b}results/{guid:D}.json", ct);
                var run = ParseRun(text);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllTextAsync(file, text, ct);
                return run;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        throw last ?? new IOException("result not available");
    }

    private sealed class RunFile
    {
        [JsonPropertyName("run")] public BenchRun? Run { get; set; }
    }

    public static BenchRun ParseRun(string json)
    {
        var run = JsonSerializer.Deserialize<RunFile>(json, Json)?.Run ?? throw new InvalidDataException("no run");
        if (!ResultStore.Sanitize(run)) throw new InvalidDataException("no tests");
        run.Imported = true;
        return run;
    }

    // ------------------------------------------------------------------ Teilen

    /// <summary>Kann dieser Lauf online geteilt werden? Sonst der Grund (für die Oberfläche).</summary>
    public static string? WhyNotShareable(BenchRun run, int logicalProcessors)
    {
        if (run.Imported) return L.T("Nur eigene Ergebnisse lassen sich teilen.", "Only your own results can be shared.");
        if (run.TestVersion != Scoring.TestVersion)
            return L.T("Dieses Ergebnis stammt aus einer älteren Testversion. Bitte neu messen.", "This result comes from an older test version. Please measure again.");
        var need = run.Kind switch
        {
            "all" => new[] { BenchCategory.Cpu, BenchCategory.Gpu, BenchCategory.Memory, BenchCategory.Disk },
            "cpu" => [BenchCategory.Cpu],
            "gpu" => [BenchCategory.Gpu],
            "mem" => [BenchCategory.Memory],
            "disk" => [BenchCategory.Disk],
            _ => [],
        };
        if (need.Length == 0) return L.T("Diese Art von Lauf lässt sich nicht teilen.", "This kind of run cannot be shared.");
        foreach (var c in need)
        {
            var ids = Scoring.Reference.Keys.Where(k => Category(k) == c);
            if (!ids.All(id => run.Tests.Any(t => t.Id == id && t.Ok)))
                return L.T("Nicht alle Tests sind gemessen (z. B. Laufwerk ohne Schreibtests, Prozessor nur mit einem Kern). Für die Online-Liste braucht es den vollständigen Test.",
                           "Not all tests were measured (e.g. storage without write tests, processor single core only). The online list needs the complete test.");
        }
        foreach (var t in run.Tests.Where(t => t.Id.StartsWith("cpu.", StringComparison.Ordinal) && t.Id.EndsWith(".n", StringComparison.Ordinal)))
        {
            if (t.Metrics.FirstOrDefault(m => m.Key == "threads") is { } m && m.Value < logicalProcessors)
                return L.T($"Die Mehrkern-Tests liefen mit {m.Value:0} von {logicalProcessors} Threads. Für die Online-Liste bitte mit allen Threads messen.",
                           $"The multi-core tests ran with {m.Value:0} of {logicalProcessors} threads. For the online list please measure with all threads.");
        }
        return null;
    }

    private static BenchCategory? Category(string id) =>
        id.StartsWith("cpu.", StringComparison.Ordinal) ? BenchCategory.Cpu
        : id.StartsWith("gpu.", StringComparison.Ordinal) ? BenchCategory.Gpu
        : id.StartsWith("mem.", StringComparison.Ordinal) ? BenchCategory.Memory
        : id.StartsWith("disk.", StringComparison.Ordinal) ? BenchCategory.Disk
        : null;

    /// <summary>
    /// Was gesendet wird: eine Kopie ohne Notiz, Verlaufskurven und Fehlertexte (die Pfade mit dem Benutzernamen enthalten können),
    /// nur die bewerteten Tests und ohne Netzwerk-Angaben.
    /// </summary>
    public static BenchRun ForSharing(BenchRun run)
    {
        var copy = JsonSerializer.Deserialize<BenchRun>(JsonSerializer.Serialize(run, Json), Json)!;
        copy.Note = "";
        copy.Imported = false;
        copy.Tests = copy.Tests.Where(t => t.Ok && Scoring.Reference.ContainsKey(t.Id)).ToList();
        foreach (var t in copy.Tests)
        {
            t.Series = null;
            t.SeriesX = null;
            t.Error = null;
        }
        copy.Setup = copy.Setup.Where(g => g.Key != "net").ToList();
        return copy;
    }

    public static string Encode(BenchRun shared)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(shared, Json);
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) gz.Write(json);
        return Prefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static BenchRun Decode(string text)
    {
        var m = Regex.Match(text, Regex.Escape(Prefix) + "([A-Za-z0-9_-]{20,})");
        if (!m.Success) throw new InvalidDataException("no data");
        var b64 = m.Groups[1].Value.Replace('-', '+').Replace('_', '/');
        b64 += new string('=', (4 - b64.Length % 4) % 4);
        using var gz = new GZipStream(new MemoryStream(Convert.FromBase64String(b64)), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<BenchRun>(gz, Json) ?? throw new InvalidDataException("empty");
    }

    /// <summary>Kurzbeschreibung für Titel und Feld „System“.</summary>
    public static string Summary(BenchRun run) =>
        string.Join(" · ", new[] { Short(run.Cpu), Short(run.Gpu), run.Ram.Split(" · ")[0] }.Where(s => s.Length > 0))
        + " · " + Math.Round(run.Total).ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ')
        + (run.Kind == "all" ? "" : " (" + run.Kind.ToUpperInvariant() + ")");

    /// <summary>
    /// Adresse des vorausgefüllten Formulars. Passen die Daten nicht in die Adresse, fehlt das Feld „Daten“
    /// (<paramref name="dataInUrl"/> = false): dann kommen sie über die Zwischenablage.
    /// </summary>
    public static string ShareUrl(BenchRun shared, string data, out bool dataInUrl)
    {
        var title = "Ergebnis: " + Summary(shared);
        string Url(bool withData) =>
            $"{RepoUrl}/issues/new?template=ergebnis.yml&title={Uri.EscapeDataString(title)}&system={Uri.EscapeDataString(Summary(shared))}"
            + (withData ? "&daten=" + Uri.EscapeDataString(data) : "");
        var full = Url(true);
        dataInUrl = full.Length <= MaxUrl;
        return dataInUrl ? full : Url(false);
    }

    // ------------------------------------------------------------------ ähnliche Systeme

    /// <summary>Modellname ohne Beiwerk: „AMD Ryzen 7 7800X3D 8-Core Processor“ → „ryzen 7 7800x3d“.</summary>
    public static string Model(string name)
    {
        var s = name.ToLowerInvariant();
        s = Regex.Replace(s, @"\((r|tm)\)|®|™|\bprocessor\b|\bcpu\b|@.*$|\d+-core|\bwith radeon.*$|\bnvidia\b|\bamd\b|\bintel\b|\bgeforce\b|\bradeon\b|\bcore\b|\(\d+ gb\)|\d+ gb$", " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    /// <summary>Erster Grafik-Name aus „RTX 4080 SUPER + Radeon Graphics“ oder „… (16 GB)“.</summary>
    private static string MainGpu(string gpu) => gpu.Split(" + ")[0];

    public static (string Type, int Mts) RamSpeed(string ram)
    {
        var m = Regex.Match(ram, @"(DDR\d|LPDDR\d\w?)-(\d{3,5})", RegexOptions.IgnoreCase);
        return m.Success ? (m.Groups[1].Value.ToUpperInvariant(), int.Parse(m.Groups[2].Value)) : ("", 0);
    }

    /// <summary>
    /// Die ähnlichsten Systeme zu einem Lauf: gleiche Art, gleiche Testversion; zuerst gleicher Prozessor und gleiche Grafikkarte,
    /// dann gleicher Speicher, zuletzt nach nächstliegenden Punkten.
    /// </summary>
    public static List<SimilarHit> Similar(BenchRun run, IEnumerable<OnlineEntry> entries, int count = 6)
    {
        var cpu = Model(run.Cpu);
        var gpu = Model(MainGpu(run.Gpu));
        var (ramType, ramMts) = RamSpeed(run.Ram);
        // Total eines Einzel-Laufs ist die Punktzahl seines Bereichs, passend zu OnlineEntry.ScoreFor
        var mine = run.Total;
        var id = run.Id.ToString("D");
        bool needCpu = run.Kind is "all" or "cpu" or "mem", needGpu = run.Kind is "all" or "gpu", needRam = run.Kind is "all" or "mem" or "cpu";
        var hits = new List<SimilarHit>();
        foreach (var e in entries)
        {
            if (e.Id.Equals(id, StringComparison.OrdinalIgnoreCase) || e.TestVersion != run.TestVersion) continue;
            double score = e.ScoreFor(run.Kind);
            if (score <= 0) continue;
            int match = 0;
            var why = new List<string>();
            if (needCpu && cpu.Length > 0 && Model(e.Cpu) == cpu) { match += 4; why.Add(L.T("gleicher Prozessor", "same processor")); }
            if (needGpu && gpu.Length > 0 && Model(MainGpu(e.Gpu)) == gpu) { match += 4; why.Add(L.T("gleiche Grafikkarte", "same graphics card")); }
            if (needRam)
            {
                var (t, mts) = RamSpeed(e.Ram);
                if (t.Length > 0 && t == ramType && Math.Abs(mts - ramMts) <= 400) { match += 1; why.Add(t == ramType && mts == ramMts ? $"{t}-{mts}" : L.T($"ähnlicher Speicher ({t}-{mts})", $"similar memory ({t}-{mts})")); }
            }
            // ohne gemeinsame Hardware zählt nur die Leistung: nur, wenn die Punkte nah beieinander liegen (±25 %)
            if (match == 0 && (mine <= 0 || Math.Abs(Math.Log(score / mine)) > Math.Log(1.25))) continue;
            if (match == 0) why.Add(L.T("ähnliche Punkte", "similar points"));
            hits.Add(new SimilarHit(e, match, string.Join(" · ", why)));
        }
        return hits
            .OrderByDescending(h => h.Match)
            .ThenBy(h => mine > 0 ? Math.Abs(Math.Log(h.Entry.ScoreFor(run.Kind) / mine)) : 0)
            .ThenByDescending(h => h.Entry.Added, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }

    private static string Short(string name) => Regex.Replace(name, @"\((R|TM)\)|®|™|\s+\d+-Core Processor|\s+Processor|\s+CPU\b.*$", "").Trim();
}
