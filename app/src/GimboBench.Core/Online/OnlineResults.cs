using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GimboBench.Core.Bench;
using GimboBench.Core.Results;
using GimboBench.Core.Settings;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.Online;

/// <summary>Eine Zeile der Online-Liste: Eckdaten und Punkte. Das ganze Ergebnis lädt <see cref="OnlineResults.LoadRunAsync"/>.</summary>
public sealed class OnlineEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("when")] public string When { get; set; } = "";
    [JsonPropertyName("kind")] public string Kind { get; set; } = "";
    [JsonPropertyName("tv")] public int TestVersion { get; set; }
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

    /// <summary>Adresse des Eingangs (Cloudflare-Worker), an den „Online teilen“ sendet; steht in der Liste, damit sie sich ohne Update ändern lässt.</summary>
    [JsonPropertyName("api")] public string Api { get; set; } = "";

    [JsonPropertyName("results")] public List<OnlineEntry> Results { get; set; } = [];

    /// <summary>Aus dem Zwischenspeicher, weil GitHub gerade nicht erreichbar war.</summary>
    [JsonIgnore] public bool FromCache { get; set; }
}

/// <summary>Ein ähnliches System aus der Online-Liste, mit Grund der Ähnlichkeit.</summary>
public sealed record SimilarHit(OnlineEntry Entry, int Match, string Why);

/// <summary>Senden an den Online-Dienst fehlgeschlagen; die Nachricht ist für die Oberfläche gedacht.</summary>
public sealed class ShareException(string message, int status = 0) : Exception(message)
{
    /// <summary>HTTP-Status der Ablehnung, 0 ohne Verbindung.</summary>
    public int Status { get; } = status;

    /// <summary>Lohnt ein späterer Versuch? Dauerhaft ist nur eine echte Ablehnung (4xx außer Zeitüberschreitung und Bremse).</summary>
    public bool Retry => Status is < 400 or >= 500 or 408 or 429;
}

/// <summary>
/// Online-Ergebnisse aller Nutzer: Liste und einzelne Ergebnisse kommen aus dem öffentlichen Repo Hiarni/Gimbo-Bench-Results
/// (kein eigener Server). Teilen schickt das Ergebnis mit einem Klick an einen kleinen Eingang (Cloudflare-Worker), ohne Konto;
/// eine Action holt es dort ab, rechnet nach und nimmt es auf.
/// </summary>
public static class OnlineResults
{
    public const string Repo = "Hiarni/Gimbo-Bench-Results";

    /// <summary>Kennzeichen der Daten; danach gzip + Base64url des Ergebnisses.</summary>
    public const string Prefix = "GB1.";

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

