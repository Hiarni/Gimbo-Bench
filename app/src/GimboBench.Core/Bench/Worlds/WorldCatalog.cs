using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench.Worlds;

/// <summary>
/// Eine 3D-Welt für den Grafiktest. Jede Welt ist ein eigenes, fertig gebautes Programm in einem Unterordner von
/// <c>worlds</c> (neben der EXE oder in %LOCALAPPDATA%\Gimbo Bench\worlds) mit einer <c>world.json</c>, die beschreibt,
/// wie sie gestartet wird. So bleibt Gimbo Bench selbst klein, die großen Welten kommen nur bei Bedarf dazu.
/// </summary>
public sealed class WorldInfo
{
    public string Id { get; set; } = "";
    public string De { get; set; } = "";
    public string En { get; set; } = "";
    public string DescDe { get; set; } = "";
    public string DescEn { get; set; } = "";

    /// <summary>Eingesetzte Technik (für die Kärtchen), z. B. „Lumen“, „Nanite“, „Raytracing“.</summary>
    public List<string> Tech { get; set; } = [];

    /// <summary>Startdatei relativ zum Ordner der Welt.</summary>
    public string Exe { get; set; } = "";

    /// <summary>Vorschaubild relativ zum Ordner der Welt.</summary>
    public string Preview { get; set; } = "preview.jpg";

    /// <summary>Länge des Kameraflugs in Sekunden.</summary>
    public double Seconds { get; set; } = 60;

    /// <summary>Bilder/s des Referenz-PCs bei 2560 × 1440, Stufe Ultra, ohne Hochskalierung (= 10 000 Punkte).</summary>
    public double ReferenceFps { get; set; } = 60;

    /// <summary>Stand der Welt. Ändert sich ihre Last oder der Referenzwert, steigt die erste Stelle: Läufe verschiedener Hauptversionen gelten dann als verschiedene Tests.</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>Kapitel einer Weltenreise: Zonen mit eigenem Referenzwert und eigenen Szenen. Leer bei einer einzelnen Welt.</summary>
    public List<WorldInfo> Chapters { get; set; } = [];

    /// <summary>Szenen eines Kapitels mit Startzeit in Sekunden (die Kamerafahrt ist fest, also stehen sie hier).</summary>
    public List<WorldScene> Scenes { get; set; } = [];

    /// <summary>Adresse des Pakets (ZIP), wenn die Welt geladen werden kann; ohne sie gilt sie als geplant.
    /// Geladen wird nur, was in <see cref="WorldInstaller"/> mit fester Prüfsumme steht, nicht diese Adresse.</summary>
    public string? DownloadUrl { get; set; }

    [JsonIgnore] public string Folder { get; set; } = "";
    [JsonIgnore] public string Name => L.T(De, En);
    [JsonIgnore] public string Description => L.T(DescDe, DescEn);
    [JsonIgnore] public string ExePath => Folder.Length == 0 ? "" : Path.Combine(Folder, Exe);
    [JsonIgnore] public string PreviewPath => Folder.Length == 0 ? "" : Path.Combine(Folder, Preview);
    [JsonIgnore] public bool Installed => Exe.Length > 0 && File.Exists(ExePath);
    [JsonIgnore] public int Major => int.TryParse(Version.Split('.')[0], out int m) && m > 0 ? m : 1;
    [JsonIgnore] public string TestId => "gpu.world." + Id + (Major > 1 ? "-v" + Major : "");
}

