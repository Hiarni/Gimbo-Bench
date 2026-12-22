using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.Bench.Stress;
using GimboBench.Core.Sensors;
using GimboBench.Core.Util;
using GimboBench.Gpu;

namespace GimboBench.App.ViewModels;

/// <summary>Stabilitätstest: Prozessor (drei Lastarten), Arbeitsspeicher, Grafik-Rechenkern, Grafikspeicher und Laufwerk unter Dauerlast mit Fehlerprüfung.</summary>
public sealed partial class MainViewModel
{
    [ObservableProperty] private bool _stressCpu = true;
    [ObservableProperty] private bool _stressMem = true;
    [ObservableProperty] private bool _stressGpu = true;
    [ObservableProperty] private bool _stressVram;
    [ObservableProperty] private bool _stressDisk;
    [ObservableProperty] private string _stressElapsed = "00:00:00";
    [ObservableProperty] private string _stressRemaining = "";
    [ObservableProperty] private long _stressCpuErrors;
    [ObservableProperty] private long _stressMemErrors;
    [ObservableProperty] private long _stressGpuErrors;
    [ObservableProperty] private long _stressVramErrors;
    [ObservableProperty] private long _stressDiskErrors;
    [ObservableProperty] private string _stressCpuRounds = "–";
    [ObservableProperty] private string _stressMemRounds = "–";
    [ObservableProperty] private string _stressGpuRounds = "–";
    [ObservableProperty] private string _stressVramRounds = "–";
    [ObservableProperty] private string _stressDiskRounds = "–";
    [ObservableProperty] private string _stressCpuWhere = "";
    [ObservableProperty] private string _stressVerdict = "";
    [ObservableProperty] private int _stressVerdictTone; // 0 neutral, 1 gut, 2 Warnung, 3 Fehler
    [ObservableProperty] private string _stressDetail = "";

    private StressState? _stress;
    private readonly AwakeClock _stressClock = new(); // nicht die Uhrzeit: Zeitumstellung und Uhrabgleich verschöben die Laufzeit; Schlaf zählt nicht mit
    private TimeSpan _stressLength;
    private CancellationTokenSource? _stressCts;
    private string _stressAbortReason = "";

    public bool StressRunning => BusyKind == "stress";

    partial void OnBusyKindChanged(string value) => OnPropertyChanged(nameof(StressRunning));

    /// <summary>Zahl der gewählten Bauteile (= Fehlerkarten nebeneinander).</summary>
    public int StressParts => new[] { StressCpu, StressMem, StressGpu, StressVram, StressDisk }.Count(on => on);

    private void StressPartsChanged()
    {
        OnPropertyChanged(nameof(StressPreset));
        OnPropertyChanged(nameof(StressParts));
    }

    partial void OnStressCpuChanged(bool value) => StressPartsChanged();
    partial void OnStressMemChanged(bool value) => StressPartsChanged();
    partial void OnStressGpuChanged(bool value) { StressPartsChanged(); OnPropertyChanged(nameof(GpuTempMissing)); }
    partial void OnStressVramChanged(bool value) { StressPartsChanged(); OnPropertyChanged(nameof(GpuTempMissing)); }
    partial void OnStressDiskChanged(bool value) => StressPartsChanged();

    /// <summary>Dauer des Stabilitätstests in Minuten (0 = endlos); über das ViewModel, damit die markierte Vorgabe mitgeht.</summary>
    public int StressMinutes
    {
        get => Settings.StressMinutes;
        set
        {
            if (Settings.StressMinutes == value) return;
            Settings.StressMinutes = value;
            SettingsChanged();
            OnPropertyChanged();
            OnPropertyChanged(nameof(StressPreset));
        }
    }

    /// <summary>Welche Vorgabe der aktuellen Auswahl entspricht (für die Knöpfe oben), sonst „custom“.</summary>
    public string StressPreset => (StressCpu, StressMem, StressGpu, StressVram, StressDisk) switch
    {
        (true, true, true, true, false) => Settings.StressMinutes == 480 ? "burnin" : "system",
        (true, false, false, false, false) => "cpu",
        (false, true, false, false, false) => "mem",
        (false, false, true, false, false) => "gpu",
        (false, false, false, true, false) => "vram",
        (false, false, false, false, true) => "disk",
        _ => "custom",
    };

