using System.Text.Json;
using System.Text.Json.Serialization;
using GimboBench.Core.Util;

namespace GimboBench.Core.Settings;

public enum UpdateMode
{
    /// <summary>Nicht von selbst suchen (nur per Knopf).</summary>
    Manual,
    /// <summary>Beim Start suchen und Bescheid geben.</summary>
    Notify,
    /// <summary>Beim Start suchen, herunterladen und beim nächsten Beenden bzw. sofort (wenn kein Test läuft) einspielen.</summary>
    Automatic,
}

public enum GpuQuality
{
    Medium,
    High,
    Ultra,
    Extreme,
}

public sealed class WindowPlace
{
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public double Width { get; set; }
    public double Height { get; set; }
    public bool Maximized { get; set; }
}

/// <summary>Alle Einstellungen, als JSON unter %APPDATA%\Gimbo Bench\settings.json.</summary>
public sealed class AppSettings
{
    public static string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Gimbo Bench");

    public static string FilePath => Path.Combine(Folder, "settings.json");

    public UiLanguage Language { get; set; } = UiLanguage.Auto;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool ShowTrayIcon { get; set; } = true;
    public bool CloseToTray { get; set; }
    public bool HighPriority { get; set; } = true;

    /// <summary>Aufwärmen vor Prozessor-, Grafik- und Komplett-Test in Sekunden; 0 = aus.</summary>
    public int WarmupSeconds { get; set; } = 30;
    public bool PlaySound { get; set; } = true;
    public int LastSettingsTab { get; set; }
    public int SystemLiveSeconds { get; set; } // Systemseite neu lesen, 0 = aus
    public WindowPlace? Window { get; set; }

    public UpdateMode Updates { get; set; } = UpdateMode.Notify;
    public bool IncludePrerelease { get; set; }
    public DateTime LastUpdateCheck { get; set; }
    /// <summary>Version, die nach einem Update nicht startete (die App ging zurück): nicht wieder automatisch installieren, nur auf Knopfdruck.</summary>
    public string SkippedUpdate { get; set; } = "";

    public int CpuSeconds { get; set; } = 10;
    public bool CpuSingle { get; set; } = true;
    public bool CpuMulti { get; set; } = true;

    public int GpuAdapter { get; set; } = -1; // veraltet: Platz in der Windows-Liste, wird beim Start in GpuKey übernommen
    /// <summary>Gewählte Karte über ihre Gerätenummern, weil Windows die Reihenfolge ändert (z. B. „Hohe Leistung“); leer = schnellste.</summary>
    public string GpuKey { get; set; } = "";
    public int GpuWidth { get; set; } = 2560;
    public int GpuHeight { get; set; } = 1440;
    public bool GpuFullscreen { get; set; }
    public GpuQuality GpuQuality { get; set; } = GpuQuality.Ultra;
    public bool GpuShowHud { get; set; } = true;
    public int GpuScaling { get; set; } = 100; // Renderauflösung in Prozent (Hochskalierung)
    public int GpuUpscaler { get; set; } // 0 = eingebaut (temporal), 1 = DLSS, 2 = FSR, 3 = XeSS
    public bool GpuFrameGen { get; set; } // Bildgenerierung des gewählten Verfahrens (nicht mit TSR)
    public bool GpuRayTracing { get; set; } = true;

    /// <summary>Weltenreise im Einzeltest: abgewählte Zonen (neue Zonen sind so von selbst dabei) und abgeschaltete Techniken; beides kostet die Punkte.</summary>
    public List<string> GpuSkipZones { get; set; } = [];
    public List<string> GpuOff { get; set; } = [];

    public int MemSizeMb { get; set; } = 1024;