public static class WorldCatalog
{
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>Ordner, in denen nach Welten gesucht wird: neben der EXE, dann im Benutzerordner (dorthin wird geladen).</summary>
    public static IEnumerable<string> Roots()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "worlds");
        yield return UserRoot;
    }

    public static string UserRoot => TestRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gimbo Bench", "worlds");

    /// <summary>Nur für Tests: Benutzerordner der Welten umlenken.</summary>
    internal static string? TestRoot { get; set; }

    /// <summary>Alle gefundenen Welten (erste Fundstelle je Id gewinnt).</summary>
    public static List<WorldInfo> Load()
    {
        var found = new Dictionary<string, WorldInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in Roots())
        {
            if (!Directory.Exists(root)) continue;
            foreach (var dir in Directory.EnumerateDirectories(root))
            {
                var file = Path.Combine(dir, "world.json");
                if (!File.Exists(file)) continue;
                try
                {
                    var w = JsonSerializer.Deserialize<WorldInfo>(File.ReadAllText(file), Json);
                    if (w is null || !Valid(w, dir) || found.ContainsKey(w.Id)) continue;
                    w.Folder = dir;
                    foreach (var c in w.Chapters)
                    {
                        c.Seconds = Math.Clamp(double.IsFinite(c.Seconds) ? c.Seconds : 60, 10, 600);
                        c.Scenes = c.Scenes?.Where(s => s is not null).ToList() ?? [];
                    }
                    // eine Reise dauert so lang wie ihre Zonen (Startparameter, Zeitgrenze und Banner rechnen damit)
                    if (w.Chapters.Count > 0) w.Seconds = w.Chapters.Sum(c => c.Seconds);
                    w.Seconds = Math.Clamp(double.IsFinite(w.Seconds) ? w.Seconds : 60, 10, 3600); // sonst kippte die Zeitgrenze für hängende Welten
                    found[w.Id] = w;
                }
                catch
                {
                    // kaputte Beschreibung: Welt überspringen
                }
            }
        }
        return [.. found.Values.OrderBy(w => w.Id, StringComparer.Ordinal)];
    }

    /// <summary>Harmlose Kennung: nur Kleinbuchstaben, Ziffern und Bindestrich (landet in Pfaden und auf der Befehlszeile der Welt).</summary>
    public static bool SafeId(string? id) => id is not null && System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9-]{1,40}$");

    /// <summary>
    /// Nur Welten, deren Kennung harmlos ist (sie steht in den Startparametern) und deren Programm und Vorschaubild im eigenen Ordner liegen
    /// (sonst startete eine Beschreibung ein beliebiges Programm oder lüde ein Bild von einer Netzwerkadresse).
    /// </summary>
    internal static bool Valid(WorldInfo w, string dir)
    {
        bool Inside(string rel)
        {
            if (rel.Length == 0) return true;
            if (Path.IsPathRooted(rel)) return false;
            var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            return Path.GetFullPath(Path.Combine(dir, rel)).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        w.Chapters ??= [];
        w.Version ??= "1.0.0";
        // Zonen: harmlose, eindeutige Kennung, eigener Referenzwert, keine Zonen in Zonen
        bool chapters = w.Chapters.All(c => c is not null && SafeId(c.Id) && (c.Chapters?.Count ?? 0) == 0 && double.IsFinite(c.ReferenceFps) && c.ReferenceFps > 0)
                        && w.Chapters.Select(c => c.Id).Append(w.Id).Distinct().Count() == w.Chapters.Count + 1;
        return SafeId(w.Id) && chapters && Inside(w.Exe) && Inside(w.Preview);
    }
}

public sealed class WorldScene
{
    public double T { get; set; }
    public string De { get; set; } = "";
    public string En { get; set; } = "";
}

/// <summary>Einstellungen eines Laufs in einer Welt.</summary>
public sealed class WorldRunOptions
{
    public int Width { get; init; } = 2560;
    public int Height { get; init; } = 1440;
    public bool Fullscreen { get; init; }

    /// <summary>0 = Mittel, 1 = Hoch, 2 = Ultra, 3 = Extrem.</summary>
    public int Quality { get; init; } = 2;

    /// <summary>Auflösung, in der gerechnet wird, in Prozent (100 = nativ, darunter wird hochskaliert).</summary>
    public int Scaling { get; init; } = 100;

