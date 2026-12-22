using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.Bench;
using GimboBench.Core.Results;
using GimboBench.Core.Sensors;
using GimboBench.Core.Settings;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Steuerung der App, immer nur ein Test; Tests laufen auf eigenen Threads, alles für die Oberfläche geht über den UI-Dispatcher.</summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    public static string AppVersion =>
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "1.0.0").Split('+')[0];

    private readonly Dispatcher _ui;
    private CancellationTokenSource? _cts;

    public MainViewModel(AppSettings settings, ResultStore store, bool demo)
    {
        _ui = Application.Current.Dispatcher;
        Settings = settings;
        Store = store;
        Demo = demo;
        _sharedIds = new(settings.OnlineShared, StringComparer.OrdinalIgnoreCase);
        if (settings.OnlineRemove.Count > 0) _ui.BeginInvoke(() => _ = FlushRemovals()); // beim letzten Mal offline gelöscht
        // Start immer auf der Übersicht und die Einstellungen bei „Allgemein“
        _page = "home";
        settings.LastSettingsTab = 0;
        Categories =
        [
            new CategoryCard(BenchCategory.Cpu, L.T("Prozessor", "Processor"), Res("CpuBrush")),
            new CategoryCard(BenchCategory.Gpu, L.T("Grafik", "Graphics"), Res("GpuBrush")),
            new CategoryCard(BenchCategory.Memory, L.T("Arbeitsspeicher", "Memory"), Res("MemBrush")),
            new CategoryCard(BenchCategory.Disk, L.T("Laufwerk", "Storage"), Res("DiskBrush")),
        ];
        BuildTestRows();
        LoadHistory();
        Store.Changed += () => _ui.BeginInvoke(LoadHistory);
    }

    public AppSettings Settings { get; }
    public ResultStore Store { get; }
    public SensorHub? Sensors { get; private set; }
    public bool Demo { get; }
    public string Version => AppVersion;

    internal static Brush Res(string key) => Application.Current.Resources[key] as Brush ?? Brushes.White;

    /// <summary>Hardware lesen und Sensoren starten (dauert einen Moment, deshalb nach dem ersten Bild).</summary>
    public async Task StartAsync()
    {
        var m = await Task.Run(() => Machine.Current);
        foreach (var g in await Task.Run(m.Groups)) SystemGroups.Add(g);
        _systemShape = SystemShape(SystemGroups);
        LoadLowLevel();
        RestartSystemLive(); // die Seite kann schon offen sein
        CpuName = m.CpuName;
        GpuName = m.GpuSummary;
        RamName = m.RamSummary;
        Categories[0].Hardware = m.CpuName;
        Categories[1].Hardware = m.GpuSummary;
        Categories[2].Hardware = m.RamSummary;
        var sys = Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\'); // wie LoadDrivesAsync: das Systemlaufwerk, nicht fest „C:“
        Categories[3].Hardware = (m.Disks.FirstOrDefault(d => d.Letters.Contains(sys, StringComparison.OrdinalIgnoreCase)) ?? m.Disks.FirstOrDefault())?.Model ?? "";
        if (!Demo) _ = Task.Run(Core.Bench.Disk.DiskBench.RemoveAllLeftovers);
        await LoadDrivesAsync();
        _drivesLoaded = true;
        LoadGpuAdapters();
        LoadWorlds();
        if (!Demo)
        {
            Sensors = await Task.Run(() => new SensorHub(m.BaseMhz, TimeSpan.FromSeconds(1)));
            Sensors.Updated += s => _ui.BeginInvoke(() => OnSensors(s));
            SelectSensorGpu();
            _ = StartHelperAsync();
        }
        RefreshOverview();
        // Online-Liste im Hintergrund (für „ähnliche Systeme“ auf der Übersicht); aus dem Zwischenspeicher, wenn frisch
        _ = EnsureOnline();
    }

    [ObservableProperty] private string _page;

    partial void OnPageChanged(string value)
    {
        TourReport = null; // der Bericht gehört zur Grafikseite
        if (value == "results" && SelectedRun == null) SelectedRun = Visible().FirstOrDefault();
        if (value == "online") _ = EnsureOnline();
        RestartSystemLive();
        // eingesteckte oder entfernte USB-Laufwerke und der freie Platz: nicht nur der Stand vom Start
        if (value is "disk" or "stress" && _drivesLoaded && CanStart && !Demo) _ = LoadDrivesAsync(refresh: true);
    }

    [RelayCommand]
    private void Navigate(string page) => Page = page;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart), nameof(HelperLocked), nameof(LowLevelLocked))]
    private bool _isBusy;

    [ObservableProperty] private string _busyKind = "";
    [ObservableProperty] private string _busyTitle = "";
    [ObservableProperty] private string _busyStatus = "";
    [ObservableProperty] private double _busyProgress;
    private string _notice = "";
    [ObservableProperty] private bool _noticeIsError;
    private int _noticeId;

    /// <summary>Hinweise schließen sich nach 10 Sekunden selbst, Fehler nach 20; ein neuer Hinweis startet die Zeit neu, auch derselbe Text noch einmal.</summary>
    public string Notice
    {
        get => _notice;
        set
        {
            // jede neue Meldung ist erst einmal ein Hinweis; Fehler setzen NoticeIsError danach (sonst erbte ein Hinweis den roten Punkt des vorigen Fehlers)
            NoticeIsError = false;
            if (value.Length > 0) HideNoticeLater(++_noticeId);
            SetProperty(ref _notice, value);
        }
    }

    /// <summary>Ein Stabilitätstest endete von selbst (Zeit um, Fehler, Schutz); Text ist das Urteil.</summary>
    public event Action<string>? StressFinished;

    private async void HideNoticeLater(int id)
    {
        // nur bei sichtbarem Fenster zählen: im Infobereich verschwände die Meldung ungesehen
        do
        {
            await _windowSeen.Task;
            await Task.Delay(TimeSpan.FromSeconds(10));
            if (id == _noticeId && NoticeIsError) await Task.Delay(TimeSpan.FromSeconds(10));
        } while (id == _noticeId && !WindowShown);
        if (id == _noticeId) Notice = "";
    }

    /// <summary>Auch nicht, solange der Sensor-Helfer eingerichtet oder ausgelesen wird: sonst fehlte dem Stresstest die CPU-Temperatur bzw. PawnIO läse mitten in der Messung.</summary>
    public bool CanStart => !IsBusy && !HelperBusy && !LowLevelBusy && !WorldInstalling;

    /// <summary>Für den Infobereich: kurzer Zustand.</summary>
    public event Action? BusyChanged;

    partial void OnIsBusyChanged(bool value) => BusyChanged?.Invoke();

    [RelayCommand]
    private void Cancel()
    {
        try { _cts?.Cancel(); } catch { }
        BusyStatus = L.T("Wird abgebrochen …", "Cancelling …");
    }

    /// <summary>Einen Test ausführen: nur einer gleichzeitig, höhere Priorität, Abbruch und Fehler sauber melden.</summary>
    private async Task Guard(string kind, string title, Func<CancellationToken, Task> work)
    {
        if (!CanStart) return;
        _clocks = new RunClocks();
        _runClock.Restart();
        // Einstellungen beim Start festhalten: wer sie während des Laufs ändert, macht ihn nicht nachträglich teilbar
        _standardKinds = new[] { "cpu", "gpu", "mem", "disk", "all" }.Where(Settings.StandardMeasuring).ToHashSet();
        BusyKind = kind;
        BusyTitle = title;
        IsBusy = true; // erst nach dem Titel: das Symbol im Infobereich liest ihn beim Wechsel auf „beschäftigt“
        BusyStatus = L.T("Vorbereiten …", "Preparing …");
        BusyProgress = 0;
        Notice = "";
        _warmupWarning = null;
        _cts = new CancellationTokenSource();
        KeepAwake.Set(true);
        var proc = Process.GetCurrentProcess();
        var prio = proc.PriorityClass;
        if (Settings.HighPriority)
        {
            try { proc.PriorityClass = ProcessPriorityClass.High; } catch { }
        }
        try
        {
            // Hardware-Angaben (auch einer von Hand gewählten Karte) vorab im Hintergrund lesen: sonst wartete SaveRun im Fenster-Thread
            // auf WMI/NVML (nach dem Hochfahren bis zu Minuten), und die Abfragen liefen neben der Messung
            var machine = await Task.Run(() => Machine.Current);
            var gpu = RunGpuName(machine); // im Fenster-Thread: liest die Kartenliste der Oberfläche
            await Task.Run(() =>
            {
                var groups = machine.Groups();
                if (!Demo && !string.Equals(gpu, groups.FirstOrDefault(g => g.Key == "gpu")?.Headline, StringComparison.OrdinalIgnoreCase))
                    SystemDetails.PrefetchGpu(gpu);
            });
            // ein laufender Live-Durchgang der Systemseite liefe sonst in die Messung hinein
            if (_systemRead is { IsCompleted: false } read) await Task.WhenAny(read, Task.Delay(Timeout.Infinite, _cts.Token));
            _cts.Token.ThrowIfCancellationRequested(); // während des Wartens abgebrochen: gar nicht erst anfangen
            await work(_cts.Token);
            if (_warmupWarning is { } warn)
            {
                Notice = Notice.Length > 0 ? warn + " " + Notice : warn;
                NoticeIsError = true;
            }
        }
        catch (OperationCanceledException)
        {
            Notice = L.T("Test abgebrochen.", "Test cancelled.");
            NoticeIsError = false;
        }
        catch (Exception ex)
        {
            // die Warnung des Aufwärmens (PC rechnet falsch, Treiber abgestürzt) ist hier oft die Erklärung
            Notice = (_warmupWarning is { } warn ? warn + " " : "") + L.T("Test fehlgeschlagen: ", "Test failed: ") + ex.Message;
            NoticeIsError = true;
            if (kind == "all") RunFailed?.Invoke(Notice);
        }
        finally
        {
            KeepAwake.Set(false);
            try { proc.PriorityClass = prio; } catch { }
            _cts.Dispose();
            _cts = null;
            IsBusy = false;
            BusyKind = "";
            BusyProgress = 0;
            StopTracerView();
            ResetLive(""); // sonst zeigt die nächste Testseite die Werte dieses Tests unter ihrer Einheit
        }
    }

    private HashSet<string> _standardKinds = [];

    /// <summary>Messkontext eines Abschnitts: Fortschritt von <paramref name="from"/> bis <paramref name="to"/> des Gesamtlaufs.</summary>
    private BenchContext Ctx(CancellationToken ct, double from, double to) => new(ct)
    {
        OnStatus = s => _ui.BeginInvoke(() => BusyStatus = s),
        OnProgress = p => _ui.BeginInvoke(() => BusyProgress = from + (to - from) * p),
        OnLive = s => _ui.BeginInvoke(() => OnLive(s)),
        OnResult = r => _ui.BeginInvoke(() => ApplyResult(r)),
    };

    // von Hand gewählte Karte: deren Name; automatisch die getestete nur, wenn sich die Karten seit dem Start geändert haben, sonst der gewohnte (gleicher PC = gleicher Eintrag online)
    private string RunGpuName(Machine m) =>
        ChosenAdapter?.Name ?? (_adaptersChanged && _adapters.FirstOrDefault(a => a.Index == AdapterIndex && !a.Software) is { } used
                                && !string.Equals(used.Name, m.GpuSummary, StringComparison.OrdinalIgnoreCase) ? used.Name : m.GpuSummary);

    private readonly AwakeClock _runClock = new();

    /// <summary>Lauf in den Verlauf schreiben und die Übersicht auffrischen. Wirft (Guard meldet den Grund), wenn der Lauf nichts taugt.</summary>
    private BenchRun SaveRun(string kind, List<TestResult> results)
    {
        // Deckel zu oder von Hand schlafen gelegt: die Schlafzeit zählte als Messzeit, die Werte wären viel zu niedrig
        if (_runClock.Slept > TimeSpan.FromSeconds(2))
            throw new InvalidOperationException(L.T("Der PC hat währenddessen geschlafen, die Werte stimmen nicht und wurden nicht gespeichert. Bitte noch einmal messen.",
                                                    "The PC was asleep in the meantime, the values are wrong and were not saved. Please run it again."));
        // ganz ohne Messwert (kein Grafiktreiber): ein leerer Eintrag verdrängte nur echte Läufe
        if (results.Count > 0 && results.All(r => r.Error != null && !r.Metrics.Any(m => m.Value > 0))) throw new InvalidOperationException(results[0].Error);
        var m = Machine.Current;
        var run = new BenchRun
        {
            Kind = kind,
            AppVersion = AppVersion,
            Cpu = m.CpuName,
            Gpu = RunGpuName(m),
            Ram = m.RamSummary,
            Os = m.Os,
            TestVersion = Scoring.TestVersion,
            StandardSettings = _standardKinds.Contains(kind),
            Tests = results,
        };
        var groups = m.Groups();
        Core.LowLevel.LowLevelStore.MergeIntoRam(groups, CurrentLowLevel); // nach einem Live-Durchgang ohne Änderung fehlen dort Timings und FCLK
        run.Setup = SystemDetails.Snapshot((Demo ? groups : SystemDetails.Fresh(groups, run.Gpu)).Concat(LowLevelForResults()));
        if (_clocks.ToGroup() is { } clock) run.Setup.Insert(0, clock);
        if (results.Count > 0 && !Demo)
        {
            // geteilte Läufe nicht wegkürzen: nur über sie lassen sie sich wieder aus der Online-Liste nehmen
            // Einstellungen unlesbar: welche Läufe geteilt sind, ist unbekannt, also nichts wegkürzen
            Store.Add(run, Settings.HistoryKeep, Settings.LoadFailed ? _ => true : IsProtected);
            // neue Messung: ähnliche Systeme dazu suchen (die Liste wird bei Bedarf neu geladen)
            _ = EnsureOnline();
            if (Store.SaveError != null)
            {
                Notice = L.T("Das Ergebnis konnte nicht gespeichert werden: ", "The result could not be saved: ") + Store.SaveError;
                NoticeIsError = true;
            }
        }
        return run;
    }

    public ObservableCollection<CategoryCard> Categories { get; }

    [ObservableProperty] private double _totalScore;
    [ObservableProperty] private string _totalWhen = "";
    [ObservableProperty] private string _cpuName = "";
    [ObservableProperty] private string _gpuName = "";
    [ObservableProperty] private string _ramName = "";

    public string TotalText => Fmt.Score(TotalScore);
    public double TotalFraction => Math.Clamp(TotalScore / (Scoring.Base * 2), 0, 1);

    public string TierText => Scoring.Tier(TotalScore) switch
    {
        0 => L.T("Noch kein Ergebnis", "No result yet"),
        1 => L.T("Einstieg", "Entry level"),
        2 => L.T("Solide", "Solid"),
        3 => L.T("Stark", "Strong"),
        4 => L.T("Sehr stark", "Very strong"),
        _ => L.T("Spitzenklasse", "Top class"),
    };

    public string TotalHint => TotalScore > 0
        ? L.T($"{TotalScore / Scoring.Base * 100:0} % des Referenz-PCs · {TotalWhen}", $"{TotalScore / Scoring.Base * 100:0} % of the reference PC · {TotalWhen}")
        : L.T($"Starte den Komplett-Test, er dauert rund {FullMinutes} Minuten.", $"Start the full benchmark, it takes about {FullMinutes} minutes.");

    /// <summary>Vier Minuten, dazu die Flugzeit einer installierten 3D-Welt (die Weltenreise läuft mit).</summary>
    private int FullMinutes => 4 + (Worlds.Count > 0 ? (int)Math.Round(TourChapters.Sum(c => c.Info.Seconds) / 60.0) : 0);

    partial void OnTotalScoreChanged(double value)
    {
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(TotalFraction));
        OnPropertyChanged(nameof(TierText));
        OnPropertyChanged(nameof(TotalHint));
    }

    partial void OnTotalWhenChanged(string value) => OnPropertyChanged(nameof(TotalHint));

    /// <summary>Je Kategorie der neueste Wert aus dem Verlauf; der Gesamtwert ist deren gewichtetes Mittel.</summary>
    private void RefreshOverview()
    {
        double sum = 0, w = 0;
        DateTime newest = default;
        foreach (var c in Categories)
        {
            // nur vollständige Messungen: ein schneller Lauf nur mit einem Kern zeigte sonst „−23 %“, obwohl nichts langsamer wurde
            var last = Store.Own.FirstOrDefault(r => r.TestVersion == Scoring.TestVersion && Scoring.Complete(r, c.Category) && r.CategoryScore(c.Category) > 0);
            c.Score = last?.CategoryScore(c.Category) ?? 0;
            c.When = last != null ? Fmt.Day(last.When) : "";
            if (c.Score > 0)
            {
                sum += Scoring.Weight(c.Category) * Math.Log(c.Score);
                w += Scoring.Weight(c.Category);
                if (last!.When > newest) newest = last.When;
            }
        }
        TotalWhen = newest == default ? "" : Fmt.DayTime(newest);
        // der Gesamtwert zählt erst, wenn alle vier Bereiche gemessen sind (sonst wäre er nicht vergleichbar)
        TotalScore = Categories.All(c => c.Score > 0) ? Math.Exp(sum / w) : 0;
        OnPropertyChanged(nameof(MissingText));
    }

    /// <summary>Welche Bereiche für den Gesamtwert noch fehlen.</summary>
    public string MissingText
    {
        get
        {
            var missing = Categories.Where(c => c.Score <= 0).Select(c => c.Name).ToList();
            if (missing.Count == 0 || missing.Count == Categories.Count) return "";
            return L.T("Für den Gesamtwert fehlt noch: ", "Still missing for the total: ") + string.Join(", ", missing);
        }
    }

    [ObservableProperty] private string _sensorCpu = "–";
    [ObservableProperty] private string _sensorCpuClock = "";
    [ObservableProperty] private string _sensorCpuTemp = "";
    [ObservableProperty] private string _sensorCpuPower = "";
    [ObservableProperty] private string _sensorGpu = "–";
    [ObservableProperty] private string _sensorGpuTemp = "";
    [ObservableProperty] private string _sensorRam = "–";
    [ObservableProperty] private string _sensorPower = "";
    [ObservableProperty] private string _sensorGpuClock = "";
    [ObservableProperty] private string _sensorGpuFan = "";
    [ObservableProperty] private string _sensorVram = "";
    [ObservableProperty] private double _vramLoadValue;
    [ObservableProperty] private double _cpuLoadValue;
    [ObservableProperty] private double _gpuLoadValue;
    [ObservableProperty] private double _ramLoadValue;
    [ObservableProperty] private IReadOnlyList<double>? _historyCpu;
    [ObservableProperty] private IReadOnlyList<double>? _historyGpu;
    [ObservableProperty] private IReadOnlyList<double>? _historyGpuTemp;
    [ObservableProperty] private IReadOnlyList<double>? _historyGpuPower;
    [ObservableProperty] private IReadOnlyList<double>? _historyCpuClock;
    [ObservableProperty] private IReadOnlyList<double>? _historyCpuTemp;
    [ObservableProperty] private IReadOnlyList<double>? _historyCpuPower;
    [ObservableProperty] private IReadOnlyList<double>? _historyGpuHotspot;
    [ObservableProperty] private string _sensorGpuHotspot = "";

    /// <summary>Prozessor-Temperatur und Leistung im Stresstest: „71 °C · 86 W“; ohne Sensor-Helfer nur die Leistung (von Windows).</summary>
    public string SensorCpuTempPower => string.Join(" · ", new[] { SensorCpuTemp, SensorCpuPower }.Where(x => x.Length > 0));
    [ObservableProperty] private SensorSnapshot _latest = SensorSnapshot.Empty;

    /// <summary>Kein Temperaturwert: dann greift die Grenze im Stresstest nicht (Helfer fehlt, Prozessor nicht unterstützt, Helfer ausgefallen).</summary>
    public bool CpuTempMissing => !Demo && double.IsNaN(Latest.CpuTemp);

    public bool GpuTempMissing => !Demo && (StressGpu || StressVram) && double.IsNaN(Latest.GpuTemp); // die Grafikgrenze gilt nur mit Grafiklast

    private long _gpuSearched = -10_000;

    private void OnSensors(SensorSnapshot s)
    {
        bool cpuGone = double.IsNaN(s.CpuTemp) != double.IsNaN(Latest.CpuTemp), gpuGone = double.IsNaN(s.GpuTemp) != double.IsNaN(Latest.GpuTemp);
        Latest = s;
        // Treiber neu installiert: die Karte hat eine neue Kennung. Während eines Tests bleibt die Auswahl, wie sie ist
        if (s.GpuLost && !IsBusy && Environment.TickCount64 - _gpuSearched > 10_000)
        {
            _gpuSearched = Environment.TickCount64;
            Task.Run(FreshAdapterIndex);
        }
        if (cpuGone) OnPropertyChanged(nameof(CpuTempMissing));
        if (gpuGone) OnPropertyChanged(nameof(GpuTempMissing));
        SensorCpu = double.IsNaN(s.CpuLoad) ? "–" : $"{s.CpuLoad:0} %";
        SensorCpuClock = double.IsNaN(s.CpuMhz) ? "" : $"{s.CpuMhz / 1000:0.00} GHz".Replace('.', L.Culture.NumberFormat.NumberDecimalSeparator[0]);
        SensorCpuTemp = double.IsNaN(s.CpuTemp) ? "" : $"{s.CpuTemp:0} °C";
        SensorCpuPower = double.IsNaN(s.CpuPower) ? "" : $"{s.CpuPower:0} W";
        SensorGpu = double.IsNaN(s.GpuLoad) ? "–" : $"{s.GpuLoad:0} %";
        SensorGpuTemp = double.IsNaN(s.GpuTemp) ? "" : $"{s.GpuTemp:0} °C";
        SensorGpuHotspot = (double.IsNaN(s.GpuHotspot) ? SensorGpuTemp : $"{SensorGpuTemp} · Hotspot {s.GpuHotspot:0} °C")
            + (double.IsNaN(s.GpuMemTemp) ? "" : L.T($" · Speicher {s.GpuMemTemp:0} °C", $" · memory {s.GpuMemTemp:0} °C"));
        OnPropertyChanged(nameof(SensorCpuTempPower));
        SensorPower = double.IsNaN(s.GpuPower) ? "" : $"{s.GpuPower:0} W";
        SensorRam = double.IsNaN(s.RamUsedGb) ? "–" : $"{Fmt.N1(s.RamUsedGb)} / {s.RamTotalGb:0} GB";
        SensorGpuClock = double.IsNaN(s.GpuMhz) ? "" : $"{s.GpuMhz:0} MHz";
        SensorGpuFan = double.IsNaN(s.GpuFan) ? "" : $"{s.GpuFan:0} %";
        SensorVram = double.IsNaN(s.VramUsedGb) || double.IsNaN(s.VramTotalGb) ? "" : $"{Fmt.N1(s.VramUsedGb)} / {s.VramTotalGb:0} GB";
        VramLoadValue = double.IsNaN(s.VramUsedGb) || double.IsNaN(s.VramTotalGb) || s.VramTotalGb <= 0 ? 0 : s.VramUsedGb / s.VramTotalGb * 100;
        CpuLoadValue = double.IsNaN(s.CpuLoad) ? 0 : s.CpuLoad;
        GpuLoadValue = double.IsNaN(s.GpuLoad) ? 0 : s.GpuLoad;
        RamLoadValue = double.IsNaN(s.RamUsedGb) || s.RamTotalGb <= 0 ? 0 : s.RamUsedGb / s.RamTotalGb * 100;
        if (Sensors != null)
        {
            var h = Sensors.History();
            // fehlende Werte bleiben NaN: das Diagramm zeigt eine Lücke statt eines Einbruchs auf 0
            HistoryCpu = h.Select(x => x.CpuLoad).ToArray();
            HistoryCpuClock = h.Select(x => x.CpuMhz > 0 ? x.CpuMhz / 1000 : double.NaN).ToArray();
            HistoryGpu = h.Select(x => x.GpuLoad).ToArray();
            // fehlende Sensoren bleiben NaN: das Diagramm lässt sie aus, statt eine Linie bei 0 °C / 0 W zu zeichnen
            HistoryGpuTemp = h.Select(x => x.GpuTemp).ToArray();
            HistoryGpuPower = h.Select(x => x.GpuPower).ToArray();
            HistoryCpuTemp = h.Select(x => x.CpuTemp).ToArray();
            HistoryCpuPower = h.Select(x => x.CpuPower).ToArray();
            HistoryGpuHotspot = h.Select(x => x.GpuHotspot).ToArray();
        }
        if (s.CoreLoad != null) UpdateCores(s.CoreLoad, s.CoreMhz);
        // Takt und Temperaturen der Messung ohne die Aufwärmlast
        if (IsBusy && !_warmingUp) _clocks.Add(s);
        StressTick(s);
    }

    /// <summary>Takt, Temperatur und Leistung des laufenden Tests (für die Systemangaben im Ergebnis).</summary>
    private RunClocks _clocks = new();

    /// <summary>Erweiterte Angaben (Spannungen, Microcode, Rang …) auf der Systemseite und im Vergleich zeigen.</summary>
    [ObservableProperty] private bool _showAdvanced;

    /// <summary>Live-Auslastung und Takt je logischem Prozessor (Systemseite).</summary>
    public ObservableCollection<CoreTile> CoreTiles { get; } = [];

    public bool HasCores => CoreTiles.Count > 0;

    public string CoresTitle => L.T($"{CoreTiles.Count} logische Prozessoren", $"{CoreTiles.Count} logical processors");

    public bool HasPreferredCores => CoreTiles.Any(c => c.Preferred);

    public string PreferredCoresNote => HasPreferredCores ? L.T(" ★ = bevorzugter Kern: der schnellste, Windows belegt ihn zuerst.", " ★ = preferred core: the fastest, Windows uses it first.") : "";

    internal void UpdateCores(double[] load, double[]? mhz)
    {
        if (CoreTiles.Count != load.Length)
        {
            CoreTiles.Clear();
            HashSet<int> pref;
            try
            {
                pref = Demo ? [2, 3, 8, 9] : GimboBench.Core.SystemInfo.CpuDetails.PreferredLogical(GimboBench.Core.SystemInfo.CpuDetails.Topology());
            }
            catch
            {
                pref = [];
            }
            for (int i = 0; i < load.Length; i++) CoreTiles.Add(new CoreTile(i, pref.Contains(i)));
            OnPropertyChanged(nameof(HasCores));
            OnPropertyChanged(nameof(PreferredCoresNote));
            OnPropertyChanged(nameof(CoresTitle));
        }
        for (int i = 0; i < load.Length; i++)
        {
            CoreTiles[i].Load = double.IsNaN(load[i]) ? 0 : load[i];
            CoreTiles[i].Mhz = mhz != null && i < mhz.Length ? mhz[i] : double.NaN;
        }
    }

    public ObservableCollection<RunItem> History { get; } = [];

    /// <summary>Suchtext für die Ergebnisliste (Prozessor, Grafikkarte, Speicher, Datum).</summary>
    [ObservableProperty] private string _historySearch = "";

    /// <summary>Art-Filter: "" alle, "all" Komplett-Tests, "cpu", "gpu", "mem", "disk", "own" auf diesem PC gemessen, "imported" aus Datei, "shared" online geteilt.</summary>
    [ObservableProperty] private string _historyFilter = "";

    partial void OnHistorySearchChanged(string value) => RefreshHistoryView();

    partial void OnHistoryFilterChanged(string value) => RefreshHistoryView();

    public bool HistoryNoHits => HasHistory && !System.Windows.Data.CollectionViewSource.GetDefaultView(History).Cast<object>().Any();

    public string HistoryCountText
    {
        get
        {
            int shown = System.Windows.Data.CollectionViewSource.GetDefaultView(History).Cast<object>().Count();
            return shown == 1 && History.Count == 1 ? L.T("1 Ergebnis", "1 result") : shown == History.Count ? L.T($"{History.Count} Ergebnisse", $"{History.Count} results") : L.T($"{shown} von {History.Count}", $"{shown} of {History.Count}");
        }
    }

    private void RefreshHistoryView()
    {
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(History);
        var words = HistorySearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kind = HistoryFilter;
        view.Filter = words.Length == 0 && kind.Length == 0 ? null : o =>
        {
            var r = (RunItem)o;
            bool kindOk = kind switch
            {
                "" => true,
                "own" => !r.IsImported,
                "imported" => r.IsImported,
                "shared" => r.IsShared,
                _ => r.Kind == kind,
            };
            if (!kindOk) return false;
            var text = string.Join(" ", r.Run.Cpu, r.Run.Gpu, r.Run.Ram, r.Run.Os, r.KindName, r.When, r.Total);
            return words.All(w => text.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        };
        // die Auswahl fällt weg, wenn der Filter sie ausblendet: dann den ersten sichtbaren Lauf zeigen
        if (SelectedRun == null || !Visible().Contains(SelectedRun)) SelectedRun = Visible().FirstOrDefault();
        OnPropertyChanged(nameof(HistoryNoHits));
        OnPropertyChanged(nameof(HistoryCountText));
    }

    /// <summary>Läufe, die Suche und Filter gerade zeigen.</summary>
    private IEnumerable<RunItem> Visible() => System.Windows.Data.CollectionViewSource.GetDefaultView(History).Cast<RunItem>();

    [ObservableProperty] private RunItem? _selectedRun;

    public bool HasSelection => SelectedRun != null;

    partial void OnSelectedRunChanged(RunItem? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanShareSelected));
        OnPropertyChanged(nameof(SelectedIsShared));
        OnPropertyChanged(nameof(ShareLabel));
        OnPropertyChanged(nameof(ShareTip));
        // beim Leeren der Liste kurz nichts gewählt: LoadHistory rechnet danach einmal
        if (_reloadingHistory) return;
        RefreshCompareChoices();
        RefreshSimilar();
    }

    internal static Brush CategoryBrush(BenchCategory c) => c switch
    {
        BenchCategory.Cpu => Res("CpuBrush"),
        BenchCategory.Gpu => Res("GpuBrush"),
        BenchCategory.Memory => Res("MemBrush"),
        _ => Res("DiskBrush"),
    };

    /// <summary>Während <see cref="LoadHistory"/>: die Liste meldet beim Leeren „nichts gewählt“, das darf den gewählten Vergleich nicht verwerfen.</summary>
    private bool _reloadingHistory;

    private void LoadHistory()
    {
        var keep = SelectedRun?.Run.Id;
        _onlineRank = null;
        _reloadingHistory = true;
        try
        {
            History.Clear();
            foreach (var r in Store.Runs)
            {
                var id = r.Id.ToString("D");
                bool shared = !r.Imported && _sharedIds.Contains(id);
                History.Add(new RunItem(r) { IsShared = shared, IsPending = !r.Imported && !shared && IsPending(id) });
            }
        }
        finally
        {
            _reloadingHistory = false;
        }
        var before = SelectedRun;
        SelectedRun = Visible().FirstOrDefault(h => h.Run.Id == keep) ?? Visible().FirstOrDefault();
        OnPropertyChanged(nameof(HasHistory));
        OnPropertyChanged(nameof(HasRecentRuns));
        OnPropertyChanged(nameof(HistoryNoHits));
        OnPropertyChanged(nameof(HistoryCountText));
        OnPropertyChanged(nameof(RecentRuns));
        RefreshOverview();
        RefreshPrevious();
        // ein neu gewählter Lauf hat beides schon in OnSelectedRunChanged neu gerechnet
        if (ReferenceEquals(before, SelectedRun))
        {
            RefreshCompareChoices();
            RefreshSimilar();
        }
    }

    public bool HasHistory => History.Count > 0;

    public IEnumerable<RunItem> RecentRuns => History.Where(h => !h.IsImported).Take(5).ToList();

    /// <summary>Gibt es eigene Läufe? (Eingelesene zählen für „Letzte Läufe“ nicht.)</summary>
    public bool HasRecentRuns => History.Any(h => !h.IsImported);

    [RelayCommand]
    private void DeleteRun(RunItem? item)
    {
        item ??= SelectedRun;
        if (item == null || RefuseDeleteWithoutSettings()) return;
        // der Text richtet sich nach dem sichtbaren Abzeichen; mitentfernt wird jedes gesendete (ForgetOnline)
        if (!(item.IsShared || item.IsPending))
        {
            if (!Dialog.Ask(L.T("Dieses Ergebnis löschen?", "Delete this result?"))) return;
        }
        else if (!Dialog.Confirm(CanRemoveOnline(item.Run)
                     ? L.T("Dieses Ergebnis ist online geteilt. Beim Löschen wird es auch aus der Online-Liste genommen, ohne Verbindung beim nächsten Start.",
                           "This result is shared online. Deleting it also removes it from the online list, without a connection at the next start.")
                     : L.T("Dieses Ergebnis ist online geteilt, lässt sich von hier aus aber nicht entfernen (über GitHub oder von einer anderen Installation geteilt). Es bleibt online stehen.",
                           "This result is shared online but cannot be removed from here (shared via GitHub or from another installation). It stays online."),
                     L.T("Löschen", "Delete"))) return;
        if (!CanSaveBeforeDelete()) return;
        // erst lokal: ist results.json gesperrt, kommt der Lauf nach dem Neustart wieder und soll dann noch online stehen
        Store.Remove(item.Run);
        if (Store.SaveError == null) ForgetOnline(item.Run);
        ReportDeleteError();
        _ = FlushRemovals(); // im Hintergrund: gelöscht ist schon, die Knöpfe sollen nicht auf das Netz warten
    }

    /// <summary>Ohne lesbare Einstellungen fehlt der Schlüssel zum Entfernen: ein gelöschter geteilter Lauf bliebe für immer online.</summary>
    private bool RefuseDeleteWithoutSettings()
    {
        if (!Settings.LoadFailed) return false;
        Notice = L.T("Löschen geht erst nach einem Neustart: die Einstellungen sind gesperrt, und ohne sie ließen sich geteilte Ergebnisse nicht mehr aus der Online-Liste nehmen.",
                     "Deleting works only after a restart: the settings are locked, and without them shared results could no longer be removed from the online list.");
        NoticeIsError = true;
        return true;
    }

    /// <summary>
    /// Vor dem Löschen: lässt sich settings.json gerade nicht schreiben (Sicherung, Virenscanner), ginge der Auftrag zum Entfernen aus der
    /// Online-Liste still verloren, und das Ergebnis bliebe ohne Weg zurück online.
    /// </summary>
    private bool CanSaveBeforeDelete()
    {
        if (Demo || Settings.Save()) return true;
        Notice = L.T("Die Einstellungen lassen sich gerade nicht speichern (Datei gesperrt). Bitte gleich noch einmal löschen.",
                     "The settings cannot be saved right now (file locked). Please try deleting again in a moment.");
        NoticeIsError = true;
        return false;
    }

    /// <summary>results.json gesperrt: gelöscht ist es nur bis zum Neustart.</summary>
    private void ReportDeleteError()
    {
        if (Store.SaveError is not { } error) return;
        Notice = L.T("Das Löschen konnte nicht gespeichert werden, das Ergebnis bleibt: ", "The deletion could not be saved, the result stays: ") + error;
        NoticeIsError = true;
    }

    [RelayCommand]
    private void ClearHistory()
    {
        if (History.Count == 0 || RefuseDeleteWithoutSettings()) return;
        var shared = History.Where(h => h.IsShared || h.IsPending).Select(h => h.Run).ToList();
        int stays = shared.Count(r => !CanRemoveOnline(r));
        var text = (History.Count == 1 ? L.T("Das eine Ergebnis löschen?", "Delete the only result?") : L.T($"Alle {History.Count} Ergebnisse löschen?", $"Delete all {History.Count} results?"))
                   + L.T(" Das lässt sich nicht rückgängig machen.", " This cannot be undone.");
        if (shared.Count > stays)
            text += L.T($" {shared.Count - stays} davon sind online geteilt und werden auch dort entfernt.", $" {shared.Count - stays} of them are shared online and will be removed there too.");
        if (stays > 0)
            text += L.T($" {stays} lassen sich von hier aus nicht entfernen und bleiben online (über GitHub oder von einer anderen Installation geteilt).",
                        $" {stays} cannot be removed from here and stay online (shared via GitHub or from another installation).");
        // vor der Frage festgehalten: endet währenddessen ein Test, bleibt sein Ergebnis
        var runs = History.Select(h => h.Run).ToList();
        if (!Dialog.Ask(text) || !CanSaveBeforeDelete()) return;
        Store.Remove(runs);
        if (Store.SaveError == null)
            foreach (var r in runs) ForgetOnline(r); // auch gesendete ohne Abzeichen
        ReportDeleteError();
        _ = FlushRemovals();
    }

    [RelayCommand]
    private void ExportRun(RunItem? item)
    {
        item ??= SelectedRun;
        if (item == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"Gimbo Bench {item.Run.When:yyyy-MM-dd HH-mm}.json",
            Filter = "JSON|*.json",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, ResultStore.Export(item.Run));
        }
        catch (Exception ex)
        {
            Dialog.Error(ex.Message);
        }
    }

    public ObservableCollection<InfoGroup> SystemGroups { get; } = [];

    /// <summary>Systemseite wie angezeigt: gefiltert nach Suche und „Erweitert“.</summary>
    public ObservableCollection<InfoGroup> SystemGroupsShown { get; } = [];

    [ObservableProperty] private string _systemSearch = "";

    partial void OnSystemSearchChanged(string value) => RefreshSystemShown();

    /// <summary>Gewählter Bereich der Systemseite ("" = alle), siehe <see cref="InfoGroup.AreaOf"/>.</summary>
    [ObservableProperty] private string _systemArea = "";

    partial void OnSystemAreaChanged(string value)
    {
        RefreshSystemShown();
        OnPropertyChanged(nameof(AreaCpu));
        OnPropertyChanged(nameof(AreaCpuRam));
        OnPropertyChanged(nameof(AreaCpuDisk));
    }

    // Karten oben (Live-Kerne, Sensor-Freigabe, Übertakter) gehören zu einem Bereich
    public bool AreaCpu => SystemArea is "" or "cpu";
    public bool AreaCpuRam => SystemArea is "" or "cpu" or "ram";
    public bool AreaCpuDisk => SystemArea is "" or "cpu" or "disk";

    [ObservableProperty] private string _systemCountText = "";

    [RelayCommand]
    private void CopyGroup(InfoGroup? g)
    {
        if (g == null) return;
        if (CopyText(GroupText(g)))
            Notice = L.T($"„{g.Title}“ in die Zwischenablage kopiert.", $"“{g.Title}” copied to the clipboard.");
    }

    private static string GroupText(InfoGroup g)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(g.Headline.Length > 0 ? $"{g.Title}: {g.Headline}" : g.Title);
        foreach (var r in g.Rows) sb.AppendLine($"  {r.Name}: {r.Value}");
        return sb.ToString();
    }

    partial void OnShowAdvancedChanged(bool value)
    {
        RefreshSystemShown();
        OnPropertyChanged(nameof(CompareAdvancedHint));
    }

    public bool SystemNoHits => SystemGroupsShown.Count == 0 && SystemSearch.Trim().Length > 0;

    /// <summary>Zeile im Band „Erweitert“: wie viele Angaben der Schalter zusätzlich zeigt.</summary>
    public string AdvancedHint
    {
        get
        {
            int n = SystemGroups.Sum(g => g.Rows.Count(r => r.Advanced || g.Advanced));
            string count = n > 0 ? Fmt.N0(n) + " " : "";
            return ShowAdvanced
                ? L.T($"An: alle {count}zusätzlichen Angaben sind eingeblendet, dazu die Karte „Für Übertakter“ mit Timings, Takten und Spannungen.",
                      $"On: all {count}extra details are shown, plus the “For overclockers” card with timings, clocks and voltages.")
                : L.T($"Blendet {count}weitere Angaben ein: Spannungen, Microcode, Leistungsgrenzen, Cache-Aufbau, Rang der Module und die Karte „Für Übertakter“ mit allen Timings.",
                      $"Shows {count}more details: voltages, microcode, power limits, cache layout, module rank and the “For overclockers” card with all timings.");
        }
    }

    /// <summary>Suche über Bereich, Überschrift, Name und Wert; bei einer Suche zählen auch erweiterte Angaben.</summary>
    private void RefreshSystemShown()
    {
        var words = SystemSearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool Hit(string text) => words.All(w => text.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        SystemGroupsShown.Clear();
        var shown = new List<(string Area, InfoGroup Group)>();
        int rows = 0;
        foreach (var g in SystemGroups.OrderBy(g => Array.FindIndex(InfoGroup.Areas, a => a.Key == InfoGroup.AreaOf(g.Key))))
        {
            var area = InfoGroup.AreaOf(g.Key);
            if (SystemArea.Length > 0 && area != SystemArea) continue;
            bool groupHit = words.Length > 0 && Hit(g.Title + " " + g.Headline);
            // ganze Gruppen für Übertakter nur mit „Erweitert“ oder bei einem Treffer
            if (g.Advanced && !ShowAdvanced && words.Length == 0) continue;
            var copy = new InfoGroup { Key = g.Key, De = g.De, En = g.En, Headline = g.Headline, Advanced = g.Advanced, Wide = g.Wide, Note = g.Note };
            foreach (var r in g.Rows)
            {
                if (words.Length == 0 ? (!r.Advanced || ShowAdvanced) : (groupHit && (!r.Advanced || ShowAdvanced || g.Advanced)) || Hit(r.Name + " " + r.Value))
                    copy.Rows.Add(r);
            }
            if (copy.Rows.Count == 0) continue;
            shown.Add((area, copy));
            rows += copy.Rows.Count;
        }
        foreach (var part in shown.GroupBy(x => x.Area))
        {
            // Zwischenüberschrift je Bereich, nur in der Gesamtansicht
            if (SystemArea.Length == 0)
            {
                var a = InfoGroup.Areas.First(x => x.Key == part.Key);
                SystemGroupsShown.Add(new InfoGroup { Key = "area:" + part.Key, De = a.De, En = a.En, IsHeading = true });
            }
            var cards = part.Select(x => x.Group).ToList();
            // schmale Karten paarweise; bleibt in einer Folge eine übrig, geht sie über die ganze Breite, sonst bliebe neben ihr eine Lücke
            int run = 0;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Wide) { run = 0; continue; }
                run++;
                if (run % 2 == 1 && (i + 1 == cards.Count || cards[i + 1].Wide)) cards[i].Solo = true;
            }
            foreach (var c in cards) SystemGroupsShown.Add(c);
        }
        SystemCountText = SystemArea.Length == 0 && words.Length == 0 ? ""
            : L.T(rows == 1 ? "1 Angabe" : $"{Fmt.N0(rows)} Angaben", rows == 1 ? "1 detail" : $"{Fmt.N0(rows)} details");
        OnPropertyChanged(nameof(SystemNoHits));
        OnPropertyChanged(nameof(AdvancedHint));
    }

    [RelayCommand]
    private void CopySystem()
    {
        var sb = new System.Text.StringBuilder();
        // mit Filter oder Suche nur das Gezeigte, sonst alles (auch die erweiterten Angaben)
        bool filtered = SystemArea.Length > 0 || SystemSearch.Trim().Length > 0;
        foreach (var g in filtered ? SystemGroupsShown.Where(g => !g.IsHeading) : SystemGroups) sb.Append(GroupText(g));
        if (CopyText(sb.ToString()))
            Notice = L.T("Systemangaben in die Zwischenablage kopiert.", "System details copied to the clipboard.");
    }

    /// <summary>In die Zwischenablage; hält ein anderes Programm sie gerade, sagen, dass es nicht ging (statt „kopiert“).</summary>
    private bool CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Notice = L.T("Die Zwischenablage ist gerade belegt. Bitte noch einmal versuchen.", "The clipboard is busy right now. Please try again.");
            NoticeIsError = true;
            return false;
        }
    }

    [ObservableProperty] private string _updateStatus = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasUpdateNotes))] private bool _updateAvailable;
    [ObservableProperty] private string _updateNotesTitle = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasUpdateNotes))] private string[] _updatePoints = [];
    public bool HasUpdateNotes => UpdateAvailable && UpdatePoints.Length > 0;

    // eingebauter Changelog: aktuelle Version, bis zu fünf frühere, der Rest auf Wunsch
    private List<ChangelogEntry>? _changelog;
    private List<ChangelogEntry> ChangelogAll => _changelog ??= LoadChangelog();
    public ChangelogEntry? ChangelogCurrent => ChangelogAll.FirstOrDefault();
    public string ChangelogCurrentTitle => L.T($"Neuerungen in {ChangelogCurrent?.Version}", $"What's new in {ChangelogCurrent?.Version}");
    public IEnumerable<ChangelogEntry> ChangelogEarlier => ChangelogAll.Skip(1).Take(5);
    public IEnumerable<ChangelogEntry> ChangelogOlder => ChangelogAll.Skip(6);
    public string ChangelogEarlierTitle => L.T($"Frühere Versionen · {ChangelogAll.Count - 1}", $"Earlier versions · {ChangelogAll.Count - 1}");
    public bool HasChangelogOlder => ChangelogAll.Count > 6;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ChangelogOlderText))] private bool _showChangelogOlder;
    public string ChangelogOlderText => ShowChangelogOlder ? L.T("Weniger anzeigen", "Show less")
        : ChangelogAll.Count - 6 == 1 ? L.T("1 ältere Version anzeigen", "Show 1 older version")
        : L.T($"{ChangelogAll.Count - 6} ältere Versionen anzeigen", $"Show {ChangelogAll.Count - 6} older versions");

    [RelayCommand]
    private void ToggleChangelogOlder() => ShowChangelogOlder = !ShowChangelogOlder;

    private static List<ChangelogEntry> LoadChangelog()
    {
        using var stream = typeof(MainViewModel).Assembly.GetManifestResourceStream(L.German ? "Changelog.de.md" : "Changelog.en.md");
        return stream is null ? [] : Changelog.Parse(new StreamReader(stream).ReadToEnd());
    }

    public Func<bool, Task>? CheckUpdateHandler { get; set; }
    public Func<Task>? InstallUpdateHandler { get; set; }

    [RelayCommand]
    private async Task CheckUpdate()
    {
        if (CheckUpdateHandler != null) await CheckUpdateHandler(true);
    }

    [RelayCommand]
    private async Task InstallUpdate()
    {
        if (InstallUpdateHandler != null) await InstallUpdateHandler();
    }

    /// <summary>Nach jeder Änderung einer Einstellung (sofort gesichert).</summary>
    public event Action? SettingsApplied;

    public void SettingsChanged()
    {
        Settings.Clamp();
        Settings.Save();
        SettingsApplied?.Invoke();
        OnPropertyChanged(nameof(IsReferencePreset));
        OnPropertyChanged(nameof(PresetHint));
        OnPropertyChanged(nameof(PresetDiff));
        OnPropertyChanged(nameof(ShowCustomHint));
        OnPropertyChanged(nameof(StressPreset));
        OnlineSettingChanged();
    }

    /// <summary>Ergebnisse aufheben: kleiner als vorhanden löscht beim nächsten Test endgültig, darum erst nachfragen.</summary>
    public int HistoryKeep
    {
        get => Settings.HistoryKeep;
        set
        {
            if (Settings.HistoryKeep == value) return;
            int drop = Store.Own.Count(r => !IsProtected(r)) + 1 - value; // der nächste Test kommt dazu
            if (value < Settings.HistoryKeep && drop > 0
                && !Dialog.Ask(drop == 1
                    ? L.T("Beim nächsten Test wird das älteste Ergebnis endgültig gelöscht (online geteilte bleiben). Fortfahren?",
                          "At the next test the oldest result will be deleted for good (results shared online stay). Continue?")
                    : L.T($"Beim nächsten Test werden die ältesten {drop} Ergebnisse endgültig gelöscht (online geteilte bleiben). Fortfahren?",
                          $"At the next test the oldest {drop} results will be deleted for good (results shared online stay). Continue?")))
            {
                _ui.BeginInvoke(() => OnPropertyChanged()); // Auswahl zurückstellen
                return;
            }
            Settings.HistoryKeep = value;
            SettingsChanged();
            OnPropertyChanged();
        }
    }

    public int LanguageIndex
    {
        get => (int)Settings.Language;
        set
        {
            if ((int)Settings.Language == value) return;
            Settings.Language = (UiLanguage)value;
            SettingsChanged();
            OnPropertyChanged();
            OnPropertyChanged(nameof(RestartHint));
        }
    }

    /// <summary>Beschreibung unter „Sprache“: Hinweis auf den Neustart, sonst leer.</summary>
    public string RestartHint => RestartNeeded ? L.T("Gilt nach einem Neustart des Programms", "Applies after restarting the program") : "";

    public string VersionText => L.T("Installiert: Version ", "Installed: version ") + Version;

    private readonly UiLanguage _startLanguage = L.German ? UiLanguage.German : UiLanguage.English;

    // „Automatisch“ zählt als die Sprache von Windows: auch der Wechsel dorthin kann die Oberfläche ändern
    public bool RestartNeeded => (Settings.Language != UiLanguage.Auto ? Settings.Language : L.SystemGerman ? UiLanguage.German : UiLanguage.English) != _startLanguage;

    [RelayCommand]
    private void ResetWindow()
    {
        Settings.Window = null;
        Settings.Save();
        WindowResetRequested?.Invoke();
    }

    public event Action? WindowResetRequested;

    [RelayCommand]
    private void OpenDataFolder()
    {
        Open(AppSettings.Folder);
    }

    [RelayCommand]
    private void OpenRepo()
    {
        Open($"https://github.com/{AppUpdate.Repo}");
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        _helper?.Dispose();
        Sensors?.Dispose();
        _tracerTimer?.Stop();
    }
}