    /// <summary>Mindestens die Standardwerte, je Art nur, was sie misst: kürzere Messzeit ohne Aufwärmen bleibt im kurzen Leistungshoch
    /// der Prozessoren, eine kleine Testdatei passt in den schnellen Zwischenspeicher einer SSD.</summary>
    public bool StandardMeasuring(string kind) => kind switch
    {
        "cpu" => CpuSeconds >= 10 && WarmupSeconds >= 15,
        "gpu" => WarmupSeconds >= 15,
        "mem" => MemSizeMb >= 1024,
        "disk" => DiskSizeMb >= 1024 && DiskSeconds >= 5,
        _ => CpuSeconds >= 10 && WarmupSeconds >= 15 && MemSizeMb >= 1024 && DiskSizeMb >= 1024 && DiskSeconds >= 5,
    };

    public string DiskDrive { get; set; } = "";
    public int DiskSizeMb { get; set; } = 1024;
    public int DiskSeconds { get; set; } = 5;
    public bool DiskWrite { get; set; } = true;

    /// <summary>Dauer des Stabilitätstests in Minuten; 0 = bis man ihn beendet.</summary>
    public int StressMinutes { get; set; } = 15;

    /// <summary>Prozessorlast: 0 Hitze (Vektor), 1 gemischt, 2 Kern für Kern (Boost).</summary>
    public int StressCpuMode { get; set; }
    public bool StressStopOnError { get; set; } = true;
    public int StressMemPercent { get; set; } = 70;
    public int StressGpuTempLimit { get; set; } = 90;

    /// <summary>Stabilitätstest endet, wenn der Prozessor heißer wird (nur mit Sensor-Helfer); 100, weil Ryzen 7000/9000 ab Werk auf 95 °C regeln, viele Intel auf 100 °C.</summary>
    public int StressCpuTempLimit { get; set; } = 100;

    /// <summary>Einmalig die alte Vorgabe 95 °C auf 100 °C gehoben; false in älteren Dateien.</summary>
    public bool CpuLimitRaised { get; set; }

    public int HistoryKeep { get; set; } = 200;

    /// <summary>Online-Liste (Ergebnisse aller Nutzer) von GitHub laden: Seite „Online“ und ähnliche Systeme.</summary>
    public bool OnlineResults { get; set; } = true;

    /// <summary>Geheimer Schlüssel zum Entfernen eigener geteilter Ergebnisse (verlässt den PC nur beim Entfernen).</summary>
    public string OnlineKey { get; set; } = "";

    /// <summary>Gesendete Ergebnisse, die noch nicht in der Online-Liste stehen (die Prüfung läuft alle paar Minuten).</summary>
    public List<string> OnlinePending { get; set; } = [];

    /// <summary>Eigene Ergebnisse, die zuletzt in der Online-Liste standen: gilt auch, wenn die Liste aus oder offline ist.</summary>
    public List<string> OnlineShared { get; set; } = [];

    /// <summary>Lokal gelöscht, online noch zu entfernen: wird gesendet, sobald der Dienst erreichbar ist.</summary>
    public List<string> OnlineRemove { get; set; } = [];

    /// <summary>Eigene, früher über GitHub geteilte Ergebnisse: lassen sich nur dort entfernen.</summary>
    public List<string> OnlineViaGithub { get; set; } = [];

    /// <summary>Von hier aus aus der Online-Liste genommen: die Prüfung nimmt sie nie wieder an, also nicht als geteilt zählen und nicht neu teilen.</summary>
    public List<string> OnlineGone { get; set; } = [];

    /// <summary>
    /// Mit <see cref="OnlineKey"/> geteilt, also von hier aus entfernbar. Ein in eine neue Installation übernommener Verlauf führt geteilte Läufe
    /// mit einem anderen Schlüssel: die lehnt der Dienst beim Entfernen ab. null = noch nicht geführt (vor 1.9.8), siehe <see cref="Clamp"/>.
    /// </summary>
    public List<string>? OnlineMine { get; set; }

    [JsonIgnore]
    public bool LoadFailed { get; private set; }