    /// <summary>Hochskalierung: 0 = eingebaut (temporal), 1 = DLSS, 2 = FSR, 3 = XeSS. Kann die Karte das Verfahren nicht, läuft TSR.</summary>
    public int Upscaler { get; init; }

    /// <summary>Bildgenerierung des gewählten Verfahrens (DLSS-FG, FSR-FG, XeSS-FG); gemessen werden weiter die berechneten Bilder.</summary>
    public bool FrameGen { get; init; }

    public bool RayTracing { get; init; } = true;

    /// <summary>Einzeltest: nur diese Kapitel (Ids aus world.json); leer = alle.</summary>
    public IReadOnlyList<string> Zones { get; init; } = [];

    /// <summary>Einzeltest: abgeschaltete Techniken (volnebel, wolken, megalights, spiegelungen, fell, unschaerfe); leer = alle an.</summary>
    public IReadOnlyList<string> Off { get; init; } = [];

    public bool Hud { get; init; } = true;
    public bool German { get; init; } = true;

    /// <summary>Aktuelle Sensorwerte für die Anzeige in der Welt (alle 0,5 s in eine Datei geschrieben, Welt liest sie mit); null = keine.</summary>
    public Func<Sensors.SensorSnapshot>? Live { get; init; }
}

/// <summary>Ergebnis eines Laufs: Bildzeiten in Millisekunden aus der Messphase.</summary>
public sealed class WorldRunResult
{
    public List<double> FrameMs { get; set; } = [];
    public double Seconds { get; set; }
    public bool Aborted { get; set; }
    public string? Error { get; set; }

    /// <summary>Tatsächliche Bildgröße und Hochskalierung, wie die Welt sie meldet (0 bzw. leer: alte Welt ohne diese Angaben).</summary>
    public int ResX { get; set; }
    public int ResY { get; set; }
    public string? Upscaler { get; set; }

    /// <summary>Gezeigte je berechnete Bilder (2 mit Bildgenerierung); die Bildzeiten zählen die berechneten.</summary>
    public int FrameGen { get; set; }

    /// <summary>Wirklich in der Referenzgröße und nativ gerechnet: ein Fenster größer als der Bildschirm verkleinert die Welt, dann gäbe es Punkte für weniger Pixel.</summary>
    public bool RenderedAtReference => ResX == 2560 && ResY == 1440 && Upscaler is null or "" or "TSR";

    /// <summary>Weltenreise: Bildzeiten je Kapitel (Zone).</summary>
    public List<WorldPart> Worlds { get; set; } = [];

    /// <summary>Durchschnitt aus der Summe der Bildzeiten (nicht aus der gemeldeten Dauer), wie in der Weltenreise.</summary>
    public double AvgFps => AvgFpsOf(FrameMs);

    public static double AvgFpsOf(IReadOnlyCollection<double> ms)
    {
        double sum = ms.Sum();
        return ms.Count == 0 || sum <= 0 ? 0 : ms.Count * 1000.0 / sum;
    }

    /// <summary>1 % Tiefstwert: Durchschnitt der langsamsten 1 % der Bilder, als Bilder/s.</summary>
    public double Low1Fps => LowFps(FrameMs, 0.01);

    public double P99Ms => PercentileMs(FrameMs, 0.99);

    /// <summary>Tiefstwert: Schnitt der langsamsten Bilder (Anteil share), als Bilder/s; unter 20 Bildern 0.</summary>
    public static double LowFps(IReadOnlyCollection<double> ms, double share)
    {
        if (ms.Count < 20) return 0;
        int n = Math.Max(1, (int)(ms.Count * share));
        return 1000.0 / ms.OrderByDescending(x => x).Take(n).Average();
    }

    public static double PercentileMs(IReadOnlyCollection<double> ms, double p) =>
        ms.Count == 0 ? 0 : ms.OrderBy(x => x).ElementAt((int)Math.Min(ms.Count - 1, Math.Ceiling(ms.Count * p) - 1));
}