    /// <summary>Online-Liste: aus dem Zwischenspeicher, wenn jünger als <see cref="IndexMaxAge"/>, sonst neu von GitHub (bei Fehler der alte Stand).</summary>
    public static async Task<OnlineIndex> LoadIndexAsync(HttpClient http, bool force, CancellationToken ct = default)
    {
        var cached = ReadIndex(IndexCache);
        var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(IndexCache);
        // Datum in der Zukunft (Uhr ging beim Speichern vor): als abgelaufen werten, sonst veraltete die Liste nie
        if (!force && cached != null && age >= TimeSpan.Zero && age < IndexMaxAge) return cached;
        Exception? last = null;
        foreach (var b in Bases)
        {
            try
            {
                var text = await http.GetStringAsync(b + "index.json", ct);
                var index = ParseIndex(text);
                // der Spiegel (jsDelivr) kann Stunden hinterher sein: einen neueren Stand nicht durch einen älteren ersetzen (ISO-Zeit, ordinal vergleichbar)
                if (cached != null && string.CompareOrdinal(cached.Updated, index.Updated) > 0) return cached;
                try
                {
                    Directory.CreateDirectory(CacheFolder);
                    await File.WriteAllTextAsync(IndexCache + ".tmp", text, ct);
                    File.Move(IndexCache + ".tmp", IndexCache, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Platte voll oder Datei gesperrt: die frisch geladene Liste gilt trotzdem
                }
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
        // nur Worker im eigenen Cloudflare-Konto: an diese Adresse geht beim Entfernen der Schlüssel der Installation
        index.Api = Uri.TryCreate(index.Api, UriKind.Absolute, out var api) && api.Scheme == Uri.UriSchemeHttps
                    && api.Host.EndsWith(ApiDomain, StringComparison.OrdinalIgnoreCase) ? api.ToString().TrimEnd('/') : "";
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
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
            {
                // kaputt oder gerade gesperrt: neu laden
            }
        }
        Exception? last = null;
        foreach (var b in Bases)
        {
            try
            {
                var text = await http.GetStringAsync($"{b}results/{guid:D}.json", ct);
                var run = ParseRun(text);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    await File.WriteAllTextAsync(file, text, ct);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // nur der Zwischenspeicher fehlt (Ordner gesperrt, Platte voll): das geladene Ergebnis gilt trotzdem
                }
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

    /// <summary>Kann dieser Lauf online geteilt werden? Sonst der Grund (für die Oberfläche).</summary>
    public static string? WhyNotShareable(BenchRun run, int logicalProcessors)
    {
        if (run.Imported) return L.T("Nur eigene Ergebnisse lassen sich teilen.", "Only your own results can be shared.");
        if (run.TestVersion != Scoring.TestVersion)
            return L.T("Dieses Ergebnis stammt aus einer älteren Testversion. Bitte neu messen.", "This result comes from an older test version. Please measure again.");
        if (!run.StandardSettings)
            return L.T("Gemessen mit verkürzten Einstellungen (Messzeit, Testgröße oder ohne Aufwärmen). Für die Online-Liste bitte mit den Standardwerten messen.",
                       "Measured with shortened settings (duration, test size or without warm-up). For the online list please measure with the default values.");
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
        // dieselbe Grenze wie die Prüfung online (accept.py): sonst hieße es stundenlang „wird geprüft“ und dann wortlos nichts
        if (run.When.Year < 2026 || run.When > DateTime.Now.AddDays(2))
            return L.T("Das Datum der Messung ist nicht plausibel (stimmte die Uhr des PCs?).", "The date of the measurement is not plausible (was the PC clock right?).");
        foreach (var c in need)
        {
            if (!Scoring.Complete(run, c))
                return L.T("Nicht alle Tests sind gemessen (z. B. Laufwerk ohne Schreibtests, Prozessor nur mit einem Kern). Für die Online-Liste braucht es den vollständigen Test.",
                           "Not all tests were measured (e.g. storage without write tests, processor single core only). The online list needs the complete test.");
        }
        // wie die Prüfung online gilt die Zeile „Kerne / Threads“ des Laufs (begrenzter Start meldet zu wenige, nach CPU-Wechsel zählt der damalige); nur ohne sie die Zahl dieses PCs
        foreach (var r in run.Setup.Where(g => g.Key == "cpu").SelectMany(g => g.Rows))
            if (r.De == "Kerne / Threads" && Regex.Match(r.Value, @"^\s*\d{1,4}\s*/\s*(\d{1,4})\s*$") is { Success: true } rm)
                logicalProcessors = int.Parse(rm.Groups[1].Value);
        foreach (var t in run.Tests.Where(t => t.Id.StartsWith("cpu.", StringComparison.Ordinal) && t.Id.EndsWith(".n", StringComparison.Ordinal)))
        {
            if (t.Metrics.FirstOrDefault(m => m.Key == "threads") is { } m && m.Value < logicalProcessors)
                return L.T($"Die Mehrkern-Tests liefen mit {m.Value:0} von {logicalProcessors} Threads. Für die Online-Liste bitte mit allen Threads messen.",
                           $"The multi-core tests ran with {m.Value:0} of {logicalProcessors} threads. For the online list please measure with all threads.");
        }
        // dieselbe Grenze wie die Prüfung online (accept.py): ein Tausendstel bis zum 40-Fachen des Referenz-PCs je Test
        if (run.Tests.FirstOrDefault(t => t.Ok && Scoring.Reference.ContainsKey(t.Id) && t.Score is < 10 or > 400_000) is { } odd)
            return L.T($"Der Wert von „{odd.De}“ liegt außerhalb dessen, was die Online-Liste annimmt.",
                       $"The value of “{odd.En}” is outside what the online list accepts.");
        return null;
    }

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
        // derselbe Filter wie beim Speichern, auch für Läufe aus älteren Versionen
        copy.Setup = copy.Setup.Where(g => g.Key is not ("net" or "smart")).ToList();
        foreach (var g in copy.Setup)
        {
            g.Rows = g.Rows.Where(r => !SystemDetails.SkipRow(r.De)).ToList();
            foreach (var r in g.Rows) r.Value = SetupRow.Steady(r.Value);
            // ein selbst benannter Energiesparplan ist eigener Text: nur die Pläne von Windows mit Namen
            foreach (var r in g.Rows.Where(r => r.De == "Energiesparplan" && !StandardPlans.Contains(r.Value)))
                r.Value = L.T("eigener Plan", "custom plan");
        }
        copy.Setup.RemoveAll(g => g.Rows.Count == 0);
        return copy;
    }

    /// <summary>Hostname-Ende der zugelassenen Worker-Adressen (Cloudflare-Konto des Projekts).</summary>
    public const string ApiDomain = ".hiarni.workers.dev";

    private static readonly HashSet<string> StandardPlans = new(StringComparer.OrdinalIgnoreCase)
    {
        "Ausbalanciert", "Balanced", "Höchstleistung", "High performance", "Energiesparmodus", "Power saver",
        "Ultimative Leistung", "Ultimate Performance",
    };

    public static string Encode(BenchRun shared)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(shared, Json);
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) gz.Write(json);
        return Prefix + Convert.ToBase64String(ms.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Kurzbeschreibung für Titel und Feld „System“.</summary>
    public static string Summary(BenchRun run) =>
        string.Join(" · ", new[] { Short(run.Cpu), Short(run.Gpu), run.Ram.Split(" · ")[0] }.Where(s => s.Length > 0))
        + " · " + Math.Round(run.Total).ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ')
        + (run.Kind == "all" ? "" : " (" + run.Kind.ToUpperInvariant() + ")");

    /// <summary>Geheimer Schlüssel dieser Installation (zum späteren Entfernen); wird beim ersten Teilen erzeugt.</summary>
    public static string NewKey() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>So steht der Besitzer beim Ergebnis: Hash aus Schlüssel und Kennung, je Ergebnis anders und nicht zurückzurechnen.</summary>
    public static string Owner(string key, Guid id) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes($"{key}:{id:D}")));

    /// <summary>Ergebnis an den Eingang schicken. Wirft <see cref="ShareException"/> mit einem Text für die Oberfläche.</summary>
    public static Task SubmitAsync(HttpClient http, string api, BenchRun shared, string key, CancellationToken ct = default) =>
        PostAsync(http, api + "/teilen", new { data = Encode(shared), owner = Owner(key, shared.Id) }, ct);

    /// <summary>Eigenes Ergebnis wieder aus der Liste nehmen (nur mit dem Schlüssel, mit dem es geteilt wurde).</summary>
    /// <returns>Uhrzeit des Servers (Date-Kopf), falls vorhanden: die App vergleicht sie später mit der Zeit der Online-Liste,
    /// eine falsch gehende PC-Uhr spielt dann keine Rolle</returns>
    public static Task<DateTimeOffset?> RemoveAsync(HttpClient http, string api, Guid id, string key, CancellationToken ct = default) =>
        PostAsync(http, api + "/entfernen", new { id = id.ToString("D"), key }, ct);

    private static async Task<DateTimeOffset?> PostAsync(HttpClient http, string url, object body, CancellationToken ct)
    {
        HttpResponseMessage res;
        try
        {
            res = await http.PostAsync(url, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new ShareException(L.T("Keine Verbindung zum Online-Dienst. Bitte später noch einmal versuchen.", "No connection to the online service. Please try again later."));
        }
        using (res)
        {
            // der Dienst nimmt immer mit 202 an: ein 200 kommt von einer Sperr- oder Anmeldeseite dazwischen
            if (res.StatusCode == HttpStatusCode.Accepted) return res.Headers.Date;
            string code = "";
            try
            {
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                code = doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() ?? "" : "";
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Antwort unlesbar oder Verbindung beim Lesen abgerissen: dann ohne Fehlercode melden
            }
            throw new ShareException(code switch
            {
                "slow_down" => L.T("Zu viele Anfragen kurz hintereinander. Bitte in einer Minute noch einmal.", "Too many requests in a row. Please try again in a minute."),
                "daily_limit" => L.T("Für heute ist das Limit erreicht. Bitte morgen noch einmal.", "The limit for today has been reached. Please try again tomorrow."),
                "busy" => L.T("Heute wurden schon sehr viele Ergebnisse geteilt. Bitte morgen noch einmal.", "A great many results have been shared today. Please try again tomorrow."),
                "too_large" => L.T("Das Ergebnis ist zu groß zum Senden.", "The result is too large to send."),
                _ => L.T($"Der Online-Dienst hat abgelehnt ({(int)res.StatusCode}{(code.Length > 0 ? ", " + code : "")}).", $"The online service declined ({(int)res.StatusCode}{(code.Length > 0 ? ", " + code : "")})."),
            }, code.Length > 0 ? (int)res.StatusCode : 0); // ohne Fehlercode des Dienstes (Proxy, Sperrseite): später noch einmal
        }
    }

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
    /// <param name="exclude">Kennungen, die nicht als fremde Systeme zählen (die eigenen Läufe).</param>
    public static List<SimilarHit> Similar(BenchRun run, IEnumerable<OnlineEntry> entries, int count = 6, IEnumerable<string>? exclude = null)
    {
        var skip = new HashSet<string>(exclude ?? [], StringComparer.OrdinalIgnoreCase) { run.Id.ToString("D") };
        // erst filtern, dann je System das beste: sonst verdrängte ein älteres oder das eigene Ergebnis den Treffer
        return SimilarCore(run, BestPerSystem(entries.Where(e => e.TestVersion == run.TestVersion && !skip.Contains(e.Id)), e => e.ScoreFor(run.Kind)), count);
    }

    /// <summary>
    /// Je System (gleicher Prozessor, Grafikkarte, Speicher und Mainboard) nur das beste Ergebnis nach <paramref name="score"/>,
    /// damit ein PC mit Einzel- und Komplett-Test nicht doppelt in einer Rangliste steht.
    /// </summary>
    /// <param name="mine">Eigene Kennungen: sie bilden ein eigenes System, sonst verdrängte ein fremder PC mit gleicher Hardware das eigene Ergebnis.</param>
    public static List<OnlineEntry> BestPerSystem(IEnumerable<OnlineEntry> entries, Func<OnlineEntry, double> score, ISet<string>? mine = null) =>
        entries.Where(e => score(e) > 0)
               // Speicher ohne „· 2 Module/modules“: sonst zählte derselbe PC je App-Sprache doppelt
               .GroupBy(e => (mine?.Contains(e.Id) == true ? "mine|" : "") + string.Join("|", e.Cpu, e.Gpu, e.Ram.Split(" · ")[0], e.Board).ToLowerInvariant())
               .Select(g => g.OrderByDescending(score).ThenByDescending(e => e.Kind == "all").First())
               .ToList();

    private static List<SimilarHit> SimilarCore(BenchRun run, IEnumerable<OnlineEntry> entries, int count)
    {
        var cpu = Model(run.Cpu);
        var gpu = Model(MainGpu(run.Gpu));
        var (ramType, ramMts) = RamSpeed(run.Ram);
        // Total eines Einzel-Laufs ist die Punktzahl seines Bereichs, passend zu OnlineEntry.ScoreFor
        var mine = run.Total;
        bool needCpu = run.Kind is "all" or "cpu" or "mem", needGpu = run.Kind is "all" or "gpu", needRam = run.Kind is "all" or "mem" or "cpu";
        var hits = new List<SimilarHit>();
        foreach (var e in entries)
        {
            double score = e.ScoreFor(run.Kind);
            if (score <= 0) continue;
            int match = 0;
            var why = new List<string>();
            if (needCpu && cpu.Length > 0 && Model(e.Cpu) == cpu) { match += 4; why.Add(L.T("gleicher Prozessor", "same processor")); }
            // ohne Zahl im Namen („Radeon(TM) Graphics“, „Intel Graphics“) ist es kein bestimmtes Modell
            if (needGpu && gpu.Any(char.IsDigit) && Model(MainGpu(e.Gpu)) == gpu) { match += 4; why.Add(L.T("gleiche Grafikkarte", "same graphics card")); }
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

    /// <summary>Prozessor- und Grafikname ohne Markenzeichen und Zusätze.</summary>
    public static string Short(string name) => Regex.Replace(name, @"\((R|TM)\)|®|™|\s+\d+-Core Processor|\s+Processor|\s+CPU(?=\s*@)|\s*@\s*[\d.]+\s*GHz$", "").Trim();
}
