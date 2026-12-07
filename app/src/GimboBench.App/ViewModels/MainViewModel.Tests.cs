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

/// <summary>Ein Laufwerkstest mit Lese- und Schreibzeile.</summary>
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
        foreach (var (id, row) in _rows)
        {
            var scores = Store.Runs.SelectMany(r => r.Tests).Where(t => t.Id == id && t.Ok).ToList();
            if (row.State == RowState.Waiting && scores.Count > 0 && !IsBusy) row.Apply(scores[0]);
            // Vergleich: der Lauf vor dem, der gerade angezeigt wird
            row.Previous = scores.Count == 0 ? 0
                : row.Score > 0 && Math.Abs(row.Score - scores[0].Score) < 1e-6 ? scores.ElementAtOrDefault(1)?.Score ?? 0
                : scores[0].Score;
        }
        if (CacheLatency is null)
        {
            var lat = Store.Runs.SelectMany(r => r.Tests).FirstOrDefault(t => t.Id == "mem.latency" && t.Series is { Count: > 0 });
            if (lat?.SeriesX != null)
            {
                CacheSizes = [.. lat.SeriesX];
                CacheLatency = [.. lat.Series!];
            }
        }
        foreach (var w in Worlds)
        {
            var last = Store.Runs.SelectMany(r => r.Tests).FirstOrDefault(t => t.Id == w.Info.TestId && t.Ok);
            if (last != null && w.Fps <= 0) w.Apply(last);
        }
    }

    private void ResetRows(IEnumerable<TestRow> rows)
    {
        foreach (var r in rows)
        {
            r.Reset();
            r.Previous = Store.Runs.SelectMany(x => x.Tests).FirstOrDefault(t => t.Id == r.Id && t.Ok)?.Score ?? 0;
        }
    }

    // ------------------------------------------------------------------ Live-Werte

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

    // ------------------------------------------------------------------ CPU

    public int CpuThreadsMax => Environment.ProcessorCount;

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
        var bench = new CpuBench
        {
            Seconds = Settings.CpuSeconds,
            Threads = Settings.CpuThreads > 0 ? Settings.CpuThreads : Environment.ProcessorCount,
            Single = Settings.CpuSingle,
            Multi = Settings.CpuMulti,
            RenderView = pt => _ui.BeginInvoke(() => SetTracer(pt)),
        };
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() => bench.Run(ctx), ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunCpu() => Guard("cpu", L.T("Prozessor-Test", "Processor test"), async ct =>
    {
        ResetRows(CpuSingleRows.Concat(CpuMultiRows));
        ResetLive("");
        var results = await CpuCore(ct, 0, 1);
        SaveRun("cpu", results);
    });

    // ------------------------------------------------------------------ Arbeitsspeicher

    private Task<List<TestResult>> MemCore(CancellationToken ct, double from, double to)
    {
        _curve.Clear();
        CacheLatency = [];
        var bench = new MemoryBench { SizeMb = Settings.MemSizeMb, Threads = Environment.ProcessorCount };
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

    // ------------------------------------------------------------------ Laufwerke

    public ObservableCollection<Choice> DriveChoices { get; } = [];
    private readonly List<string> _driveRoots = [];

    [ObservableProperty] private int _driveIndex = -1;

    partial void OnDriveIndexChanged(int value)
    {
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

    private void LoadDrives()
    {
        DriveChoices.Clear();
        _driveRoots.Clear();
        foreach (var d in DiskBench.Drives())
        {
            string label;
            try
            {
                label = $"{d.Name.TrimEnd('\\')}  {d.VolumeLabel}  ·  {Fmt.Bytes(d.AvailableFreeSpace)} {L.T("frei", "free")}";
            }
            catch
            {
                label = d.Name;
            }
            _driveRoots.Add(d.Name);
            DriveChoices.Add(new Choice(_driveRoots.Count - 1, label));
        }
        int i = _driveRoots.FindIndex(r => string.Equals(r, Settings.DiskDrive, StringComparison.OrdinalIgnoreCase));
        if (i < 0) i = _driveRoots.FindIndex(r => string.Equals(r, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase));
        DriveIndex = Math.Max(0, i);
    }

    private Task<List<TestResult>> DiskCore(CancellationToken ct, double from, double to)
    {
        var drive = DriveIndex >= 0 && DriveIndex < _driveRoots.Count ? _driveRoots[DriveIndex] : Path.GetPathRoot(Environment.SystemDirectory)!;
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

    // ------------------------------------------------------------------ Grafik

    public ObservableCollection<WorldCard> Worlds { get; } = [];
    public ObservableCollection<Choice> GpuChoices { get; } = [];
    private List<GpuAdapter> _adapters = [];

    public bool HasWorlds => Worlds.Count > 0;

    private void LoadGpuAdapters()
    {
        try { _adapters = GpuDevice.Adapters(); } catch { _adapters = []; }
        GpuChoices.Clear();
        GpuChoices.Add(new Choice(-1, L.T("Automatisch (schnellste)", "Automatic (fastest)")));
        foreach (var a in _adapters.Where(a => !a.Software))
            GpuChoices.Add(new Choice(a.Index, $"{a.Name} · {Fmt.Bytes(a.VramBytes)}"));
        OnPropertyChanged(nameof(GpuAdapterValue));
    }

    public int GpuAdapterValue
    {
        get => Settings.GpuAdapter;
        set
        {
            Settings.GpuAdapter = value;
            SettingsChanged();
        }
    }

    private int AdapterIndex => Settings.GpuAdapter >= 0 ? Settings.GpuAdapter : (_adapters.Count > 0 ? GpuDevice.Best(_adapters) : 0);

    public void LoadWorlds()
    {
        Worlds.Clear();
        foreach (var w in WorldCatalog.Load()) Worlds.Add(new WorldCard(w));
        OnPropertyChanged(nameof(HasWorlds));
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

    public bool IsReferencePreset => Settings.GpuWidth == 2560 && Settings.GpuHeight == 1440 && Settings.GpuQuality == GpuQuality.Ultra && Settings.GpuScaling == 100;

    public string PresetHint => IsReferencePreset
        ? L.T("Bezugseinstellung: Ergebnisse geben Punkte und sind mit anderen PCs vergleichbar.", "Reference settings: results give points and compare with other PCs.")
        : L.T("Eigene Einstellung: gemessen werden Bilder/s, Punkte gibt es nur in der Bezugseinstellung (2560 × 1440, Ultra, nativ).",
              "Custom settings: frames per second are measured, points are only given at reference settings (2560 × 1440, Ultra, native).");

    [RelayCommand]
    private void UseReferencePreset()
    {
        Settings.GpuWidth = 2560;
        Settings.GpuHeight = 1440;
        Settings.GpuQuality = GpuQuality.Ultra;
        Settings.GpuScaling = 100;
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
        Upscaler = Settings.GpuUpscaler,
        RayTracing = Settings.GpuRayTracing,
        Fullscreen = Settings.GpuFullscreen,
        Hud = Settings.GpuShowHud,
        German = L.German,
    };

    private async Task<TestResult> WorldCore(WorldCard card, bool reference, CancellationToken ct)
    {
        card.Running = true;
        try
        {
            BusyStatus = card.Info.Name;
            var o = WorldOptions(reference);
            var r = await WorldRunner.RunAsync(card.Info, o, ct);
            ct.ThrowIfCancellationRequested();
            var t = WorldRunner.ToResult(card.Info, r, o);
            ApplyResult(t);
            return t;
        }
        finally
        {
            card.Running = false;
        }
    }

    [RelayCommand]
    private Task RunWorld(WorldCard? card) => card == null || !card.Info.Installed ? Task.CompletedTask : Guard("gpu", card.Info.Name, async ct =>
    {
        var t = await WorldCore(card, false, ct);
        SaveRun("gpu", [t]);
    });

    private Task<List<TestResult>> ComputeCore(CancellationToken ct, double from, double to)
    {
        int adapter = AdapterIndex;
        var ctx = Ctx(ct, from, to);
        return Task.Factory.StartNew(() =>
        {
            var list = new List<TestResult>();
            using var gc = new GpuCompute(adapter);
            ctx.Status(L.T("Rechenleistung (FP32)", "Compute (FP32)"));
            ctx.Progress(0.02);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double tf = gc.MeasureFlops(TimeSpan.FromSeconds(8), ct, v => { ctx.Live("gpu.rate", v); ctx.Progress(Math.Min(0.5, sw.Elapsed.TotalSeconds / 16)); });
            var a = new TestResult { Id = "gpu.flops", Category = BenchCategory.Gpu, De = "Rechenleistung FP32", En = "Compute FP32", Seconds = sw.Elapsed.TotalSeconds };
            a.Metrics.Add(Metric.Of("tflops", "Rechenleistung", "Compute", tf, "TFLOPS"));
            a.Score = Scoring.Points("gpu.flops", tf);
            list.Add(a);
            ctx.Result(a);
            ct.ThrowIfCancellationRequested();
            ctx.Status(L.T("Grafikspeicher-Bandbreite", "Video memory bandwidth"));
            sw.Restart();
            double bw = gc.MeasureBandwidth(TimeSpan.FromSeconds(6), ct, v => { ctx.Live("gpu.rate", v); ctx.Progress(0.5 + Math.Min(0.5, sw.Elapsed.TotalSeconds / 12)); });
            var b = new TestResult { Id = "gpu.bandwidth", Category = BenchCategory.Gpu, De = "Grafikspeicher", En = "Video memory", Seconds = sw.Elapsed.TotalSeconds };
            b.Metrics.Add(Metric.Of("bandwidth", "Bandbreite", "Bandwidth", bw, "GB/s"));
            b.Metrics.Add(Metric.Of("vram", "Grafikspeicher", "Video memory", gc.VramBytes / 1073741824.0, "GB"));
            b.Score = Scoring.Points("gpu.bandwidth", bw);
            list.Add(b);
            ctx.Result(b);
            ctx.Progress(1);
            return list;
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    private Task RunCompute() => Guard("gpu", L.T("Grafik-Rechentest", "Graphics compute test"), async ct =>
    {
        ResetRows(ComputeRows);
        ResetLive("");
        var results = await ComputeCore(ct, 0, 1);
        SaveRun("gpu", results);
    });

    /// <summary>Alle Grafiktests: installierte Welten in der Bezugseinstellung, dann die Rechentests.</summary>
    private async Task<List<TestResult>> GpuAllCore(CancellationToken ct, double from, double to)
    {
        var list = new List<TestResult>();
        var worlds = Worlds.Where(w => w.Info.Installed && w.Selected).ToList();
        double span = to - from, step = span / (worlds.Count + 1);
        for (int i = 0; i < worlds.Count; i++)
        {
            BusyProgress = from + step * i;
            list.Add(await WorldCore(worlds[i], true, ct));
        }
        list.AddRange(await ComputeCore(ct, from + step * worlds.Count, to));
        return list;
    }

    [RelayCommand]
    private Task RunGpu() => Guard("gpu", L.T("Grafik-Test", "Graphics test"), async ct =>
    {
        ResetRows(ComputeRows);
        ResetLive("");
        var results = await GpuAllCore(ct, 0, 1);
        SaveRun("gpu", results);
    });

    // ------------------------------------------------------------------ Komplett-Test

    [RelayCommand]
    private Task RunAll() => Guard("all", L.T("Komplett-Test", "Full benchmark"), async ct =>
    {
        ResetRows(_rows.Values);
        var all = new List<TestResult>();
        ResetLive("");
        all.AddRange(await CpuCore(ct, 0.00, 0.40));
        ResetLive("GB/s");
        all.AddRange(await MemCore(ct, 0.40, 0.52));
        ResetLive("MB/s");
        all.AddRange(await DiskCore(ct, 0.52, 0.72));
        ResetLive("");
        all.AddRange(await GpuAllCore(ct, 0.72, 1.00));
        var run = SaveRun("all", all);
        Notice = L.T($"Fertig: {Fmt.Score(run.Total)} Punkte.", $"Done: {Fmt.Score(run.Total)} points.");
        NoticeIsError = false;
        Page = "home";
        RunFinished?.Invoke(run);
    });

    /// <summary>Komplett-Test fertig (für Ton und Hinweis im Infobereich).</summary>
    public event Action<BenchRun>? RunFinished;

    // ------------------------------------------------------------------ Stabilitätstest

    [ObservableProperty] private bool _stressCpu = true;
    [ObservableProperty] private bool _stressMem = true;
    [ObservableProperty] private bool _stressGpu = true;
    [ObservableProperty] private string _stressElapsed = "00:00:00";
    [ObservableProperty] private string _stressRemaining = "";
    [ObservableProperty] private long _stressCpuErrors;
    [ObservableProperty] private long _stressMemErrors;
    [ObservableProperty] private long _stressGpuErrors;
    [ObservableProperty] private string _stressCpuRounds = "–";
    [ObservableProperty] private string _stressMemRounds = "–";
    [ObservableProperty] private string _stressGpuRounds = "–";
    [ObservableProperty] private string _stressVerdict = "";
    [ObservableProperty] private int _stressVerdictTone; // 0 neutral, 1 gut, 2 Warnung, 3 Fehler
    [ObservableProperty] private string _stressDetail = "";

    private StressState? _stress;
    private DateTime _stressStart;
    private TimeSpan _stressLength;
    private CancellationTokenSource? _stressCts;

    public bool StressRunning => BusyKind == "stress";

    partial void OnBusyKindChanged(string value) => OnPropertyChanged(nameof(StressRunning));

    [RelayCommand]
    private Task RunStress() => Guard("stress", L.T("Stabilitätstest", "Stability test"), async ct =>
    {
        if (!StressCpu && !StressMem && !StressGpu)
        {
            Notice = L.T("Bitte mindestens einen Bereich wählen.", "Please pick at least one area.");
            return;
        }
        var state = new StressState();
        _stress = state;
        _stressStart = DateTime.Now;
        _stressLength = TimeSpan.FromMinutes(Settings.StressMinutes);
        StressCpuErrors = StressMemErrors = StressGpuErrors = 0;
        StressVerdict = L.T("Läuft …", "Running …");
        StressVerdictTone = 0;
        StressDetail = "";
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _stressCts = linked;
        var token = linked.Token;
        int threads = Environment.ProcessorCount;
        var tasks = new List<Task>();
        if (StressMem)
        {
            // Anteil des freien Arbeitsspeichers (ohne Sensoren: Anteil der Hälfte des gesamten)
            double freeGb = !double.IsNaN(Latest.RamTotalGb) && Latest.RamTotalGb > 0 ? Latest.RamTotalGb - Latest.RamUsedGb
                : GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2.0 / 1073741824.0;
            long bytes = (long)(freeGb * 1073741824.0 * (Settings.StressMemPercent / 100.0));
            int memThreads = StressCpu ? Math.Max(2, threads / 4) : threads;
            tasks.Add(Task.Factory.StartNew(() => MemStress.Run(bytes, memThreads, state, null, token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
            if (StressCpu) threads -= memThreads;
        }
        if (StressCpu)
        {
            int cpuThreads = Math.Max(1, threads);
            tasks.Add(Task.Factory.StartNew(() => CpuStress.Run(cpuThreads, state, token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        }
        if (StressGpu)
        {
            int adapter = AdapterIndex;
            tasks.Add(Task.Factory.StartNew(() =>
            {
                using var gc = new GpuCompute(adapter);
                gc.ScanLoop(state, 0.5, token);
            }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        }
        BusyStatus = L.T("Volle Last auf den gewählten Bereichen", "Full load on the selected areas");
        try
        {
            var all = Task.WhenAll(tasks);
            var timeout = Task.Delay(_stressLength, token);
            await Task.WhenAny(all, timeout);
            linked.Cancel();
            try { await all; } catch (OperationCanceledException) { }
        }
        finally
        {
            _stressCts = null;
            StressTick(Latest);
        }
        bool userStop = ct.IsCancellationRequested;
        var ran = DateTime.Now - _stressStart;
        if (state.Errors > 0)
        {
            StressVerdict = L.T($"Fehler gefunden ({state.Errors:N0})", $"Errors found ({state.Errors:N0})");
            StressVerdictTone = 3;
            StressDetail = state.FirstError ?? "";
        }
        else if (_stressAbortReason.Length > 0)
        {
            StressVerdict = L.T("Zum Schutz beendet", "Stopped for protection");
            StressVerdictTone = 2;
            StressDetail = _stressAbortReason;
        }
        else
        {
            StressVerdict = userStop
                ? L.T($"Keine Fehler in {Fmt.Duration(ran)} (vorzeitig beendet)", $"No errors in {Fmt.Duration(ran)} (stopped early)")
                : L.T($"Stabil: keine Fehler in {Fmt.Duration(ran)}", $"Stable: no errors in {Fmt.Duration(ran)}");
            StressVerdictTone = userStop ? 0 : 1;
        }
        _stressAbortReason = "";
        if (userStop) throw new OperationCanceledException();
    });

    private string _stressAbortReason = "";

    /// <summary>Jede Sekunde (vom Sensortakt): Zähler, Restzeit, Schutzgrenzen, Abbruch bei Fehler.</summary>
    private void StressTick(SensorSnapshot s)
    {
        var st = _stress;
        if (st == null || BusyKind != "stress") return;
        var ran = DateTime.Now - _stressStart;
        StressElapsed = ran.ToString(@"hh\:mm\:ss");
        var rest = _stressLength - ran;
        StressRemaining = rest > TimeSpan.Zero ? L.T("noch ", "") + rest.ToString(@"hh\:mm\:ss") + L.T("", " left") : "";
        BusyProgress = Math.Clamp(ran / _stressLength, 0, 1);
        StressCpuErrors = st.CpuErrors;
        StressMemErrors = st.MemErrors;
        StressGpuErrors = st.GpuErrors;
        StressCpuRounds = StressCpu ? Fmt.N0(st.CpuRounds) : "–";
        StressMemRounds = StressMem ? Fmt.N0(st.MemRounds) : "–";
        StressGpuRounds = StressGpu ? Fmt.N0(st.GpuRounds) : "–";
        if (st.Errors > 0)
        {
            StressVerdict = L.T($"Fehler gefunden ({st.Errors:N0})", $"Errors found ({st.Errors:N0})");
            StressVerdictTone = 3;
            StressDetail = st.FirstError ?? "";
            if (Settings.StressStopOnError) _stressCts?.Cancel();
        }
        if (StressGpu && !double.IsNaN(s.GpuTemp) && s.GpuTemp >= Settings.StressGpuTempLimit)
        {
            _stressAbortReason = L.T($"Grafikkarte erreichte {s.GpuTemp:0} °C (Grenze {Settings.StressGpuTempLimit} °C).",
                                     $"Graphics card reached {s.GpuTemp:0} °C (limit {Settings.StressGpuTempLimit} °C).");
            _stressCts?.Cancel();
        }
    }
}

public sealed partial class MainViewModel
{
    /// <summary>Bildschirmfotos: Live-Ansichten mit Beispielwerten füllen (Pfadverfolgung, Sensorverläufe, Stabilitätstest).</summary>
    public void ApplyDemoLive()
    {
        var pt = new PathTracer(CpuBench.RenderWidth, CpuBench.RenderHeight, Environment.ProcessorCount);
        Parallel.For(0, Environment.ProcessorCount, t =>
        {
            for (int i = 0; i < pt.TileCount * 32 / Environment.ProcessorCount; i++) pt.RenderNext(t);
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
        HistoryCpuClock = Curve(3.6, 0.85, 0.08);
        HistoryGpu = Curve(10, 88, 4).Select(v => Math.Min(100, v)).ToArray();
        HistoryGpuTemp = Curve(41, 30, 0.8);
        HistoryGpuPower = Curve(30, 185, 10);
        SensorCpu = "99 %";
        SensorCpuClock = L.German ? "4,45 GHz" : "4.45 GHz";
        SensorGpu = "98 %";
        SensorGpuTemp = "71 °C";
        SensorPower = "214 W";
        SensorRam = L.German ? "41,2 / 64 GB" : "41.2 / 64 GB";
        LiveRate = Curve(5.5, 1.3, 0.15);
        LiveRateText = L.German ? "6,82" : "6.82";
        StressElapsed = "00:42:17";
        StressRemaining = L.T("noch 00:17:43", "00:17:43 left");
        StressCpuRounds = Fmt.N0(184_212);
        StressMemRounds = Fmt.N0(1_906);
        StressGpuRounds = Fmt.N0(12_480);
        StressVerdict = L.T("Läuft: bisher keine Fehler", "Running: no errors so far");
        StressVerdictTone = 1;
    }
}