/// <summary>Ein Kapitel der Weltenreise im Ergebnis.</summary>
public sealed class WorldPart
{
    public string Id { get; set; } = "";
    public double Seconds { get; set; }
    public List<double> FrameMs { get; set; } = [];
}

/// <summary>
/// Startet eine Welt und liest ihr Ergebnis. Schnittstelle zur Welt (Befehlszeile):
/// <c>-GimboOut="datei.json" -GimboSeconds=60 -GimboQuality=2 -GimboScaling=100 -GimboUpscaler=0 -GimboRT=1 -GimboHud=1 -GimboLang=de
/// -ResX=2560 -ResY=1440 -windowed|-fullscreen</c>, im Einzeltest dazu <c>-GimboZones=halle -GimboOff=volnebel,fell</c>. Die Welt schreibt am Ende <c>{ "frameMs": [...], "seconds": .. }</c>,
/// eine Weltenreise statt der Bildzeiten <c>"worlds": [ { "id", "seconds", "frameMs": [...] } ]</c> (Szenen stehen fest in ihrer world.json).
/// Esc in der Welt bricht ab (dann fehlt die Datei oder sie trägt "aborted": true).
/// </summary>
public static class WorldRunner
{
    public static async Task<WorldRunResult> RunAsync(WorldInfo world, WorldRunOptions o, CancellationToken ct)
    {
        if (!world.Installed) throw new FileNotFoundException(L.T("Die Welt ist nicht installiert.", "The world is not installed."), world.ExePath);
        var outFile = Path.Combine(Path.GetTempPath(), "Gimbo Bench", $"world-{world.Id}-{Guid.NewGuid():N}.json");
        var liveFile = Path.ChangeExtension(outFile, ".live.json");
        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        using var liveStop = new CancellationTokenSource();
        try
        {
            var inv = CultureInfo.InvariantCulture;
            var args = new List<string>
            {
                $"-GimboOut=\"{outFile}\"",
                "-GimboSeconds=" + world.Seconds.ToString(inv),
                "-GimboQuality=" + o.Quality.ToString(inv),
                "-GimboScaling=" + o.Scaling.ToString(inv),
                "-GimboUpscaler=" + o.Upscaler.ToString(inv),
                "-GimboRT=" + (o.RayTracing ? "1" : "0"),
                "-GimboFrameGen=" + (o.FrameGen && o.Upscaler > 0 ? "1" : "0"),
                "-GimboHud=" + (o.Hud ? "1" : "0"),
                "-GimboLang=" + (o.German ? "de" : "en"),
                $"-ResX={o.Width}",
                $"-ResY={o.Height}",
                "-ForceRes", // sonst begrenzt die Engine das Fenster auf die Bildschirmgröße
                o.Fullscreen ? "-fullscreen" : "-windowed",
                "-nosplash",
                "-NoVerifyGC",
                "-unattended",
            };
            // nur einfache Kennungen auf die Befehlszeile (keine Leerzeichen, Anführungszeichen oder weiteren Argumente)
            if (o.Zones.Where(WorldCatalog.SafeId).ToList() is { Count: > 0 } zones) args.Add("-GimboZones=" + string.Join(',', zones));
            if (o.Off.Where(WorldCatalog.SafeId).ToList() is { Count: > 0 } off) args.Add("-GimboOff=" + string.Join(',', off));
            if (o.Live is { } live)
            {
                args.Add($"-GimboLive=\"{liveFile}\"");
                _ = WriteLiveAsync(live, liveFile, liveStop.Token);
            }
            var psi = new ProcessStartInfo(world.ExePath, string.Join(' ', args))
            {
                UseShellExecute = false,
                WorkingDirectory = world.Folder,
            };
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Start failed");
            Running = p;
            // eine hängende Welt beendet sich nie: nach doppelter Flugzeit plus 10 Minuten (Shader beim ersten Start, Laden der Zonen) gilt sie als eingefroren
            using var hang = CancellationTokenSource.CreateLinkedTokenSource(ct);
            hang.CancelAfter(TimeSpan.FromSeconds(world.Seconds * 2 + 600));
            bool hung = false;
            try
            {
                await p.WaitForExitAsync(hang.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    p.Kill(true);
                    p.WaitForExit(5000); // erst dann ist die Ergebnisdatei sicher freigegeben
                }
                catch { }
                if (ct.IsCancellationRequested) return new WorldRunResult { Aborted = true };
                hung = true;
            }
            finally
            {
                Running = null;
            }
            // hing sie erst beim Beenden, ist ihr Ergebnis schon geschrieben und gilt
            var r = Read(outFile);
            if (r is not null) return r;
            if (hung) return new WorldRunResult { Error = L.T("Die Welt reagierte nicht mehr und wurde beendet.", "The world stopped responding and was closed.") };
            // ohne Ergebnis und mit Fehlercode: abgestürzt (Esc beendet die Welt mit Code 0)
            return p.ExitCode != 0
                ? new WorldRunResult { Error = L.T($"Die Welt ist abgestürzt (Code {p.ExitCode}).", $"The world crashed (code {p.ExitCode}).") }
                : new WorldRunResult { Aborted = true };
        }
        finally
        {
            liveStop.Cancel();
            try { File.Delete(outFile); } catch { }
            try { File.Delete(liveFile); } catch { }
        }
    }