    /// <summary>Vorführung und Screenshots: nie speichern, sonst überschrieben sie die echten Einstellungen samt Online-Schlüssel.</summary>
    [JsonIgnore]
    public bool ReadOnly { get; init; }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    /// <summary>Die alte Datei war unlesbar und liegt jetzt als <c>settings.json.kaputt-…</c> daneben; es gelten Standardwerte.</summary>
    [JsonIgnore]
    public bool RecoveredFromBadFile { get; private set; }

    /// <summary>Kennungen aus einer Liste der kaputten Datei retten (bei der Warteliste samt „|Zeit“).</summary>
    private static List<string> RescueIds(string text, string name) =>
        RescueList(text, name) is { } list
            ? [.. System.Text.RegularExpressions.Regex.Matches(list, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}(\|[0-9T:.+Z -]{1,40})?").Select(x => x.Value)]
            : [];

    /// <summary>Inhalt der Liste, nur wenn sie vollständig (mit „]“) in der Datei steht.</summary>
    private static string? RescueList(string text, string name) =>
        System.Text.RegularExpressions.Regex.Match(text, $"\"{name}\"\\s*:\\s*\\[([^\\]]*)\\]") is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>Online-Schlüssel aus einer kaputten Datei: ohne ihn lassen sich früher geteilte Ergebnisse nicht mehr entfernen.</summary>
    public static string RescueKey(string text) =>
        System.Text.RegularExpressions.Regex.Match(text, "\"OnlineKey\"\\s*:\\s*\"([A-Za-z0-9_-]{16,128})\"") is { Success: true } m ? m.Groups[1].Value : "";

    public static AppSettings Load()
    {
        string text;
        try
        {
            if (!File.Exists(FilePath)) return Clamped(new AppSettings { CpuLimitRaised = true });
            text = ReadWithRetry(FilePath);
        }
        catch
        {
            // gesperrt oder keine Rechte: Standardwerte, aber die Datei nicht überschreiben
            return Clamped(new AppSettings { LoadFailed = true, CpuLimitRaised = true });
        }
        try
        {
            var s = JsonSerializer.Deserialize<AppSettings>(text, Json) ?? new AppSettings();
            s.Clamp();
            return s;
        }
        catch (JsonException)
        {
            // kaputt (von Hand geändert, ältere Version): beiseitelegen und mit Standardwerten weiter, Speichern bleibt möglich
            try
            {
                File.Move(FilePath, FilePath + ".kaputt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                // ohne Schlüssel und Listen ließen sich geteilte Ergebnisse nie mehr entfernen
                return Clamped(new AppSettings
                {
                    RecoveredFromBadFile = true, CpuLimitRaised = true, OnlineKey = RescueKey(text),
                    OnlineShared = RescueIds(text, nameof(OnlineShared)), OnlineRemove = RescueIds(text, nameof(OnlineRemove)), OnlineViaGithub = RescueIds(text, nameof(OnlineViaGithub)),
                    OnlinePending = RescueIds(text, nameof(OnlinePending)), OnlineGone = RescueIds(text, nameof(OnlineGone)),
                    // schon übernommen: retten, sonst nähme die Übernahme mit anderem Schlüssel Geteiltes wieder auf
                    OnlineMine = RescueList(text, nameof(OnlineMine)) is null ? null : RescueIds(text, nameof(OnlineMine)),
                });
            }
            catch
            {
                return Clamped(new AppSettings { LoadFailed = true, CpuLimitRaised = true });
            }
        }
    }

    /// <summary>Auch ohne lesbare Datei: Listen anlegen und eigene geteilte Läufe übernehmen, sonst wäre nach dem ersten Teilen nichts entfernbar.</summary>
    private static AppSettings Clamped(AppSettings s)
    {
        s.Clamp();
        return s;
    }

    /// <summary>Sicherung oder Virenscanner halten die Datei oft nur kurz: sonst bliebe die ganze Sitzung bei Standardwerten, ohne zu speichern.</summary>
    private static string ReadWithRetry(string file, int attempts = 6)
    {
        for (int i = 1; ; i++)
        {
            try
            {
                return File.ReadAllText(file);
            }
            catch (Exception ex) when (i < attempts && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(150 * i);
            }
        }
    }

    /// <summary>Werte aus einer von Hand geänderten oder alten Datei auf gültige Bereiche bringen.</summary>
    public void Clamp()
    {
        CpuSeconds = Math.Clamp(CpuSeconds, 3, 120);
        WarmupSeconds = Math.Clamp(WarmupSeconds, 0, 120);
        GpuWidth = Math.Clamp(GpuWidth, 640, 7680);
        GpuHeight = Math.Clamp(GpuHeight, 360, 4320);
        GpuScaling = Math.Clamp(GpuScaling, 33, 100);
        GpuUpscaler = Math.Clamp(GpuUpscaler, 0, 3);
        GpuSkipZones = [.. (GpuSkipZones ?? []).Where(Bench.Worlds.WorldCatalog.SafeId).Distinct()];
        GpuOff = [.. (GpuOff ?? []).Where(Bench.Worlds.WorldCatalog.SafeId).Distinct()];
        MemSizeMb = Math.Clamp(MemSizeMb, 256, 16384);
        DiskSizeMb = Math.Clamp(DiskSizeMb, 64, 65536);
        DiskSeconds = Math.Clamp(DiskSeconds, 2, 60);
        StressMinutes = Math.Clamp(StressMinutes, 0, 24 * 60);
        StressCpuMode = Math.Clamp(StressCpuMode, 0, 2);
        StressMemPercent = Math.Clamp(StressMemPercent, 10, 90);
        StressGpuTempLimit = Math.Clamp(StressGpuTempLimit, 60, 105);
        StressCpuTempLimit = Math.Clamp(StressCpuTempLimit, 60, 110);
        if (!CpuLimitRaised)
        {
            // die alte Vorgabe brach Ryzen 7000/9000 im Normalbetrieb ab; wer danach bewusst 95 wählt, behält sie
            if (StressCpuTempLimit == 95) StressCpuTempLimit = 100;
            CpuLimitRaised = true;
        }
        HistoryKeep = Math.Clamp(HistoryKeep, 10, 5000);
        // „null“ von Hand ist gültiges JSON: ohne das stürzte jeder Start ab
        SkippedUpdate ??= "";
        GpuKey ??= "";
        DiskDrive ??= "";
        OnlineKey ??= "";
        static List<string> Clean(List<string>? list) => [.. (list ?? []).Where(s => s != null)];
        OnlinePending = Clean(OnlinePending);
        OnlineShared = Clean(OnlineShared);
        OnlineRemove = Clean(OnlineRemove);
        OnlineViaGithub = Clean(OnlineViaGithub);
        OnlineGone = Clean(OnlineGone);
        // einmalig übernehmen: mit vorhandenem Schlüssel war bisher alles Geteilte von hier; ohne Schlüssel ist nichts von hier entfernbar
        OnlineMine = OnlineMine != null ? Clean(OnlineMine)
            : OnlineKey.Length >= 32
                ? [.. OnlineShared.Concat(OnlinePending.Select(Online.OnlineQueue.Id)).Concat(OnlineGone.Select(Online.OnlineQueue.Id)).Concat(OnlineRemove)
                      .Distinct(StringComparer.OrdinalIgnoreCase)]
                : [];
    }

    /// <summary>false, wenn nicht gespeichert wurde (Datei beim Start unlesbar oder Schreibfehler).</summary>
    public bool Save()
    {
        if (LoadFailed || ReadOnly) return false; // unlesbare Datei nicht mit Standardwerten überschreiben
        try
        {
            Directory.CreateDirectory(Folder);
            Util.Files.ReplaceDurably(FilePath, JsonSerializer.Serialize(this, Json));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
