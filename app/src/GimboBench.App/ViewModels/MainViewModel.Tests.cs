using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Cpu;
using GimboBench.Core.Bench.Disk;
using GimboBench.Core.Bench.Memory;
using GimboBench.Core.Bench.Stress;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Sensors;
using GimboBench.Core.Settings;
using GimboBench.Core.Util;
using GimboBench.Gpu;

namespace GimboBench.App.ViewModels;

public sealed class DiskPair(string label, string hint, TestRow read, TestRow write)
{
    public string Label { get; } = label;
    public string Hint { get; } = hint;
    public TestRow Read { get; } = read;
    public TestRow Write { get; } = write;
}

public sealed record Choice(int Value, string Name);

public sealed partial class MainViewModel
{
    private readonly Dictionary<string, TestRow> _rows = [];

    public ObservableCollection<TestRow> CpuSingleRows { get; } = [];
    public ObservableCollection<TestRow> CpuMultiRows { get; } = [];
    public ObservableCollection<TestRow> MemRows { get; } = [];
    public ObservableCollection<DiskPair> DiskRows { get; } = [];
    public ObservableCollection<TestRow> ComputeRows { get; } = [];

    private TestRow Row(string id, string de, string en, string unit, Brush color)
    {
        var r = new TestRow(id, L.T(de, en), unit, color);
        _rows[id] = r;
        return r;
    }

    private void BuildTestRows()
    {
        var cpu = Res("CpuBrush");
        foreach (var t in CpuBench.Tests)
        {
            CpuSingleRows.Add(Row($"cpu.{t.Id}.1", t.De, t.En, t.Unit, cpu));
            CpuMultiRows.Add(Row($"cpu.{t.Id}.n", t.De, t.En, t.Unit, cpu));
        }
        var mem = Res("MemBrush");
        MemRows.Add(Row("mem.read", "Lesen", "Read", "GB/s", mem));
        MemRows.Add(Row("mem.write", "Schreiben", "Write", "GB/s", mem));
        MemRows.Add(Row("mem.copy", "Kopieren", "Copy", "GB/s", mem));
        MemRows.Add(Row("mem.latency", "Latenz", "Latency", "ns", mem));
        var disk = Res("DiskBrush");
        foreach (var t in DiskBench.Tests)
        {
            string hint = t.Id switch
            {
                "disk.seq.q8" => L.T("große Dateien, viele Aufträge", "large files, deep queue"),
                "disk.seq.q1" => L.T("große Dateien, einzeln", "large files, one at a time"),
                "disk.rnd.q32" => L.T("kleine Blöcke, viele Aufträge", "small blocks, deep queue"),
                _ => L.T("kleine Blöcke, einzeln (Alltag)", "small blocks, one at a time (everyday)"),
            };
            DiskRows.Add(new DiskPair(t.Label, hint,
                Row(t.Id + ".read", "Lesen", "Read", "MB/s", disk),
                Row(t.Id + ".write", "Schreiben", "Write", "MB/s", disk)));
        }
        var gpu = Res("GpuBrush");
        ComputeRows.Add(Row("gpu.flops", "Rechenleistung FP32", "Compute FP32", "TFLOPS", gpu));
        ComputeRows.Add(Row("gpu.bandwidth", "Grafikspeicher", "Video memory", "GB/s", gpu));
    }

    /// <summary>Neues Ergebnis in die passende Zeile (mit Vergleich zum besten bisherigen Wert).</summary>
    private void ApplyResult(TestResult r)
    {
        if (r.Id == "mem.latency" && r.Series is { Count: > 0 } && r.SeriesX is { } xs)
        {
            CacheSizes = [.. xs];
            CacheLatency = [.. r.Series];
        }
        if (!_rows.TryGetValue(r.Id, out var row))
        {
            if (r.Id.StartsWith("gpu.world.", StringComparison.Ordinal))
            {
                var w = Worlds.FirstOrDefault(x => x.Info.TestId == r.Id);
                if (w != null) w.Apply(r);
            }
            return;
        }
        row.Apply(r);
    }

    /// <summary>Vergleichswerte (bester bisheriger Lauf) in alle Zeilen.</summary>
    private void RefreshPrevious()
    {
        var own = Store.Own.Where(r => r.TestVersion == Scoring.TestVersion).ToList(); // ältere Testversionen haben andere Bezugswerte
        // nur zurücksetzen, was gespeichert war und jetzt fehlt: ein abgebrochener (nie gespeicherter) Lauf bleibt stehen
        var stored = Store.Own.SelectMany(r => r.Tests).Select(t => (t.Id, t.Score)).ToHashSet();
        // einmal nach Test sortieren statt je Zeile alle Läufe zu durchsuchen (Reihenfolge: neuester zuerst, wie die Läufe)
        var byId = own.SelectMany(r => r.Tests).Where(t => t.Ok).ToLookup(t => t.Id);
        foreach (var (id, row) in _rows)
        {
            var scores = byId[id].ToList();
            if (!IsBusy && row.State == RowState.Done && _stored.Contains((id, row.Score)) && !stored.Contains((id, row.Score)))
                row.Reset(); // der gezeigte Lauf wurde gelöscht
            if (row.State == RowState.Waiting && scores.Count > 0 && !IsBusy) row.Apply(scores[0]);
            // Vergleich: der Lauf vor dem, der gerade angezeigt wird
            row.Previous = scores.Count == 0 ? 0
                : row.Score > 0 && Math.Abs(row.Score - scores[0].Score) < 1e-6 ? scores.ElementAtOrDefault(1)?.Score ?? 0
                : scores[0].Score;
        }
        var lat = own.SelectMany(r => r.Tests).FirstOrDefault(t => t.Id == "mem.latency" && t.Series is { Count: > 0 });
        if (lat == null && !IsBusy)
        {
            CacheLatency = null;
            CacheSizes = null;
        }
        else if (CacheLatency is null)
        {
            if (lat?.SeriesX != null)
            {
                CacheSizes = [.. lat.SeriesX];
                CacheLatency = [.. lat.Series!];
            }
        }
        foreach (var w in Worlds)
        {
            var last = byId[w.Info.TestId].FirstOrDefault();
            if (last != null && w.Fps <= 0) w.Apply(last);
            // gelöscht; eine Welt in eigener Einstellung hat 0 Punkte, ist also nie „Ok“, aber gespeichert
            else if (last == null && w.Fps > 0 && !IsBusy && !stored.Any(s => s.Id == w.Info.TestId)) w.Apply(new TestResult());
        }
        _stored = stored;
        LoadTour();
    }