    /// <summary>Sensorwerte für die Anzeige in der Welt: flaches JSON, fehlende Werte als -1; über eine Zwischendatei, damit die Welt nie halbe Dateien liest.</summary>
    private static async Task WriteLiveAsync(Func<Sensors.SensorSnapshot> live, string file, CancellationToken ct)
    {
        var tmp = file + ".tmp";
        while (!ct.IsCancellationRequested)
        {
            try
            {
                File.WriteAllText(tmp, LiveJson(live()));
                File.Move(tmp, file, true);
            }
            catch (IOException) { }      // Welt liest gerade: nächster Takt
            catch (UnauthorizedAccessException) { }
            try { await Task.Delay(500, ct).ConfigureAwait(false); } catch (OperationCanceledException) { break; }
        }
        try { File.Delete(tmp); } catch { }
    }

    internal static string LiveJson(Sensors.SensorSnapshot s)
    {
        static double V(double x) => double.IsFinite(x) ? Math.Round(x, 1) : -1;
        return JsonSerializer.Serialize(new Dictionary<string, double>
        {
            ["cpuLoad"] = V(s.CpuLoad), ["cpuMhz"] = V(s.CpuMhz), ["cpuTemp"] = V(s.CpuTemp), ["cpuPower"] = V(s.CpuPower),
            ["gpuLoad"] = V(s.GpuLoad), ["gpuMhz"] = V(s.GpuMhz), ["gpuTemp"] = V(s.GpuTemp), ["gpuPower"] = V(s.GpuPower), ["gpuFan"] = V(s.GpuFan),
            ["vramUsed"] = V(s.VramUsedGb), ["vramTotal"] = V(s.VramTotalGb), ["ramUsed"] = V(s.RamUsedGb), ["ramTotal"] = V(s.RamTotalGb),
        });
    }

    /// <summary>Ergebnisdatei der Welt lesen; null, wenn es keine gibt. Fehlende Listen und unsinnige Bildzeiten werden aussortiert.</summary>
    internal static WorldRunResult? Read(string file)
    {
        if (!File.Exists(file)) return null;
        WorldRunResult r;
        try
        {
            r = JsonSerializer.Deserialize<WorldRunResult>(File.ReadAllText(file), WorldCatalog.Json) ?? new WorldRunResult { Aborted = true };
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new WorldRunResult { Error = L.T("Das Ergebnis der Welt war unvollständig.", "The world's result was incomplete.") };
        }
        // ein Bild über 10 s ist kein Messwert mehr (und ließe die Auswertung je Sekunde ausufern)
        static List<double> Clean(List<double>? ms) => ms?.Where(x => x > 0 && x < 10_000).ToList() ?? [];
        r.FrameMs = Clean(r.FrameMs);
        r.Worlds = r.Worlds?.Where(w => w is not null).ToList() ?? [];
        foreach (var w in r.Worlds) w.FrameMs = Clean(w.FrameMs);
        if (r.FrameMs.Count == 0 && r.Worlds.Count > 0) r.FrameMs = [.. r.Worlds.SelectMany(w => w.FrameMs)];
        if (!(r.Seconds > 0)) r.Seconds = r.FrameMs.Sum() / 1000;
        if (r.FrameMs.Count == 0 && r.Error is null) r.Aborted = true;
        return r;
    }