    [RelayCommand]
    private void ApplyStressPreset(string key)
    {
        StressCpu = key is "system" or "burnin" or "cpu";
        StressMem = key is "system" or "burnin" or "mem";
        StressGpu = key is "system" or "burnin" or "gpu";
        StressVram = key is "system" or "burnin" or "vram";
        StressDisk = key is "disk";
        if (key == "burnin") StressMinutes = 480;
        else if (key == "system" && StressMinutes == 480) StressMinutes = 60;
        OnPropertyChanged(nameof(StressPreset));
    }

    [RelayCommand]
    private Task RunStress() => Guard("stress", L.T("Stabilitätstest", "Stability test"), async ct =>
    {
        if (Demo)
        {
            // ohne Sensoren gäbe es weder Uhr noch Temperaturgrenze, nur echte Volllast
            Notice = L.T("In der Vorführung läuft kein Stabilitätstest.", "No stability test runs in the demo.");
            return;
        }
        if (!StressCpu && !StressMem && !StressGpu && !StressVram && !StressDisk)
        {
            Notice = L.T("Bitte mindestens ein Bauteil wählen.", "Please pick at least one component.");
            return;
        }
        string? drive = null;
        long diskSize = 0;
        if (StressDisk)
        {
            drive = ChosenDrive;
            // zu wenig Platz: gleich melden, nicht erst im Lauf; nicht im Fenster-Thread, eine schlafende USB-Platte braucht Sekunden
            diskSize = await Task.Run(() => DiskStress.SizeFor(drive));
        }
        var mode = (CpuStressMode)Settings.StressCpuMode;
        var state = new StressState();
        _stress = state;
        _stressClock.Restart();
        _stressLength = Settings.StressMinutes > 0 ? TimeSpan.FromMinutes(Settings.StressMinutes) : Timeout.InfiniteTimeSpan;
        _stressAbortReason = "";
        StressCpuErrors = StressMemErrors = StressGpuErrors = StressVramErrors = StressDiskErrors = 0;
        StressCpuWhere = "";
        StressVerdict = L.T("Läuft …", "Running …");
        StressVerdictTone = 0;
        StressDetail = "";
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _stressCts = linked;
        var token = linked.Token;
        int threads = Environment.ProcessorCount;
        var tasks = new List<Task>();
        Task Long(Action a) => Task.Factory.StartNew(a, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        if (StressMem)
        {
            // Anteil des freien Arbeitsspeichers (ohne Sensoren: Anteil der Hälfte des gesamten)
            double freeGb = !double.IsNaN(Latest.RamTotalGb) && Latest.RamTotalGb > 0 ? Latest.RamTotalGb - Latest.RamUsedGb
                : GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2.0 / 1073741824.0;
            long bytes = (long)(freeGb * 1073741824.0 * (Settings.StressMemPercent / 100.0));
            int memThreads = !StressCpu ? threads : mode == CpuStressMode.SingleCore ? Math.Max(2, threads - 2) : Math.Max(2, threads / 4);
            tasks.Add(Long(() => MemStress.Run(bytes, memThreads, state, token)));
            if (StressCpu) threads -= memThreads;
        }
        if (StressCpu)
        {
            int cpuThreads = Math.Max(1, threads);
            tasks.Add(Long(() => CpuStress.Run(cpuThreads, state, token, mode)));
        }
        if (StressGpu || StressVram)
        {
            int adapter = FreshAdapterIndex();
            bool core = StressGpu;
            double vram = StressVram ? (StressGpu ? 0.5 : 0.85) : 0;
            tasks.Add(Long(() =>
            {
                using var gc = new GpuCompute(adapter);
                gc.ScanLoop(state, vram, token, core);
            }));
        }
        if (drive != null) tasks.Add(Long(() => DiskStress.Run(drive, diskSize, state, token)));

        BusyStatus = L.T("Volle Last auf den gewählten Bauteilen", "Full load on the selected components");
        string failure = "";
        try
        {
            var timeout = Task.Delay(_stressLength, token);
            var pending = tasks.ToList();
            while (pending.Count > 0)
            {
                var done = await Task.WhenAny(pending.Append(timeout));
                if (done == timeout) break;
                if (done.IsFaulted && !token.IsCancellationRequested)
                {
                    // ein Teil ist ausgestiegen (Lesefehler, Grafiktreiber, kein Grafikspeicher frei …): alles beenden
                    failure = done.Exception?.InnerException?.Message ?? done.Exception?.Message ?? "";
                    break;
                }
                pending.Remove(done);
            }
            linked.Cancel();
            try { await Task.WhenAll(tasks); } catch { }
        }
        finally
        {
            _stressCts = null;
            StressTick(Latest);
        }
        bool userStop = ct.IsCancellationRequested;
        bool early = userStop && _stressLength != Timeout.InfiniteTimeSpan;
        var ran = _stressClock.Elapsed;
        string open = state.NotChecked(StressCpu, StressMem, StressGpu, StressVram, StressDisk);
        if (state.Errors > 0)
        {
            StressVerdict = L.T($"Fehler gefunden ({state.Errors:N0})", $"Errors found ({state.Errors:N0})");
            StressVerdictTone = 3;
            StressDetail = state.FirstError ?? "";
        }
        else if (failure.Length > 0)
        {
            StressVerdict = L.T("Test abgebrochen", "Test aborted");
            StressVerdictTone = 3;
            StressDetail = failure;
        }
        else if (_stressAbortReason.Length > 0)
        {
            StressVerdict = L.T("Zum Schutz beendet", "Stopped for protection");
            StressVerdictTone = 2;
            StressDetail = _stressAbortReason;
        }
        else if (!userStop && !state.AllCoresTested)
        {
            // Dauer zu kurz für eine volle Runde: über die übrigen Kerne sagt der Test nichts
            StressVerdict = L.T($"Keine Fehler, aber nur {state.CoresTested} von {state.CoresTotal} Kernen geprüft", $"No errors, but only {state.CoresTested} of {state.CoresTotal} cores tested");
            StressVerdictTone = 2;
            int minutes = (int)Math.Ceiling(state.CoresTotal * CpuStress.SecondsPerCore / 60.0);
            StressDetail = state.CoresTested == 0 && ran.TotalSeconds > CpuStress.SecondsPerCore + 5 ? state.CpuWhere
                : L.T($"Für alle Kerne braucht „Kern für Kern“ hier mindestens {minutes} Minuten.", $"“Core by core” needs at least {minutes} minutes here for all cores.");
        }
        else if (!userStop && open.Length > 0)
        {
            StressVerdict = L.T($"Keine Fehler, aber nicht geprüft: {open}", $"No errors, but not checked: {open}");
            StressVerdictTone = 2;
            StressDetail = L.T("Zu langsam für die gewählte Dauer. Bitte länger testen.", "Too slow for the chosen duration. Please test longer.");
        }
        else
        {
            // „stabil“ nur, wenn die gewählte Dauer durchlief; von Hand beendet (auch endlos) ist es nur „keine Fehler“
            StressVerdict = early ? L.T($"Keine Fehler in {Fmt.Duration(ran)} (vorzeitig beendet)", $"No errors in {Fmt.Duration(ran)} (stopped early)")
                : userStop ? L.T($"Keine Fehler in {Fmt.Duration(ran)}", $"No errors in {Fmt.Duration(ran)}")
                : L.T($"Stabil: keine Fehler in {Fmt.Duration(ran)}", $"Stable: no errors in {Fmt.Duration(ran)}");
            StressVerdictTone = userStop ? 0 : 1;
            if (open.Length > 0) StressDetail = L.T($"Noch nicht geprüft: {open}", $"Not checked yet: {open}");
        }
        // ein langer Test, der von selbst endet (Zeit um, Fehler, Schutz), meldet sich wie der Komplett-Test
        if (!userStop)
        {
            if (Settings.PlaySound) System.Media.SystemSounds.Asterisk.Play();
            StressFinished?.Invoke(StressVerdict);
        }
        _stressAbortReason = "";
        // endlos läuft bis zum Beenden: das ist kein Abbruch
        if (early) throw new OperationCanceledException();
    });

    /// <summary>Jede Sekunde (vom Sensortakt): Zähler, Restzeit, Schutzgrenzen, Abbruch bei Fehler.</summary>
    private void StressTick(SensorSnapshot s)
    {
        var st = _stress;
        if (st == null || BusyKind != "stress") return;
        var ran = _stressClock.Elapsed;
        StressElapsed = $"{(int)ran.TotalHours:00}:{ran.Minutes:00}:{ran.Seconds:00}";
        if (_stressLength == Timeout.InfiniteTimeSpan)
        {
            StressRemaining = L.T("läuft, bis du ihn beendest", "runs until you stop it");
            BusyProgress = 0;
        }
        else
        {
            var rest = _stressLength - ran;
            StressRemaining = rest > TimeSpan.Zero ? L.T("noch ", "") + rest.ToString(@"hh\:mm\:ss") + L.T("", " left") : "";
            BusyProgress = Math.Clamp(ran / _stressLength, 0, 1);
        }
        StressCpuErrors = st.CpuErrors;
        StressMemErrors = st.MemErrors;
        StressGpuErrors = st.GpuErrors;
        StressVramErrors = st.VramErrors;
        StressDiskErrors = st.DiskErrors;
        StressCpuRounds = StressCpu ? Fmt.N0(st.CpuRounds) : "–";
        StressMemRounds = StressMem ? Fmt.N0(st.MemRounds) : "–";
        StressGpuRounds = StressGpu ? Fmt.N0(st.GpuRounds) : "–";
        StressVramRounds = StressVram ? Fmt.N0(st.VramRounds) : "–";
        StressDiskRounds = StressDisk ? Fmt.Bytes(st.DiskBytes) : "–";
        StressCpuWhere = st.CpuWhere;
        if (st.Errors > 0)
        {
            StressVerdict = L.T($"Fehler gefunden ({st.Errors:N0})", $"Errors found ({st.Errors:N0})");
            StressVerdictTone = 3;
            StressDetail = st.FirstError ?? "";
            if (Settings.StressStopOnError) _stressCts?.Cancel();
        }
        // erst über der Grenze in ganzen Grad: Prozessoren regeln unter Last auf ihre Höchsttemperatur, Ryzen meldet 0,125-°C-Schritte (95,125 bei 95 °C)
        if (!double.IsNaN(s.CpuTemp) && Math.Floor(s.CpuTemp) > Settings.StressCpuTempLimit)
        {
            _stressAbortReason = L.T($"Prozessor erreichte {Math.Floor(s.CpuTemp):0} °C (Grenze {Settings.StressCpuTempLimit} °C).", $"Processor reached {Math.Floor(s.CpuTemp):0} °C (limit {Settings.StressCpuTempLimit} °C).")
                + L.T(" Viele Prozessoren regeln absichtlich bis 95–110 °C; die Grenze lässt sich in den Einstellungen anheben.",
                      " Many processors regulate up to 95–110 °C on purpose; the limit can be raised in the settings.");
            _stressCts?.Cancel();
        }
        if ((StressGpu || StressVram) && !double.IsNaN(s.GpuTemp) && Math.Floor(s.GpuTemp) > Settings.StressGpuTempLimit)
        {
            _stressAbortReason = L.T($"Grafikkarte erreichte {Math.Floor(s.GpuTemp):0} °C (Grenze {Settings.StressGpuTempLimit} °C).",
                                     $"Graphics card reached {Math.Floor(s.GpuTemp):0} °C (limit {Settings.StressGpuTempLimit} °C).");
            _stressCts?.Cancel();
        }
    }
}