    private HashSet<(string Id, double Score)> _stored = [];

    private void ResetRows(IEnumerable<TestRow> rows)
    {
        foreach (var r in rows)
        {
            r.Reset();
            r.Previous = Store.Own.Where(x => x.TestVersion == Scoring.TestVersion).SelectMany(x => x.Tests).FirstOrDefault(t => t.Id == r.Id && t.Ok)?.Score ?? 0;
        }
    }

    [ObservableProperty] private IReadOnlyList<double>? _liveRate;
    [ObservableProperty] private string _liveRateText = "";
    [ObservableProperty] private string _liveRateUnit = "";
    [ObservableProperty] private IReadOnlyList<double>? _cacheSizes;
    [ObservableProperty] private IReadOnlyList<double>? _cacheLatency;
    private readonly List<double> _live = [];
    private readonly List<double> _curve = [];

    private void OnLive(LiveSample s)
    {
        switch (s.Key)
        {
            case "mem.curve":
                _curve.Add(s.Value);
                CacheLatency = _curve.ToArray();
                return;
            case "cpu.test":
                ResetLive(CpuBench.Tests[(int)s.Value].Unit);
                return;
            case "cpu.rate":
            case "mem.rate":
            case "disk.rate":
            case "gpu.rate":
                _live.Add(s.Value);
                if (_live.Count > 240) _live.RemoveAt(0);
                LiveRate = _live.ToArray();
                LiveRateText = Fmt.Sig(s.Value);
                return;
        }
    }

    private void ResetLive(string unit)
    {
        _live.Clear();
        LiveRate = [];
        LiveRateText = "";
        LiveRateUnit = unit;
    }

    [ObservableProperty] private WriteableBitmap? _renderImage;
    [ObservableProperty] private string _renderInfo = "";
    [ObservableProperty] private bool _renderActive;
    private PathTracer? _tracer;
    private DispatcherTimer? _tracerTimer;
    private byte[]? _tracerBuf;