    /// <summary>Die laufende Welt; beim Beenden der App wird sie mit beendet.</summary>
    public static Process? Running { get; private set; }

    public static void KillRunning()
    {
        try { Running?.Kill(true); } catch { }
    }

    /// <summary>Grund, warum ein Lauf in der Referenzeinstellung trotzdem keine Punkte bekam (null: Punkte gab es oder gar keine Messung).</summary>
    public static string? NoPointsReason(WorldRunResult r, WorldRunOptions o)
    {
        if (r.Error is not null || r.Aborted || !IsReference(o) || r.RenderedAtReference) return null;
        if (r.ResX <= 0) return L.T("Keine Punkte: diese Fassung der Welt meldet ihre Bildgröße nicht, bitte neu laden.", "No points: this version of the world does not report its resolution, please download it again.");
        string up = r.Upscaler is null or "" or "TSR" ? "" : " " + r.Upscaler;
        return L.T($"Keine Punkte: die Welt lief in {r.ResX} × {r.ResY}{up} statt 2560 × 1440 nativ (Vollbild nur mit einem 2560 × 1440-Bildschirm).",
                   $"No points: the world ran at {r.ResX} × {r.ResY}{up} instead of 2560 × 1440 native (full screen only with a 2560 × 1440 display).");
    }

    /// <summary>Was die Welt anders machte als gewählt (Verfahren fehlt auf dieser Karte) und was bei Bildgenerierung zu den FPS zu wissen ist; null, wenn nichts.</summary>
    public static string? SettingsNote(WorldRunResult r, WorldRunOptions o)
    {
        if (r.Error is not null || r.Aborted || string.IsNullOrEmpty(r.Upscaler)) return null; // alte Welt ohne diese Angabe
        string wanted = o.Upscaler switch { 1 => "DLSS", 2 => "FSR", 3 => "XeSS", _ => "TSR" };
        string ran = r.Upscaler == "DLAA" ? "DLSS" : r.Upscaler;
        if (wanted != ran)
            return L.T($"{wanted} läuft auf dieser Grafikkarte nicht, gemessen wurde mit {r.Upscaler}{(o.FrameGen ? " und ohne Bildgenerierung" : "")}.",
                       $"{wanted} is not available on this graphics card, measured with {r.Upscaler}{(o.FrameGen ? " and without frame generation" : "")}.");
        if (!o.FrameGen || o.Upscaler == 0) return null;
        return r.FrameGen > 1
            ? L.T($"Mit Bildgenerierung zeigt der Bildschirm {r.FrameGen}-mal so viele Bilder; die FPS hier zählen die berechneten.",
                  $"With frame generation the display shows {r.FrameGen} times as many frames; the FPS here count the rendered ones.")
            : L.T($"Bildgenerierung von {wanted} läuft auf dieser Grafikkarte nicht, gemessen wurde ohne.", $"{wanted} frame generation is not available on this graphics card, measured without it.");
    }

    /// <summary>Referenzeinstellung. FrameGen zählt nicht: Bildgenerierung braucht einen Hochskalierer, ohne ihn schaltet die Welt sie ab.</summary>
    public static bool IsReference(WorldRunOptions o) => o.Width == 2560 && o.Height == 1440 && o.Quality == 2 && o.Scaling == 100 && o.RayTracing && o.Upscaler == 0
        && o.Zones.Count == 0 && o.Off.Count == 0;

