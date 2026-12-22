using System.Text.Json;
using System.Text.Json.Serialization;
using GimboBench.Core.Bench;
using GimboBench.Core.Settings;

namespace GimboBench.Core.Results;

/// <summary>Alle bisherigen Durchläufe, neueste zuerst, als JSON unter %APPDATA%\Gimbo Bench\results.json.</summary>
public sealed class ResultStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly string _file;
    private readonly object _gate = new();

    public ResultStore(string? file = null)
    {
        _file = file ?? Path.Combine(AppSettings.Folder, "results.json");
        Runs = Load();
    }

    public List<BenchRun> Runs { get; }

    public event Action? Changed;

    /// <summary>Datei unlesbar (gesperrt, keine Rechte): diese Sitzung speichert nichts, damit alte Ergebnisse nicht überschrieben werden.</summary>
    public bool ReadOnly { get; private set; }

    /// <summary>Fehler beim letzten Speichern, sonst null.</summary>
    public string? SaveError { get; private set; }

    /// <summary>Die Datei war unlesbar und liegt jetzt als „results.json.kaputt-…“ daneben (für einen Hinweis beim Start).</summary>
    public bool RecoveredFromBadFile { get; private set; }

    private List<BenchRun> Load()
    {
        if (!File.Exists(_file)) return [];
        for (int attempt = 0; ; attempt++)
        {
            string text;
            try
            {
                text = File.ReadAllText(_file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // kurz gesperrt (z. B. Virenscanner): noch einmal versuchen, sonst nur lesen und nichts überschreiben
                if (attempt < 4) { Thread.Sleep(150); continue; }
                ReadOnly = true;
                return [];
            }
            try
            {
                return JsonSerializer.Deserialize<List<BenchRun>>(text, Json)?.Where(r => r != null).ToList() ?? [];
            }
            catch (JsonException)
            {
                // kaputte Datei beiseitelegen statt Ergebnisse zu überschreiben
                try
                {
                    File.Move(_file, _file + ".kaputt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                    RecoveredFromBadFile = true;
                }
                catch { ReadOnly = true; }
                return [];
            }
        }
    }

    /// <param name="protect">Läufe, die beim Kürzen bleiben (z. B. online geteilte).</param>
    public void Add(BenchRun run, int keep, Func<BenchRun, bool>? protect = null)
    {
        lock (_gate)
        {
            Runs.Insert(0, run);
            // nur eigene Läufe begrenzen; eingelesene und geschützte bleiben, bis man sie löscht (einmal bestimmt, nicht je Lauf neu)
            var drop = Own.Where(r => protect?.Invoke(r) != true).Skip(keep).ToHashSet();
            if (drop.Count > 0) Runs.RemoveAll(drop.Contains);
            DropOldFrameTimes();
            Save();
        }
        Changed?.Invoke();
    }

    /// <summary>Wie viele Läufe ihre Bildzeiten der Welten behalten. Angezeigt wird nur die letzte Weltenreise; je Lauf sind es
    /// 100 KB und mehr, die sonst bei jedem Speichern im Fenster-Thread mitgeschrieben würden. FPS, 1 % tief und p99 bleiben.</summary>
    internal const int FrameTimesKept = 5;

    private void DropOldFrameTimes()
    {
        static bool HasFrames(BenchRun r) => r.Tests.Any(t => t.Id.StartsWith(WorldPrefix, StringComparison.Ordinal) && t.Series != null);
        // nur eigene: eingelesene Reisen anderer PCs nähmen sonst der eigenen letzten Reise die Bildzeiten
        foreach (var r in Own.Where(HasFrames).Skip(FrameTimesKept))
            foreach (var t in r.Tests.Where(t => t.Id.StartsWith(WorldPrefix, StringComparison.Ordinal)))
            {
                t.Series = null;
                t.SeriesX = null;
            }
    }

    private const string WorldPrefix = "gpu.world.";

    public void Remove(BenchRun run)
    {
        lock (_gate)
        {
            int i = Runs.IndexOf(run);
            if (i >= 0) Runs.RemoveAt(i);
            Save();
            // nicht gespeichert: zurück, sonst schriebe das nächste Speichern das Löschen doch noch, ohne dass es online entfernt wurde
            if (SaveError != null && i >= 0) Runs.Insert(i, run);
        }
        Changed?.Invoke();
    }

    public void Remove(IReadOnlyCollection<BenchRun> runs)
    {
        lock (_gate)
        {
            var old = Runs.ToList();
            Runs.RemoveAll(runs.ToHashSet().Contains);
            Save();
            if (SaveError != null)
            {
                Runs.Clear();
                Runs.AddRange(old);
            }
        }
        Changed?.Invoke();
    }

    private void Save()
    {
        if (ReadOnly)
        {
            SaveError = "results.json is locked";
            return;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            Util.Files.ReplaceDurably(_file, JsonSerializer.Serialize(Runs, Json));
            SaveError = null;
        }
        catch (Exception ex)
        {
            SaveError = ex.Message;
        }
    }

    /// <summary>Eigene Durchläufe (ohne eingelesene Ergebnisse anderer PCs).</summary>
    public IEnumerable<BenchRun> Own => Runs.Where(r => !r.Imported);

    /// <summary>Zum Weitergeben: Fehlertexte ohne den eigenen Profilpfad (er enthält den Windows-Benutzernamen).</summary>
    public static string Export(BenchRun run)
    {
        var copy = JsonSerializer.Deserialize<BenchRun>(JsonSerializer.Serialize(run, Json), Json)!;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var t in copy.Tests.Where(t => t.Error != null && profile.Length > 3))
            t.Error = t.Error!.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        return JsonSerializer.Serialize(copy, new JsonSerializerOptions(Json) { WriteIndented = true });
    }

    /// <summary>
    /// Ergebnisdatei eines anderen PCs einlesen (eine Messung oder eine Liste). Fremde Dateien sind nicht vertrauenswürdig:
    /// Werte werden geprüft und gekürzt, Unbrauchbares verworfen. Gibt die neu aufgenommenen Durchläufe zurück.
    /// </summary>
    public ImportResult Import(string json)
    {
        if (json.Length > 20_000_000) throw new InvalidDataException("file too large");
        var t = json.TrimStart();
        List<BenchRun?> found = t.StartsWith('[')
            ? JsonSerializer.Deserialize<List<BenchRun?>>(t, Json) ?? []
            : [JsonSerializer.Deserialize<BenchRun>(t, Json)];
        var added = new List<BenchRun>();
        int known = 0;
        lock (_gate)
        {
            var ids = Runs.Select(x => x.Id).ToHashSet();
            foreach (var r in found)
            {
                if (r == null) continue;
                try
                {
                    if (!Sanitize(r)) continue;
                }
                catch
                {
                    continue;
                }
                if (!ids.Add(r.Id))
                {
                    known++;
                    continue;
                }
                r.Imported = true;
                added.Add(r);
            }
            if (added.Count > 0)
            {
                // nur die eingelesenen nach Datum einsortieren: die eigenen behalten ihre Reihenfolge (neuester vorn, auch bei falscher Uhr)
                foreach (var r in added.OrderByDescending(x => x.When))
                {
                    var i = Runs.FindIndex(x => x.When < r.When);
                    Runs.Insert(i < 0 ? Runs.Count : i, r);
                }
                Save();
            }
        }
        if (added.Count > 0) Changed?.Invoke();
        return new ImportResult(added, known);
    }

    private static string Cut(string? s, int max) => s is null ? "" : s.Length <= max ? s : s[..max];

    private static bool Fine(double v) => double.IsFinite(v) && v >= 0 && v < 1e12;

    internal static bool Sanitize(BenchRun r)
    {
        r.Kind = r.Kind is "all" or "cpu" or "gpu" or "mem" or "disk" ? r.Kind : "all";
        r.AppVersion = Cut(r.AppVersion, 40);
        r.Cpu = Cut(r.Cpu, 200);
        r.Gpu = Cut(r.Gpu, 200);
        r.Ram = Cut(r.Ram, 200);
        r.Os = Cut(r.Os, 200);
        r.Note = Cut(r.Note, 500);
        r.Tests = (r.Tests ?? []).Take(100).Where(x => x != null && Fine(x.Score) && Enum.IsDefined(x.Category)).ToList();
        foreach (var x in r.Tests)
        {
            x.Id = Cut(x.Id, 80);
            x.De = Cut(x.De, 120);
            x.En = Cut(x.En, 120);
            x.Error = x.Error is null ? null : Cut(x.Error, 300);
            x.Metrics = (x.Metrics ?? []).Take(20).Where(m => m != null && Fine(m.Value)).ToList();
            foreach (var m in x.Metrics)
            {
                m.Key = Cut(m.Key, 60);
                m.De = Cut(m.De, 80);
                m.En = Cut(m.En, 80);
                m.Unit = Cut(m.Unit, 20);
            }
            // auf 0,01 gerundet: volle Doubles (16.666666666666668) machten die Bildzeiten einer Welt rund dreimal so groß
            // Bildzeiten einer Welt: eine Zone kann bei hoher Bildrate über 20 000 Bilder haben (60 s mit 400 FPS = 24 000)
            int max = x.Id.StartsWith(WorldPrefix, StringComparison.Ordinal) ? 200_000 : 20_000;
            x.Series = x.Series?.Take(max).Where(double.IsFinite).Select(v => Math.Round(v, 2)).ToList();
            x.SeriesX = x.SeriesX?.Take(20_000).Where(double.IsFinite).ToList();
        }
        r.Setup = (r.Setup ?? []).Take(40).Where(g => g != null).ToList();
        foreach (var g in r.Setup)
        {
            g.Key = Cut(g.Key, 20);
            g.De = Cut(g.De, 80);
            g.En = Cut(g.En, 80);
            g.Headline = Cut(g.Headline, 200);
            g.Rows = (g.Rows ?? []).Take(60).Where(x => x != null).ToList();
            foreach (var x in g.Rows)
            {
                x.De = Cut(x.De, 80);
                x.En = Cut(x.En, 80);
                x.Value = Cut(x.Value, 300);
                x.Section = x.Section is null ? null : Cut(x.Section, 40);
            }
        }
        if (r.When > DateTime.Now.AddDays(2) || r.When.Year < 2020) r.When = DateTime.Now;
        return r.Tests.Count > 0;
    }
}

/// <summary>Ergebnis eines Imports: neu aufgenommene Läufe und solche, die schon da waren.</summary>
public sealed record ImportResult(List<BenchRun> Added, int AlreadyThere);