    private void SetTracer(PathTracer? pt)
    {
        _tracer = pt;
        if (pt == null)
        {
            RenderActive = false;
            return;
        }
        if (RenderImage == null || RenderImage.PixelWidth != pt.Width)
            RenderImage = new WriteableBitmap(pt.Width, pt.Height, 96, 96, PixelFormats.Bgra32, null);
        _tracerBuf = new byte[pt.Width * pt.Height * 4];
        RenderActive = true;
        if (_tracerTimer == null)
        {
            _tracerTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(120) };
            _tracerTimer.Tick += (_, _) => UpdateTracerView();
        }
        _tracerTimer.Start();
    }

    private void UpdateTracerView()
    {
        var pt = _tracer;
        if (pt == null || RenderImage == null || _tracerBuf == null) return;
        pt.Snapshot(_tracerBuf);
        RenderImage.WritePixels(new System.Windows.Int32Rect(0, 0, pt.Width, pt.Height), _tracerBuf, pt.Width * 4, 0);
        RenderInfo = L.T($"{pt.Width} × {pt.Height} · {pt.AveragePasses:0.0} Durchgänge je Bildpunkt", $"{pt.Width} × {pt.Height} · {pt.AveragePasses:0.0} passes per pixel");
    }

    private void StopTracerView()
    {
        if (_tracer != null) UpdateTracerView();
        _tracer = null;
        _tracerTimer?.Stop();
        RenderActive = false;
    }

    private Task<List<TestResult>> CpuCore(CancellationToken ct, double from, double to)
    {
        if (Settings.CpuSeconds < 10) _standardKinds.ExceptWith(["cpu", "all"]); // erst jetzt gelesen: während des Laufs verkürzt = nicht teilbar
        var bench = new CpuBench
        {
            Seconds = Settings.CpuSeconds,
            Threads = Environment.ProcessorCount,
            Single = Settings.CpuSingle,
            Multi = Settings.CpuMulti,
            RenderView = pt => _ui.BeginInvoke(() => SetTracer(pt)),
        };
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() => bench.Run(ctx), ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunCpu()
    {
        if (!Settings.CpuSingle && !Settings.CpuMulti)
        {
            Notice = L.T("Bitte „Ein Kern“ oder „Alle Kerne“ wählen.", "Please pick “Single core” or “All cores”.");
            return Task.CompletedTask;
        }
        return RunCpuChecked();
    }

    private Task RunCpuChecked() => Guard("cpu", L.T("Prozessor-Test", "Processor test"), async ct =>
    {
        ResetRows(CpuSingleRows.Concat(CpuMultiRows));
        ResetLive("");
        await WarmUp(ct, cpu: true, gpu: false);
        var results = await CpuCore(ct, 0, 1);
        SaveRun("cpu", results);
    });

    private Task<List<TestResult>> MemCore(CancellationToken ct, double from, double to)
    {
        _curve.Clear();
        CacheSizes = [.. MemoryBench.CurveBytes.Select(b => (double)b)];
        CacheLatency = [];
        // zwei Puffer dieser Größe: höchstens ein Viertel des freien Speichers je Puffer, sonst lagert Windows aus und misst die Festplatte
        double freeGb = !double.IsNaN(Latest.RamTotalGb) && Latest.RamTotalGb > 0 ? Latest.RamTotalGb - Latest.RamUsedGb : double.NaN;
        int sizeMb = double.IsFinite(freeGb) ? (int)Math.Clamp(freeGb * 1024 / 4, 256, Settings.MemSizeMb) : Settings.MemSizeMb;
        if (sizeMb < 1024) _standardKinds.ExceptWith(["mem", "all"]); // verkleinert gemessen: nicht teilbar
        var bench = new MemoryBench { SizeMb = sizeMb, Threads = Environment.ProcessorCount };
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() => bench.Run(ctx), ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunMemory() => Guard("mem", L.T("Speicher-Test", "Memory test"), async ct =>
    {
        ResetRows(MemRows);
        ResetLive("GB/s");
        var results = await MemCore(ct, 0, 1);
        SaveRun("mem", results);
    });

    public ObservableCollection<Choice> DriveChoices { get; } = [];
    private readonly List<string> _driveRoots = [];

    [ObservableProperty] private int _driveIndex = -1;

    /// <summary>Während die Liste neu gefüllt wird: die Wahl nicht speichern, sonst überschriebe ein gerade fehlendes USB-Laufwerk sie mit dem Systemlaufwerk.</summary>
    private bool _loadingDrives;

    /// <summary>Erst nach dem Lesen der Hardware beim Start: vorher wartete die Laufwerksanzeige im Fenster-Thread auf sie.</summary>
    private bool _drivesLoaded;

    partial void OnDriveIndexChanged(int value)
    {
        if (_loadingDrives)
        {
            OnPropertyChanged(nameof(DriveDevice));
            return;
        }
        if (value >= 0 && value < _driveRoots.Count)
        {
            Settings.DiskDrive = _driveRoots[value];
            Settings.Save();
            OnPropertyChanged(nameof(DriveDevice));
        }
    }

    public string DriveDevice
    {
        get
        {
            if (DriveIndex < 0 || DriveIndex >= _driveRoots.Count) return "";
            var d = Core.SystemInfo.Machine.Current.DiskFor(_driveRoots[DriveIndex]);
            return d == null ? "" : $"{d.Model} · {d.Media} {d.Bus}".Trim(' ', '·');
        }
    }

    /// <summary>Laufwerke im Hintergrund lesen: ein schlafendes USB-Laufwerk hielte sonst das Fenster an, bis es angelaufen ist.</summary>
    private async Task LoadDrivesAsync(bool refresh = false)
    {
        var drives = await Task.Run(() => DiskBench.Drives().Select(d =>
        {
            try
            {
                return (Root: d.Name, Label: $"{d.Name.TrimEnd('\\')}  {d.VolumeLabel}  ·  {Fmt.Bytes(d.AvailableFreeSpace)} {L.T("frei", "free")}");
            }
            catch
            {
                return (Root: d.Name, Label: d.Name);
            }
        }).ToList());
        // inzwischen gestartet: die Messung liest die Wahl erst später, sie darf sich darunter nicht ändern
        if (refresh && !CanStart) return;
        _loadingDrives = true;
        try
        {
            DriveChoices.Clear();
            _driveRoots.Clear();
            foreach (var (root, label) in drives)
            {
                _driveRoots.Add(root);
                DriveChoices.Add(new Choice(_driveRoots.Count - 1, label));
            }
            // die gespeicherte Wahl gilt weiter, auch wenn ihr Laufwerk gerade fehlt: steckt es wieder, ist sie zurück
            int i = _driveRoots.FindIndex(r => string.Equals(r, Settings.DiskDrive, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = _driveRoots.FindIndex(r => string.Equals(r, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase));
            DriveIndex = -1;
            DriveIndex = Math.Max(0, i);
        }
        finally
        {
            _loadingDrives = false;
        }
    }

    /// <summary>Gewähltes Laufwerk, sonst das Systemlaufwerk.</summary>
    private string ChosenDrive => DriveIndex >= 0 && DriveIndex < _driveRoots.Count ? _driveRoots[DriveIndex] : Path.GetPathRoot(Environment.SystemDirectory)!;

    private Task<List<TestResult>> DiskCore(CancellationToken ct, double from, double to)
    {
        if (!Settings.StandardMeasuring("disk")) _standardKinds.ExceptWith(["disk", "all"]); // erst jetzt gelesen: während des Laufs verkleinert = nicht teilbar
        var drive = ChosenDrive;
        var bench = new DiskBench { Drive = drive, SizeMb = Settings.DiskSizeMb, Seconds = Settings.DiskSeconds, Write = Settings.DiskWrite };
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() => bench.Run(ctx), ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunDisk() => Guard("disk", L.T("Laufwerks-Test", "Storage test"), async ct =>
    {
        ResetRows(DiskRows.SelectMany(d => new[] { d.Read, d.Write }));
        ResetLive("MB/s");
        var results = await DiskCore(ct, 0, 1);
        SaveRun("disk", results);
    });

    public ObservableCollection<WorldCard> Worlds { get; } = [];
    public ObservableCollection<Choice> GpuChoices { get; } = [];
    private List<GpuAdapter> _adapters = [];

    private void LoadGpuAdapters()
    {
        try { _adapters = GpuDevice.Adapters(); } catch { _adapters = []; }
        if (Settings.GpuAdapter >= 0 && _adapters.Count > 0)
        {
            // Wahl aus 1.5.1 und älter: Platznummer einmal in die feste Kennung übernehmen
            Settings.GpuKey = _adapters.FirstOrDefault(a => a.Index == Settings.GpuAdapter)?.Key ?? "";
            Settings.GpuAdapter = -1;
            Settings.Save(); // im Konstruktor: nur speichern, ohne die übrigen Benachrichtigungen
        }
        GpuChoices.Clear();
        GpuChoices.Add(new Choice(-1, L.T("Automatisch (schnellste)", "Automatic (fastest)")));
        foreach (var a in _adapters.Where(a => !a.Software))
            GpuChoices.Add(new Choice(a.Index, $"{a.Name} · {Fmt.Bytes(a.VramBytes)}"));
        OnPropertyChanged(nameof(GpuAdapterValue));
    }

    public int GpuAdapterValue
    {
        get => ChosenAdapter?.Index ?? -1;
        set
        {
            Settings.GpuKey = _adapters.FirstOrDefault(a => a.Index == value)?.Key ?? "";
            SettingsChanged();
            SelectSensorGpu();
        }
    }

    /// <summary>Live-Werte von der Karte, die getestet wird (sonst zeigte ein Laptop mit gewählter Prozessor-Grafik die Werte der Grafikkarte).</summary>
    private void SelectSensorGpu()
    {
        if (Sensors is { } s && _adapters.FirstOrDefault(a => a.Index == AdapterIndex) is { } a)
            Task.Run(() => s.SelectGpu(a.Name, a.VendorId, a.Luid, a.VramBytes));
    }

    /// <summary>Die von Hand gewählte Karte; null = automatisch oder nicht mehr eingebaut (dann die schnellste).</summary>
    private GpuAdapter? ChosenAdapter => Settings.GpuKey.Length == 0 ? null : _adapters.FirstOrDefault(a => a.Key == Settings.GpuKey && !a.Software);

    private int AdapterIndex => ChosenAdapter?.Index ?? (_adapters.Count > 0 ? GpuDevice.Best(_adapters) : 0);

    /// <summary>Vor einem Grafiktest: die Liste neu lesen, die Platznummern ändern sich (externe Karte, Treiber neu); sonst liefe der Test auf einer anderen Karte als der im Ergebnis genannten.</summary>
    private bool _adaptersChanged;

    private int FreshAdapterIndex()
    {
        List<GpuAdapter> now;
        try { now = GpuDevice.Adapters(); } catch { return AdapterIndex; }
        static string Sig(IEnumerable<GpuAdapter> list) => string.Join(";", list.Select(a => $"{a.Index}:{a.Key}:{a.Luid}"));
        if (Sig(now) != Sig(_adapters))
        {
            _adaptersChanged = true;
            // geändert: Auswahlliste, Live-Werte (auch die Temperaturgrenze im Stresstest) und Name gemeinsam auf den neuen Stand
            _ui.Invoke(() =>
            {
                LoadGpuAdapters();
                SelectSensorGpu();
            });
        }
        return AdapterIndex;
    }

    public void LoadWorlds()
    {
        Worlds.Clear();
        // ohne Programm (halb entfernt, vom Virenscanner genommen): keine Karte mit wirkungslosem Starten, die Reise bietet den Download wieder an
        foreach (var w in WorldCatalog.Load().Where(w => w.Installed)) Worlds.Add(new WorldCard(w));
        LoadTourChapters();
        OnPropertyChanged(nameof(TotalHint)); // die Dauer hängt an der installierten Welt
        RefreshTourDownload();
        RefreshPrevious();
    }

    /// <summary>Auflösung als Text „2560x1440“ für die Segmentknöpfe.</summary>
    public string GpuResolution
    {
        get => $"{Settings.GpuWidth}x{Settings.GpuHeight}";
        set
        {
            var p = value.Split('x');
            if (p.Length != 2 || !int.TryParse(p[0], out var w) || !int.TryParse(p[1], out var h)) return;
            Settings.GpuWidth = w;
            Settings.GpuHeight = h;
            SettingsChanged();
            OnPropertyChanged();
        }
    }

    /// <summary>Dieselbe Regel wie bei der Punktevergabe (WorldRunner.IsReference), nicht ein zweites Mal nachgebaut.</summary>
    public bool IsReferencePreset => WorldRunner.IsReference(WorldOptions(false));

    /// <summary>Hinweis im Banner: die Reise ist da, läuft aber mit eigener Einstellung.</summary>
    public bool ShowCustomHint => HasTourWorld && !IsReferencePreset;

    public string PresetHint => IsReferencePreset
        ? L.T("Referenzeinstellung: „Weltenreise starten“ gibt Punkte, vergleichbar mit anderen PCs. Vollbild nur mit einem 2560 × 1440-Bildschirm, sonst im Fenster.",
              "Reference settings: “Start world tour” gives points that compare with other PCs. Full screen only with a 2560 × 1440 display, otherwise windowed.")
        : L.T($"Eigene Einstellung ({PresetDiff}): „Weltenreise starten“ misst damit Bilder/s ohne Punkte. „Grafik testen“ und der Komplett-Test messen immer in der Referenzeinstellung.",
              $"Custom settings ({PresetDiff}): “Start world tour” measures frames per second without points. “Test graphics” and the full benchmark always use reference settings.");

    /// <summary>Was von der Referenz abweicht, kurz aufgezählt.</summary>
    public string PresetDiff
    {
        get
        {
            var d = new List<string>();
            if (Settings.GpuWidth != 2560 || Settings.GpuHeight != 1440) d.Add($"{Settings.GpuWidth} × {Settings.GpuHeight}");
            if (Settings.GpuQuality != GpuQuality.Ultra) d.Add(Settings.GpuQuality switch { GpuQuality.Medium => L.T("Mittel", "Medium"), GpuQuality.High => L.T("Hoch", "High"), _ => L.T("Extrem", "Extreme") });
            if (Settings.GpuScaling != 100) d.Add(L.T($"Renderauflösung {Settings.GpuScaling} %", $"render scale {Settings.GpuScaling} %"));
            if (Settings.GpuUpscaler != 0) d.Add(Settings.GpuUpscaler switch { 1 => "DLSS", 2 => "FSR", _ => "XeSS" });
            if (!Settings.GpuRayTracing) d.Add(L.T("ohne Raytracing", "no ray tracing"));
            if (ChosenZones().Count > 0) d.Add(L.T("nur ", "only ") + string.Join(", ", WorldZoneToggles.Where(z => z.IsOn).Select(z => z.Name)));
            if (Settings.GpuOff.Count > 0) d.Add(L.T("ohne ", "without ") + string.Join(", ", WorldTechToggles.Where(t => !t.IsOn).Select(t => t.Name)));
            return string.Join(" · ", d);
        }
    }

    [RelayCommand]
    private void UseReferencePreset()
    {
        Settings.GpuWidth = 2560;
        Settings.GpuHeight = 1440;
        Settings.GpuQuality = GpuQuality.Ultra;
        Settings.GpuScaling = 100;
        Settings.GpuRayTracing = true;
        Settings.GpuUpscaler = 0;
        Settings.GpuFrameGen = false;
        Settings.GpuSkipZones = [];
        Settings.GpuOff = [];
        LoadWorldToggles();
        SettingsChanged();
        OnPropertyChanged(nameof(GpuResolution));
        OnPropertyChanged(nameof(Settings));
    }

    private WorldRunOptions WorldOptions(bool reference) => new()
    {
        Width = reference ? 2560 : Settings.GpuWidth,
        Height = reference ? 1440 : Settings.GpuHeight,
        Quality = reference ? 2 : Settings.GpuQuality switch { GpuQuality.Medium => 0, GpuQuality.High => 1, GpuQuality.Extreme => 3, _ => 2 },
        Scaling = reference ? 100 : Settings.GpuScaling,
        Upscaler = reference ? 0 : Settings.GpuUpscaler,
        FrameGen = !reference && Settings.GpuFrameGen && Settings.GpuUpscaler > 0,
        RayTracing = reference || Settings.GpuRayTracing,
        Fullscreen = Settings.GpuFullscreen,
        Hud = Settings.GpuShowHud,
        German = L.German,
        Live = () => Latest,
        Zones = reference ? [] : ChosenZones(),
        Off = reference ? [] : [.. Settings.GpuOff],
    };

    /// <summary>Gewählte Zonen; alle gewählt (oder keine bekannt) = leer, dann läuft die ganze Reise.</summary>
    private List<string> ChosenZones()
    {
        var all = TourWorld?.Info.Chapters.Select(c => c.Id).ToList() ?? [];
        var chosen = all.Where(id => !Settings.GpuSkipZones.Contains(id)).ToList();
        return chosen.Count == 0 || chosen.Count == all.Count ? [] : chosen;
    }

    /// <summary>Die Welt sucht sich die stärkste Karte selbst: bei einer anderen von Hand gewählten stünde das Ergebnis unter dem falschen Namen. null = passt.</summary>
    private string? WorldCardMismatch()
    {
        FreshAdapterIndex();
        return ChosenAdapter is { } chosen && _adapters.FirstOrDefault(a => a.Index == GpuDevice.Best(_adapters)) is { } best && best.Name != chosen.Name
            ? L.T($"Die 3D-Welt läuft immer auf der stärksten Grafikkarte ({best.Name}), gewählt ist {chosen.Name}. Zum Messen dort „Automatisch“ oder die stärkste Karte wählen.",
                  $"The 3D world always runs on the fastest graphics card ({best.Name}), but {chosen.Name} is selected. Choose “Automatic” or the fastest card to measure it.")
            : null;
    }

    private async Task<List<TestResult>> WorldCore(WorldCard card, bool reference, CancellationToken ct)
    {
        BusyStatus = card.Info.Name;
        var o = WorldOptions(reference);
        var r = await WorldRunner.RunAsync(card.Info, o, ct);
        ct.ThrowIfCancellationRequested();
        // Esc in der Welt beendet den ganzen Test wie der Abbrechen-Knopf: nichts speichern, sonst verdrängte ein leerer Lauf ältere
        if (r.Aborted && r.Error is null) throw new OperationCanceledException();
        var list = WorldRunner.ToResults(card.Info, r, o);
        list.ForEach(ApplyResult);
        if (list[0].Error is { } error)
        {
            Notice = card.Info.Name + ": " + error;
            NoticeIsError = true;
        }
        else if (string.Join(" ", new[] { WorldRunner.NoPointsReason(r, o), WorldRunner.SettingsNote(r, o) }.OfType<string>()) is { Length: > 0 } why)
        {
            Notice = why;
            NoticeIsError = false;
        }
        return list;
    }

    [RelayCommand]
    private Task RunWorld(WorldCard? card) => card == null || !card.Info.Installed ? Task.CompletedTask : Guard("gpu", card.Info.Name, async ct =>
    {
        if (WorldCardMismatch() is { } wrong) throw new InvalidOperationException(wrong);
        await WarmUp(ct, cpu: false, gpu: true);
        var list = await WorldCore(card, false, ct);
        // abgestürzt: Guard meldet den Grund, ein Lauf ohne Messwert wird nicht gespeichert
        if (list[0].Error is { } error) throw new InvalidOperationException(card.Info.Name + ": " + error);
        SaveRun("gpu", list);
    });

    private Task<List<TestResult>> ComputeCore(CancellationToken ct, double from, double to)
    {
        int adapter = FreshAdapterIndex();
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() =>
        {
            var list = new List<TestResult>();
            var a = new TestResult { Id = "gpu.flops", Category = BenchCategory.Gpu, De = "Rechenleistung FP32", En = "Compute FP32" };
            var b = new TestResult { Id = "gpu.bandwidth", Category = BenchCategory.Gpu, De = "Grafikspeicher", En = "Video memory" };
            void Done(TestResult r)
            {
                list.Add(r);
                ctx.Result(r);
            }
            GpuCompute? gc = null;
            try
            {
                // ein Fehler (Treiber, kein Gerät) kostet nur diesen Teil: im Grafik- und Komplett-Test bleiben die anderen Ergebnisse
                try
                {
                    gc = new GpuCompute(adapter);
                    // je Teil eine eigene Kurve mit Einheit: in einer gemeinsamen stünden TFLOPS und GB/s ohne Einheit nebeneinander
                    _ui.BeginInvoke(() => ResetLive("TFLOPS"));
                    ctx.Status(L.T("Rechenleistung (FP32)", "Compute (FP32)"));
                    ctx.Progress(0.02);
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    double tf = gc.MeasureFlops(TimeSpan.FromSeconds(8), ct, v => { ctx.Live("gpu.rate", v); ctx.Progress(Math.Min(0.5, sw.Elapsed.TotalSeconds / 16)); });
                    a.Seconds = sw.Elapsed.TotalSeconds;
                    a.Metrics.Add(Metric.Of("tflops", "Rechenleistung", "Compute", tf, "TFLOPS"));
                    a.Score = Scoring.Points("gpu.flops", tf);
                    // abgebrochen: der Teilwert ist kein Ergebnis
                    ct.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { a.Error = ex.Message; }
                Done(a);
                if (gc == null)
                {
                    b.Error = a.Error;
                    Done(b);
                    return list;
                }
                try
                {
                    _ui.BeginInvoke(() => ResetLive("GB/s"));
                    ctx.Status(L.T("Grafikspeicher-Bandbreite", "Video memory bandwidth"));
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    double bw = gc.MeasureBandwidth(TimeSpan.FromSeconds(6), ct, v => { ctx.Live("gpu.rate", v); ctx.Progress(0.5 + Math.Min(0.5, sw.Elapsed.TotalSeconds / 12)); });
                    b.Seconds = sw.Elapsed.TotalSeconds;
                    b.Metrics.Add(Metric.Of("bandwidth", "Bandbreite", "Bandwidth", bw, "GB/s"));
                    b.Metrics.Add(Metric.Of("vram", "Grafikspeicher", "Video memory", gc.VramBytes / 1073741824.0, "GB"));
                    b.Score = Scoring.Points("gpu.bandwidth", bw);
                    ct.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { b.Error = ex.Message; }
                Done(b);
                ctx.Progress(1);
                return list;
            }
            finally
            {
                gc?.Dispose();
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunCompute() => Guard("gpu", L.T("Grafik-Rechentest", "Graphics compute test"), async ct =>
    {
        ResetRows(ComputeRows);
        ResetLive("");
        await WarmUp(ct, cpu: false, gpu: true);
        var results = await ComputeCore(ct, 0, 1);
        SaveRun("gpu", results);
    });

    /// <summary>Warum der letzte Grafiktest die 3D-Welt ausließ; null = lief mit.</summary>
    private string? _worldSkipped;

    /// <summary>Alle Grafiktests: installierte Welten in der Referenzeinstellung, dann die Rechentests.</summary>
    private async Task<List<TestResult>> GpuAllCore(CancellationToken ct, double from, double to)
    {
        var list = new List<TestResult>();
        var worlds = Worlds.Where(w => w.Info.Installed).ToList();
        // ausgelassen statt als gescheitert gespeichert: sonst verdrängte dieser Lauf den Bericht der letzten gelungenen Reise
        _worldSkipped = worlds.Count > 0 ? WorldCardMismatch() : null;
        if (_worldSkipped is { } why)
        {
            worlds.Clear();
            Notice = why;
            NoticeIsError = false;
        }
        double span = to - from, step = span / (worlds.Count + 1);
        for (int i = 0; i < worlds.Count; i++)
        {
            BusyProgress = from + step * i;
            list.AddRange(await WorldCore(worlds[i], true, ct));
        }
        list.AddRange(await ComputeCore(ct, from + step * worlds.Count, to));
        return list;
    }

    [RelayCommand]
    private Task RunGpu() => Guard("gpu", L.T("Grafik-Test", "Graphics test"), async ct =>
    {
        ResetRows(ComputeRows);
        ResetLive("");
        await WarmUp(ct, cpu: false, gpu: true);
        var results = await GpuAllCore(ct, 0, 1);
        SaveRun("gpu", results);
        // noch einmal: der Hinweis vom Anfang ist bis hier schon wieder verschwunden
        if (_worldSkipped is { } why && Store.SaveError == null) Notice = why;
    });

    /// <summary>Prozessor und/oder Grafikkarte vor der Messung aufwärmen, damit ein kalter Start nicht höher punktet als ein zweiter Lauf; 0 = aus.</summary>
    private async Task WarmUp(CancellationToken ct, bool cpu, bool gpu)
    {
        int seconds = Settings.WarmupSeconds;
        if (seconds < 15) _standardKinds.ExceptWith(["cpu", "gpu", "all"]); // erst jetzt gelesen: während des Laufs verkürzt = nicht teilbar
        if (seconds <= 0 || Demo) return;
        // im Komplett-Test kommt die Grafikkarte erst bei 72 %: dort stehen bleiben statt auf 0 zu springen
        double at = BusyProgress;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var state = new StressState();
        var tasks = new List<Task>();
        _warmingUp = true;
        try
        {
            // im try: scheitert das Starten der zweiten Last, hält finally die erste an und gibt den Merker frei
            if (cpu) tasks.Add(Task.Factory.StartNew(() => CpuStress.Run(Environment.ProcessorCount, state, cts.Token), cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
            if (gpu)
            {
                int adapter = FreshAdapterIndex();
                tasks.Add(Task.Factory.StartNew(() => { using var gc = new GpuCompute(adapter); gc.ScanLoop(state, 0, cts.Token); }, cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
            }
            for (int left = seconds; left > 0; left--)
            {
                BusyStatus = L.T($"Aufwärmen, damit die Messung unter Betriebstemperatur läuft … {left} s", $"Warming up so the test runs at operating temperature … {left} s");
                BusyProgress = at;
                await Task.Delay(1000, ct);
                // Grafikkarte fehlt oder Treiber streikt: dann eben ohne Aufwärmen, die Messung selbst meldet den Fehler
                if (tasks.All(t => t.IsCompleted)) break;
            }
        }
        finally
        {
            cts.Cancel();
            try { await Task.WhenAll(tasks); } catch { }
            _warmingUp = false;
        }
        // Rechenfehler unter Last heißen: der PC ist nicht stabil, dann taugen auch die Punkte nichts
        if (state.Errors > 0)
            _warmupWarning ??= L.T($"Beim Aufwärmen gab es {Fmt.N0(state.Errors)} Rechenfehler ({state.FirstError}). Der PC läuft unter Last nicht stabil (Übertaktung, Spannung, Temperatur); die Ergebnisse sind nicht verlässlich.",
                                 $"Warming up found {Fmt.N0(state.Errors)} calculation errors ({state.FirstError}). The PC is not stable under load (overclock, voltage, temperature); the results are not reliable.");
    }

    private bool _warmingUp;

    /// <summary>Warnung aus dem Aufwärmen: bleibt nach der Messung stehen, auch wenn diese ihre eigene Meldung setzt.</summary>
    private string? _warmupWarning;

    [RelayCommand]
    private Task RunAll() => Guard("all", L.T("Komplett-Test", "Full benchmark"), async ct =>
    {
        ResetRows(_rows.Values);
        var all = new List<TestResult>();
        var failed = new List<string>();
        // Ein Bereich, der nicht messen kann (kein Platz auf dem Laufwerk, keine Grafikkarte), kostet nicht die übrigen Ergebnisse
        async Task Phase(BenchCategory cat, Func<Task<List<TestResult>>> run)
        {
            try
            {
                all.AddRange(await run());
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed.Add(CategoryName(cat));
                // beide Sprachen fest: CategoryName liefert nur die gerade eingestellte, gespeichert wird aber beides
                all.Add(new TestResult
                {
                    Id = cat.ToString().ToLowerInvariant() + ".error",
                    Category = cat,
                    De = CategoryName(cat, german: true) + " nicht gemessen",
                    En = CategoryName(cat, german: false) + " not measured",
                    Error = ex.Message,
                });
            }
        }
        ResetLive("");
        // jede Hälfte direkt vor ihrer Messung: sonst stünde die Grafikkarte nach dem Aufwärmen drei Minuten still und würde kalt gemessen
        await WarmUp(ct, cpu: true, gpu: false);
        await Phase(BenchCategory.Cpu, () => CpuCore(ct, 0.00, 0.40));
        ResetLive("GB/s");
        await Phase(BenchCategory.Memory, () => MemCore(ct, 0.40, 0.52));
        ResetLive("MB/s");
        await Phase(BenchCategory.Disk, () => DiskCore(ct, 0.52, 0.72));
        ResetLive("");
        // in der Phase: scheitert schon das Aufwärmen (Treiber), fehlt nur die Grafik, die übrigen Ergebnisse bleiben
        _worldSkipped = null;
        await Phase(BenchCategory.Gpu, async () =>
        {
            await WarmUp(ct, cpu: false, gpu: true);
            return await GpuAllCore(ct, 0.72, 1.00);
        });
        var run = SaveRun("all", all);
        // einzelne Tests mit Fehler brechen ihren Bereich nicht mehr ab: auch sie nennen, sonst hieße es nur „Fertig: – Punkte.“
        failed.AddRange(all.Where(t => t.Error != null && !t.Id.EndsWith(".error")).Select(t => L.T(t.De, t.En)));
        // ohne Gesamtwert sagen, welcher Bereich fehlt (auch, wenn Tests in den Einstellungen aus sind)
        var partial = run.Total > 0 ? [] : Scoring.AllCategories.Where(c => !Scoring.Complete(run, c)).Select(CategoryName).ToList();
        var done = run.Total > 0
            ? L.T($"Fertig: {Fmt.Score(run.Total)} Punkte.", $"Done: {Fmt.Score(run.Total)} points.")
            : L.T($"Fertig, ohne Gesamtwert: {string.Join(", ", partial)} unvollständig (Tests in den Einstellungen aus oder nicht gemessen).",
                  $"Done, no total score: {string.Join(", ", partial)} incomplete (tests turned off in the settings or not measured).");
        if (_worldSkipped is { } skipped) done += " " + skipped;
        // nicht gespeichert: die rote Meldung aus SaveRun stehen lassen, sonst sähe der Nutzer nur „Fertig“
        if (!Demo && all.Count > 0 && Store.SaveError != null) { }
        else if (failed.Count == 0)
            Notice = done;
        else
        {
            Notice = done + L.T($" Nicht gemessen: {string.Join(", ", failed)} (Grund in den Ergebnissen).",
                                $" Not measured: {string.Join(", ", failed)} (reason in the results).");
            NoticeIsError = true;
        }
        Page = "home";
        RunFinished?.Invoke(run);
    });

    /// <summary>Komplett-Test fertig (für Ton und Hinweis im Infobereich).</summary>
    public event Action<BenchRun>? RunFinished;

    /// <summary>Komplett-Test ohne Ergebnis zu Ende (Grund als Text), nicht beim Abbrechen.</summary>
    public event Action<string>? RunFailed;
}

public sealed partial class MainViewModel
{
    /// <summary>Bildschirmfotos: Live-Ansichten mit Beispielwerten füllen (Pfadverfolgung, Sensorverläufe, Stabilitätstest).</summary>
    public void ApplyDemoLive()
    {
        var pt = new PathTracer(CpuBench.RenderWidth, CpuBench.RenderHeight);
        Parallel.For(0, Environment.ProcessorCount, t =>
        {
            for (int i = 0; i < pt.TileCount * 32 / Environment.ProcessorCount; i++) pt.RenderNext();
        });
        RenderImage = new WriteableBitmap(pt.Width, pt.Height, 96, 96, PixelFormats.Bgra32, null);
        var buf = new byte[pt.Width * pt.Height * 4];
        pt.Snapshot(buf);
        RenderImage.WritePixels(new System.Windows.Int32Rect(0, 0, pt.Width, pt.Height), buf, pt.Width * 4, 0);
        RenderInfo = L.T($"{pt.Width} × {pt.Height} · {pt.AveragePasses:0.0} Durchgänge je Bildpunkt", $"{pt.Width} × {pt.Height} · {pt.AveragePasses:0.0} passes per pixel");

        var rnd = new Random(7);
        double[] Curve(double baseV, double amp, double noise) => Enumerable.Range(0, 240)
            .Select(i => Math.Max(0, baseV + amp * (1 - Math.Exp(-i / 30.0)) + (rnd.NextDouble() - 0.5) * noise)).ToArray();
        HistoryCpu = Curve(20, 79, 3).Select(v => Math.Min(100, v)).ToArray();
        HistoryCpuClock = Curve(4.2, 0.65, 0.06);
        HistoryGpu = Curve(10, 88, 4).Select(v => Math.Min(100, v)).ToArray();
        HistoryGpuTemp = Curve(41, 30, 0.8);
        HistoryGpuPower = Curve(30, 266, 12);
        HistoryCpuTemp = Curve(42, 33, 0.8);
        HistoryCpuPower = Curve(25, 64, 4);
        HistoryGpuHotspot = Curve(49, 32, 0.8);
        SensorCpu = "99 %";
        SensorCpuClock = L.German ? "4,85 GHz" : "4.85 GHz";
        SensorGpu = "98 %";
        SensorGpuTemp = "66 °C";
        SensorCpuTemp = "75 °C";
        SensorCpuPower = "89 W";
        SensorGpuHotspot = "66 °C · Hotspot 79 °C";
        OnPropertyChanged(nameof(SensorCpuTempPower));
        SensorPower = "296 W";
        SensorRam = L.German ? "18,6 / 32 GB" : "18.6 / 32 GB";
        SensorGpuClock = "2745 MHz";
        SensorGpuFan = "54 %";
        SensorVram = L.German ? "11,2 / 16 GB" : "11.2 / 16 GB";
        VramLoadValue = 70;
        CpuLoadValue = 99;
        GpuLoadValue = 98;
        RamLoadValue = 58;
        // Live-Ansicht je Thread: Last ungleich verteilt wie in einem Spiel
        double[] demoLoad = [97, 92, 88, 64, 99, 71, 45, 38, 82, 23, 57, 12, 66, 31, 18, 9];
        UpdateCores(demoLoad, demoLoad.Select((l, i) => 4850 - i * 18 - (100 - l) * 2.5).ToArray());
        LiveRate = Curve(5.5, 1.3, 0.15);
        LiveRateText = L.German ? "6,82" : "6.82";
        StressElapsed = "00:42:17";
        StressRemaining = L.T("noch 00:17:43", "00:17:43 left");
        StressVram = true;
        StressCpuRounds = Fmt.N0(184_212);
        StressMemRounds = Fmt.N0(1_906);
        StressGpuRounds = Fmt.N0(12_480);
        StressVramRounds = Fmt.N0(1_560);
        StressVerdict = L.T("Läuft: bisher keine Fehler", "Running: no errors so far");
        StressVerdictTone = 1;
    }
}