    /// <summary>
    /// Ergebnis eines Laufs als Testergebnisse: zuerst die Welt, bei einer Weltenreise danach jedes Kapitel mit eigenen Punkten und Bildzeiten.
    /// Der Gesamtwert der Reise ist das geometrische Mittel der Kapitel, wie in der Ergebnisansicht.
    /// </summary>
    public static List<TestResult> ToResults(WorldInfo world, WorldRunResult r, WorldRunOptions o)
    {
        var main = ToResult(world, r, o);
        if (world.Chapters.Count == 0) return [main];
        var list = new List<TestResult> { main };
        foreach (var c in world.Chapters)
            if (r.Worlds.FirstOrDefault(p => p.Id == c.Id && p.FrameMs.Count > 0) is { } p) // ohne Bilder gilt die Zone als nicht gemessen
            {
                var t = ToResult(c, new WorldRunResult { FrameMs = p.FrameMs, Seconds = p.Seconds, Error = r.Error, Aborted = r.Aborted, ResX = r.ResX, ResY = r.ResY, Upscaler = r.Upscaler }, o);
                t.Id = PartId(world, c);
                list.Add(t);
            }
        main.Series = null; // die Bildzeiten stehen in den Kapiteln (die ganze Reise überschritte die Grenze von 20 000 Werten je Test)
        int expected = o.Zones.Count == 0 ? world.Chapters.Count : world.Chapters.Count(c => o.Zones.Contains(c.Id));
        if (main.Error is null && list.Count != expected + 1)
            main.Error = L.T("Nicht alle Zonen wurden gemessen.", "Not all zones were measured.");
        main.Score = main.Error is null && IsReference(o) && r.RenderedAtReference ? Scoring.GeoMean(list.Skip(1).Select(t => t.Score)) : 0;
        return list;
    }

    /// <summary>Kennung des Tests einer Zone: die der Reise plus die Zone (gpu.world.weltenreise.bergwald).</summary>
    public static string PartId(WorldInfo tour, WorldInfo chapter) => tour.TestId + "." + chapter.Id;

    /// <summary>Test einer Zone (nicht die Reise selbst): zählt nicht als eigenes Ergebnis eines Laufs.</summary>
    public static bool IsPart(string id) => id.StartsWith("gpu.world.", StringComparison.Ordinal) && id.IndexOf('.', "gpu.world.".Length) > 0;

    /// <summary>Ergebnis eines Laufs als Testergebnis mit Punkten.</summary>
    public static TestResult ToResult(WorldInfo world, WorldRunResult r, WorldRunOptions o)
    {
        var t = new TestResult { Id = world.TestId, Category = BenchCategory.Gpu, De = world.De, En = world.En, Seconds = r.Seconds };
        if (r.Error is not null) t.Error = r.Error;
        else if (r.Aborted) t.Error = L.T("abgebrochen", "aborted");
        t.Metrics.Add(Metric.Of("fps", "Durchschnitt", "Average", r.AvgFps, "FPS"));
        t.Metrics.Add(Metric.Of("low1", "1 % Tiefstwert", "1% low", r.Low1Fps, "FPS"));
        t.Metrics.Add(Metric.Of("p99", "99. Perzentil", "99th percentile", r.P99Ms, "ms", false));
        // Punkte nur in der Referenzeinstellung (2560 × 1440, Ultra, nativ), sonst wären sie nicht vergleichbar
        t.Score = t.Error is null && IsReference(o) && r.RenderedAtReference ? Scoring.PointsFor(world.ReferenceFps, r.AvgFps) : 0;
        t.Series = [.. r.FrameMs.Select(v => Math.Round(v, 2))]; // 0,01 ms reicht, siehe ResultStore.Sanitize
        return t;
    }
}
