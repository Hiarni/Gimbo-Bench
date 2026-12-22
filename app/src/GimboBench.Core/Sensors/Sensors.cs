using System.Runtime.InteropServices;
using System.Text;

namespace GimboBench.Core.Sensors;

/// <summary>Ein Messpunkt aller Sensoren. NaN = nicht verfügbar.</summary>
public readonly record struct SensorSnapshot(
    DateTime Time,
    double CpuLoad,
    double CpuMhz,
    double RamUsedGb,
    double RamTotalGb,
    double GpuLoad,
    double GpuTemp,
    double GpuMhz,
    double GpuMemMhz,
    double GpuPower,
    double GpuFan,
    double VramUsedGb,
    double VramTotalGb)
{
    /// <summary>Last je logischem Prozessor in % (Reihenfolge wie Windows sie zählt), sonst null.</summary>
    public double[]? CoreLoad { get; init; }

    /// <summary>Takt je logischem Prozessor in MHz (aus der Leistung gegenüber dem Grundtakt), sonst null.</summary>
    public double[]? CoreMhz { get; init; }

    /// <summary>Prozessor-Temperatur in °C (nur mit eingerichtetem Sensor-Helfer), sonst NaN.</summary>
    public double CpuTemp { get; init; } = double.NaN;

    /// <summary>Leistungsaufnahme des Prozessors in W (nur mit Sensor-Helfer), sonst NaN.</summary>
    public double CpuPower { get; init; } = double.NaN;

    /// <summary>Kernspannung in V (nur mit Sensor-Helfer, nicht auf jedem Prozessor), sonst NaN.</summary>
    public double CpuVolt { get; init; } = double.NaN;

    /// <summary>Hotspot der Grafikkarte in °C (NVIDIA, AMD), sonst NaN.</summary>
    public double GpuHotspot { get; init; } = double.NaN;

    /// <summary>Temperatur des Grafikspeichers in °C (AMD, Intel Arc), sonst NaN.</summary>
    public double GpuMemTemp { get; init; } = double.NaN;
    /// <summary>Windows kennt die gewählte Karte unter ihrer Kennung nicht mehr: neu suchen.</summary>
    public bool GpuLost { get; init; }

    public static SensorSnapshot Empty => new(DateTime.Now, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
}

/// <summary>
/// Liest Last, Takt, Temperaturen und Leistung ohne eigenen Treiber: CPU über die Leistungsindikatoren und die
/// Energiemessung von Windows, die Grafikkarte über die Bibliothek ihres Treibers (NVIDIA NVML, AMD ADL, Intel IGCL),
/// alle anderen über die GPU-Indikatoren von Windows (Last und Grafikspeicher, keine Temperatur).
/// Läuft auf eigenem Takt, Werte kommen über <see cref="Updated"/> und stehen im Verlauf.
/// </summary>
public sealed class SensorHub : IDisposable
{
    public const int HistoryLength = 240;

    private readonly Timer _timer;
    private readonly Pdh _pdh = new();
    private IGpuSensors? _gpu;
    private string? _gpuLuid;
    private ulong _lastIdle, _lastTotal;
    private double _rawMhz = double.NaN;
    private double[]? _rawCore;
    private readonly object _gate = new();
    private readonly Queue<SensorSnapshot> _history = new();
    private readonly int _baseMhz;
    private readonly Dictionary<string, double> _nominal = [];

    public SensorHub(int baseMhz, TimeSpan interval)
    {
        _baseMhz = baseMhz;
        _pdh.Add("perf", @"\Processor Information(_Total)\% Processor Performance");
        _pdh.Add("coreUtil", @"\Processor Information(*)\% Processor Utility", wildcardSum: true);
        _pdh.Add("corePerf", @"\Processor Information(*)\% Processor Performance", wildcardSum: true);
        _pdh.Add("coreFreq", @"\Processor Information(*)\Processor Frequency", wildcardSum: true);
        _pdh.Add("coreFreqPct", @"\Processor Information(*)\% of Maximum Frequency", wildcardSum: true);
        _pdh.Add("gpu3d", @"\GPU Engine(*engtype_3D)\Utilization Percentage", wildcardSum: true);
        _pdh.Add("vram", @"\GPU Adapter Memory(*)\Dedicated Usage", wildcardSum: true, max: true);
        // Windows 11 misst die Prozessor-Leistung selbst (RAPL über die Energiemessung, in mW): ohne Adminrechte, für Intel, AMD und ARM
        _pdh.Add("energy", @"\Energy Meter(*)\Power", wildcardSum: true);
        _pdh.Collect();
        Sample();
        _timer = new Timer(_ => Tick(), null, interval, interval);
    }

    /// <summary>
    /// Live-Werte von der Karte, die auch getestet wird (nach Hersteller: NVIDIA über NVML, AMD über ADL, Intel über IGCL).
    /// Auslastung und Grafikspeicher kommen sonst aus Windows, ebenfalls nur von dieser Karte.
    /// </summary>
    /// <param name="vramBytes">eigener Grafikspeicher laut Windows, als Gesamtgröße, wenn der Hersteller sie nicht meldet</param>
    public void SelectGpu(string name, uint vendorId, long luid, long vramBytes = 0)
    {
        // Öffnen dauert bis zu einer halben Sekunde; bei schnellem Wechsel (A → B → C) darf ein langsamer Aufruf für B nicht C ersetzen
        int gen = Interlocked.Increment(ref _selectGen);
        IGpuSensors? next = vendorId switch
        {
            0x10DE => Nvml.TryOpen(name),
            0x1002 => Adl.TryOpen(name),
            0x8086 => Igcl.TryOpen(name, luid),
            _ => null, // andere (z. B. Qualcomm): Last und Grafikspeicher aus Windows
        };
        lock (_sampleGate)
        {
            if (_disposed || gen != _selectGen)
            {
                next?.Dispose(); // veraltet oder App beendet: sonst bliebe die Herstellerbibliothek geladen
                return;
            }
            var old = _gpu;
            _gpu = next;
            _gpuLuid = luid != 0 ? $"luid_0x{(uint)(luid >> 32):X8}_0x{(uint)luid:X8}" : null;
            _vramTotalGb = vramBytes > 0 ? vramBytes / 1073741824.0 : double.NaN;
            old?.Dispose();
        }
    }

    private double _vramTotalGb = double.NaN;
    private int _selectGen;

    /// <summary>Prozessor-Werte vom Sensor-Helfer (Temperatur, Leistung, Spannung); null = keine.</summary>
    public Func<LowLevel.CpuReading>? CpuSource { get; set; }

    public event Action<SensorSnapshot>? Updated;

    public SensorSnapshot[] History()
    {
        lock (_gate) return [.. _history];
    }

    private int _busy;

    private readonly object _sampleGate = new();
    private bool _disposed;

    private void Tick()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            SensorSnapshot s;
            // nie messen, während Dispose die Treiber (NVML, PDH) freigibt: das wäre ein Zugriff auf entladenen Code
            lock (_sampleGate)
            {
                if (_disposed) return;
                s = Sample();
            }
            lock (_gate)
            {
                _history.Enqueue(s);
                while (_history.Count > HistoryLength) _history.Dequeue();
            }
            Updated?.Invoke(s);
        }
        catch
        {
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    internal SensorSnapshot Sample()
    {
        double load = double.NaN;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong total = kernel + user; // Kernzeit enthält Leerlauf
            if (_lastTotal > 0 && total > _lastTotal) load = 100.0 * (1 - (idle - _lastIdle) / (double)(total - _lastTotal));
            _lastIdle = idle;
            _lastTotal = total;
        }
        _pdh.Collect();
        double perf = _pdh.Value("perf");
        LearnNominal(_nominal, _pdh.Instances("coreFreq"), _pdh.Instances("coreFreqPct"));
        double nominal = _nominal.Count > 0 ? _nominal.Values.Average() : _baseMhz;
        double rawMhz = double.IsNaN(perf) || nominal <= 0 ? double.NaN : nominal * perf / 100;
        double mhz = Plausible(rawMhz, _rawMhz);
        _rawMhz = rawMhz;
        var rawCore = nominal > 0 ? PerCore(_pdh.Instances("corePerf").ToDictionary(kv => kv.Key, kv => _nominal.GetValueOrDefault(kv.Key, nominal) * kv.Value / 100), v => v) : null;
        var prevCore = _rawCore;
        _rawCore = rawCore;

        var mem = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        double used = double.NaN, totalGb = double.NaN;
        if (GlobalMemoryStatusEx(ref mem))
        {
            totalGb = mem.TotalPhys / 1073741824.0;
            used = (mem.TotalPhys - mem.AvailPhys) / 1073741824.0;
        }

        double gLoad = _pdh.Value("gpu3d", _gpuLuid), gTemp = double.NaN, gMhz = double.NaN, gMem = double.NaN, gPow = double.NaN, gFan = double.NaN;
        // Windows führt jede Karte hier, auch im Leerlauf: fehlt nur diese, hat ein neuer Treiber ihr eine andere Kennung gegeben (oder sie ist abgesteckt)
        bool gpuLost = _gpuLuid != null && double.IsNaN(_pdh.Value("vram", _gpuLuid)) && !double.IsNaN(_pdh.Value("vram"));
        if (gpuLost) gLoad = double.NaN;
        double vUsed = _pdh.Value("vram", _gpuLuid) / 1073741824.0, vTotal = _vramTotalGb, hot = double.NaN, memTemp = double.NaN;
        if (_gpu is { } n)
        {
            var v = n.Read();
            hot = v.Hotspot;
            memTemp = v.MemTemp;
            if (!double.IsNaN(v.Load)) gLoad = v.Load; // sonst bleibt die Last von Windows
            gTemp = v.Temp;
            gMhz = v.Mhz;
            gMem = v.MemMhz;
            gPow = v.Power;
            gFan = v.Fan;
            if (!double.IsNaN(v.VramUsed)) vUsed = v.VramUsed;
            if (!double.IsNaN(v.VramTotal)) vTotal = v.VramTotal;
        }
        if (!double.IsNaN(gLoad)) gLoad = Math.Min(100, gLoad);
        var cpu = CpuSource?.Invoke() ?? LowLevel.CpuReading.Empty;
        var s = new SensorSnapshot(DateTime.Now, Math.Clamp(load, 0, 100), mhz, used, totalGb, gLoad, gTemp, gMhz, gMem, gPow, gFan, vUsed, vTotal)
        {
            CpuTemp = cpu.Temp,
            CpuPower = double.IsNaN(cpu.Power) ? PackagePower(_pdh.Instances("energy")) : cpu.Power,
            CpuVolt = cpu.Vcore,
            GpuHotspot = hot,
            GpuMemTemp = memTemp,
            GpuLost = gpuLost,
            CoreLoad = PerCore(_pdh.Instances("coreUtil"), v => Math.Clamp(v, 0, 100)),
            CoreMhz = rawCore?.Select((v, i) => Plausible(v, prevCore != null && i < prevCore.Length ? prevCore[i] : double.NaN)).ToArray(),
        };
        if (double.IsNaN(load)) s = s with { CpuLoad = double.NaN };
        return s;
    }

    /// <summary>Leistung aller Prozessor-Pakete aus der Energiemessung von Windows (Instanzen „RAPL_Package0_PKG“, in mW).</summary>
    // shortcut: nur Instanzen mit „_PKG“ (Intel, AMD); ARM-Geräte benennen ihre Messstellen anders und bleiben leer, bis ein Name belegt ist
    internal static double PackagePower(Dictionary<string, double> instances)
    {
        var pkg = instances.Where(kv => kv.Key.EndsWith("_pkg", StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Value).ToList();
        double w = pkg.Count > 0 ? pkg.Sum() / 1000 : double.NaN;
        return w is > 0 and < 1500 ? w : double.NaN;
    }

    /// <summary>
    /// Nenntakt je Kern, auf den sich „% Processor Performance“ bezieht: Sparkerne (Intel ab 12. Generation) haben einen niedrigeren als
    /// Leistungskerne und stünden mit dem gemeinsamen Grundtakt zu hoch da. Gemerkt wird der Wert bei voller Freigabe, gedrosselt ist er nur gerundet.
    /// </summary>
    internal static void LearnNominal(Dictionary<string, double> nominal, Dictionary<string, double> mhz, Dictionary<string, double> percent)
    {
        foreach (var (core, f) in mhz)
            if (f > 0 && percent.TryGetValue(core, out var p) && p > 0 && (p >= 100 || !nominal.ContainsKey(core))) nominal[core] = f * 100 / Math.Min(p, 100);
    }

    /// <summary>
    /// Ein Kern, der gerade aufwacht, meldet für eine Messung Unsinn wie 10,4 GHz. Bis 6,5 GHz gilt jeder Wert; darüber
    /// (Übertakter mit Trockeneis oder Stickstoff) nur, wenn schon die Messung davor ähnlich hoch war, denn echter Takt hält an.
    /// </summary>
    internal static double Plausible(double mhz, double previous) =>
        mhz is > 0 and < RunClocks.UsualMaxMhz ? mhz
        : mhz is >= RunClocks.UsualMaxMhz and < RunClocks.MaxPlausibleMhz && Math.Abs(mhz - previous) <= previous * 0.1 ? mhz
        : double.NaN;

    /// <summary>Instanzen „Gruppe,Nummer“ nach Gruppe und Nummer sortiert in ein Feld.</summary>
    private static double[]? PerCore(Dictionary<string, double> inst, Func<double, double> map)
    {
        if (inst.Count == 0) return null;
        static (int G, int N) Key(string n)
        {
            var p = n.Split(',');
            return p.Length == 2 && int.TryParse(p[0], out var g) && int.TryParse(p[1], out var i) ? (g, i) : (int.MaxValue, int.MaxValue);
        }
        return inst.Select(kv => (Key: Key(kv.Key), kv.Value)).Where(x => x.Key.G != int.MaxValue)
            .OrderBy(x => x.Key.G).ThenBy(x => x.Key.N).Select(x => map(x.Value)).ToArray();
    }

    public void Dispose()
    {
        _timer.Dispose();
        lock (_sampleGate)
        {
            if (_disposed) return;
            _disposed = true;
            _pdh.Dispose();
            _gpu?.Dispose();
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx m);
}

/// <summary>Windows-Leistungsindikatoren (PDH), englische Namen, damit es in jeder Sprache von Windows geht.</summary>
internal sealed class Pdh : IDisposable
{
    private nint _query;
    private readonly Dictionary<string, (nint Counter, bool Sum, bool Max)> _counters = [];

    public Pdh()
    {
        if (PdhOpenQuery(null, 0, out _query) != 0) _query = 0;
    }

    public void Add(string key, string path, bool wildcardSum = false, bool max = false)
    {
        if (_query == 0) return;
        if (PdhAddEnglishCounter(_query, path, 0, out var c) == 0) _counters[key] = (c, wildcardSum, max);
    }

    public void Collect()
    {
        if (_query != 0) PdhCollectQueryData(_query);
    }

    /// <param name="adapter">PDH-Kennung einer Karte („luid_0x…_0x…“): nur deren Wert; sonst der größte Adapter.</param>
    public unsafe double Value(string key, string? adapter = null)
    {
        if (!_counters.TryGetValue(key, out var c)) return double.NaN;
        if (!c.Sum)
        {
            return PdhGetFormattedCounterValue(c.Counter, 0x200 /* DOUBLE */, out _, out var v) == 0 && v.Status == 0 ? v.Value : double.NaN;
        }
        uint size = 0, count = 0;
        int r = PdhGetFormattedCounterArray(c.Counter, 0x200 | 0x8000 /* NOCAP100 */, ref size, ref count, 0);
        if (size == 0) return double.NaN;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(c.Counter, 0x200 | 0x8000, ref size, ref count, buf) != 0) return double.NaN;
            double sum = 0, best = 0;
            var items = (PdhItem*)buf;
            // GPU-Last: Summe je Adapter (über alle Prozesse), davon der größte Adapter
            var perAdapter = new Dictionary<string, double>();
            for (int i = 0; i < count; i++)
            {
                if (items[i].Value.Status != 0) continue;
                var name = Marshal.PtrToStringUni(items[i].Name) ?? "";
                var luid = name.Contains("luid_") ? name[name.IndexOf("luid_", StringComparison.Ordinal)..] : name;
                if (luid.Contains("_phys")) luid = luid[..luid.IndexOf("_phys", StringComparison.Ordinal)];
                perAdapter[luid] = perAdapter.GetValueOrDefault(luid) + items[i].Value.Value;
                sum += items[i].Value.Value;
            }
            // GPU-Engine-Einträge gibt es je Prozess: hat die gewählte Karte keinen, ruht sie (0 %), statt die Last einer anderen Karte zu zeigen
            if (adapter != null && perAdapter.Count > 0)
                return perAdapter.TryGetValue(adapter, out var mine) ? mine : c.Max ? double.NaN : 0;
            foreach (var v in perAdapter.Values) best = Math.Max(best, v);
            return c.Max || perAdapter.Count > 0 ? best : sum;
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    /// <summary>Werte je Instanz (z. B. je logischem Prozessor „0,5“), ohne Summen-Instanzen („_Total“).</summary>
    public unsafe Dictionary<string, double> Instances(string key)
    {
        var result = new Dictionary<string, double>();
        if (!_counters.TryGetValue(key, out var c)) return result;
        uint size = 0, count = 0;
        PdhGetFormattedCounterArray(c.Counter, 0x200 | 0x8000, ref size, ref count, 0);
        if (size == 0) return result;
        var buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(c.Counter, 0x200 | 0x8000, ref size, ref count, buf) != 0) return result;
            var items = (PdhItem*)buf;
            for (int i = 0; i < count; i++)
            {
                var name = Marshal.PtrToStringUni(items[i].Name) ?? "";
                if (items[i].Value.Status != 0 || name.Contains("_Total", StringComparison.Ordinal)) continue;
                result[name] = items[i].Value.Value;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
        return result;
    }

    public void Dispose()
    {
        if (_query != 0) PdhCloseQuery(_query);
        _query = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhValue
    {
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhItem
    {
        public nint Name;
        public PdhValue Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhOpenQuery(string? source, nint user, out nint query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhAddEnglishCounter(nint query, string path, nint user, out nint counter);

    [DllImport("pdh.dll")]
    private static extern int PdhCollectQueryData(nint query);

    [DllImport("pdh.dll")]
    private static extern int PdhGetFormattedCounterValue(nint counter, uint format, out uint type, out PdhValue value);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, ref uint count, nint items);

    [DllImport("pdh.dll")]
    private static extern int PdhCloseQuery(nint query);
}

/// <summary>Live-Werte einer Grafikkarte, gleich für jeden Hersteller. NaN = nicht verfügbar.</summary>
public readonly record struct GpuValues(double Load, double Temp, double Mhz, double MemMhz, double Power, double Fan, double VramUsed, double VramTotal, double Hotspot = double.NaN, double MemTemp = double.NaN);

/// <summary>Live-Sensoren einer Grafikkarte über die Schnittstelle ihres Herstellers.</summary>
public interface IGpuSensors : IDisposable
{
    GpuValues Read();
}

/// <summary>NVIDIA Management Library (liegt jedem NVIDIA-Treiber bei): Temperatur, Takt, Leistungsaufnahme, Lüfter.</summary>
public sealed class Nvml : IGpuSensors
{
    private readonly nint _lib;
    private readonly nint _dev;
    private readonly unsafe delegate* unmanaged<nint, int, uint*, int> _temp;
    private readonly unsafe delegate* unmanaged<nint, int, uint*, int> _clock;
    private readonly unsafe delegate* unmanaged<nint, uint*, int> _power;
    private readonly unsafe delegate* unmanaged<nint, uint*, int> _util;
    private readonly unsafe delegate* unmanaged<nint, uint*, int> _fan;
    private readonly unsafe delegate* unmanaged<nint, ulong*, int> _mem;
    private readonly unsafe delegate* unmanaged<int> _shutdown;

    public string Name { get; } = "";

    private unsafe Nvml(nint lib, string? want)
    {
        _lib = lib;
        var init = (delegate* unmanaged<int>)NativeLibrary.GetExport(lib, "nvmlInit_v2");
        if (init() != 0) throw new InvalidOperationException();
        _shutdown = (delegate* unmanaged<int>)NativeLibrary.GetExport(lib, "nvmlShutdown");
        var byIndex = (delegate* unmanaged<uint, nint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetHandleByIndex_v2");
        var count = (delegate* unmanaged<uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetCount_v2");
        var name = (delegate* unmanaged<nint, byte*, uint, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetName");
        uint n = 0;
        if (count(&n) != 0 || n == 0) throw Fail();
        var buf = stackalloc byte[96];
        // shortcut: zwei gleiche Karten sind über den Namen nicht zu unterscheiden, dann gilt die erste; Zuordnung über die PCI-Adresse, falls das je jemand meldet
        bool Match(string s) => want != null && s.Trim().Equals(want.Trim(), StringComparison.OrdinalIgnoreCase);
        for (uint i = 0; i < n; i++)
        {
            nint dev;
            if (byIndex(i, &dev) != 0) continue;
            buf[0] = 0;
            var devName = name(dev, buf, 96) == 0 ? Encoding.UTF8.GetString(buf, new ReadOnlySpan<byte>(buf, 96).IndexOf((byte)0)) : "";
            if (_dev != 0 && !Match(devName)) continue;
            _dev = dev;
            Name = devName;
            _first = i == 0 && n == 1; // NvAPI zählt die Karten womöglich anders: nur bei einer einzigen Karte passt deren erste sicher
            if (want == null || Match(devName)) break;
        }
        // mehrere Karten und die gesuchte ist nicht dabei: lieber keine Werte als die einer anderen Karte
        if (_dev == 0 || want != null && n > 1 && !Match(Name)) throw Fail();
        _temp = (delegate* unmanaged<nint, int, uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetTemperature");
        _clock = (delegate* unmanaged<nint, int, uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetClockInfo");
        _power = (delegate* unmanaged<nint, uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetPowerUsage");
        _util = (delegate* unmanaged<nint, uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetUtilizationRates");
        _fan = (delegate* unmanaged<nint, uint*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetFanSpeed");
        _mem = (delegate* unmanaged<nint, ulong*, int>)NativeLibrary.GetExport(lib, "nvmlDeviceGetMemoryInfo");
    }

    /// <summary>Nach erfolgreicher Anmeldung wieder abmelden, bevor die Bibliothek freigegeben wird (sonst kann NVML abstürzen).</summary>
    private unsafe InvalidOperationException Fail()
    {
        _shutdown();
        return new InvalidOperationException();
    }

    private readonly bool _first;

    /// <param name="name">Name der Karte wie in Windows; null = die erste NVIDIA-Karte.</param>
    public static Nvml? TryOpen(string? name = null)
    {
        foreach (var path in new[] { "nvml.dll", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvml.dll") })
        {
            // nur aus System32 bzw. dem festen NVIDIA-Ordner, nie aus dem aktuellen Ordner oder dem PATH
            if (!(Path.IsPathRooted(path) ? NativeLibrary.TryLoad(path, out var lib)
                                          : NativeLibrary.TryLoad(path, typeof(Nvml).Assembly, DllImportSearchPath.System32, out lib))) continue;
            try
            {
                return new Nvml(lib, name);
            }
            catch
            {
                NativeLibrary.Free(lib);
            }
        }
        return null;
    }

    public unsafe GpuValues Read()
    {
        uint t = 0, c = 0, m = 0, p = 0, f = 0;
        uint* u = stackalloc uint[2];
        ulong* mem = stackalloc ulong[3];
        double temp = _temp(_dev, 0, &t) == 0 ? t : double.NaN;
        double mhz = _clock(_dev, 0, &c) == 0 ? c : double.NaN;
        double memMhz = _clock(_dev, 2, &m) == 0 ? m : double.NaN;
        double power = _power(_dev, &p) == 0 ? p / 1000.0 : double.NaN;
        double load = _util(_dev, u) == 0 ? u[0] : double.NaN;
        double fan = _fan(_dev, &f) == 0 ? f : double.NaN;
        double used = double.NaN, total = double.NaN;
        if (_mem(_dev, mem) == 0)
        {
            total = mem[0] / 1073741824.0;
            used = mem[2] / 1073741824.0;
        }
        // shortcut: NVAPI liest den Hotspot immer von der ersten NVIDIA-Karte, daher nur für diese
        return new GpuValues(load, temp, mhz, memMhz, power, fan, used, total, _first ? NvApi.ReadHotspot() : double.NaN);
    }

    /// <summary>Feste Angaben der Grafikkarte für die Systeminfo; das vierte Feld sagt, ob die Zeile nur in der erweiterten Ansicht steht.</summary>
    public unsafe List<(string De, string En, string Value, bool Advanced)> Details()
    {
        var list = new List<(string, string, string, bool)>();
        void Add(string de, string en, string v, bool adv = false) => list.Add((de, en, v, adv));
        var buf = stackalloc byte[96];
        string Text() => Encoding.ASCII.GetString(buf, new ReadOnlySpan<byte>(buf, 96).IndexOf((byte)0) is var n and >= 0 ? n : 96);
        bool Get(string name, out nint f) => NativeLibrary.TryGetExport(_lib, name, out f);
        string Mhz(double v) => $"{Util.Fmt.N0(v)} MHz";
        uint a = 0, b = 0, c = 0, d = 0;

        // GDDR überträgt zweimal je gemeldetem Takt
        ulong* mem = stackalloc ulong[3];
        uint bus = 0, memMax = 0;
        if (Get("nvmlDeviceGetMemoryBusWidth", out var bw)) ((delegate* unmanaged<nint, uint*, int>)bw)(_dev, &bus);
        if (Get("nvmlDeviceGetMaxClockInfo", out var mc)) ((delegate* unmanaged<nint, int, uint*, int>)mc)(_dev, 2, &memMax);
        if (_mem(_dev, mem) == 0 && mem[0] > 0)
            Add("Grafikspeicher", "Video memory", Util.Fmt.Bytes(mem[0]) + (bus > 0 ? $" · {bus} Bit" : ""));
        if (memMax > 0)
        {
            double gbps = memMax * 2 / 1000.0;
            Add("Speichertakt", "Memory clock", Mhz(memMax) + Util.L.T($" · {gbps.ToString("0.0", Util.L.Culture)} Gbit/s je Pin", $" · {gbps.ToString("0.0", Util.L.Culture)} Gbps per pin"));
            if (bus > 0) Add("Speicherbandbreite", "Memory bandwidth", $"{Util.Fmt.N0(gbps * bus / 8)} GB/s");
        }

        // NvApi liest nur die erste Karte: bei mehreren Karten lieber keine Takte als die einer anderen
        var clocks = _first ? NvApi.ReadClocks() : null;
        if (clocks is { BaseMhz: > 0 }) Add("Basistakt", "Base clock", Mhz(clocks.BaseMhz));
        if (clocks is { BoostMhz: > 0 }) Add("Boost-Takt", "Boost clock", Mhz(clocks.BoostMhz) + Util.L.T(" (laut Karte, real meist höher)", " (as rated, usually higher in practice)"));
        if (mc != 0 && ((delegate* unmanaged<nint, int, uint*, int>)mc)(_dev, 0, &a) == 0 && a > 0)
            Add("Höchsttakt Grafik", "Max graphics clock", Mhz(a), true);
        if (_first && NvApi.ReadOffsets() is { } off)
            Add("Übertaktung (Versatz)", "Overclock (offset)", off.GpuMhz == 0 && off.MemMhz == 0
                ? Util.L.T("keine, Werkseinstellung", "none, stock settings")
                : Util.L.T($"Grafik {off.GpuMhz:+0;-0;0} MHz · Speicher {off.MemMhz:+0;-0;0} MHz", $"graphics {off.GpuMhz:+0;-0;0} MHz · memory {off.MemMhz:+0;-0;0} MHz"));

        // Shader, RT-Kerne, Tensor-Kerne und TMUs je SM hängen von der Architektur ab
        uint arch = 0;
        if (Get("nvmlDeviceGetArchitecture", out var ar)) ((delegate* unmanaged<nint, uint*, int>)ar)(_dev, &arch);
        var archName = arch switch { 2 => "Kepler", 3 => "Maxwell", 4 => "Pascal", 5 => "Volta", 6 => "Turing", 7 => "Ampere", 8 => "Ada Lovelace", 9 => "Hopper", 10 => "Blackwell", _ => "" };
        if (Get("nvmlDeviceGetNumGpuCores", out var nc) && ((delegate* unmanaged<nint, uint*, int>)nc)(_dev, &a) == 0 && a > 0)
        {
            int perSm = arch switch { 6 => 64, 3 or 4 or 7 or 8 or 10 => 128, _ => 0 };
            int sm = perSm > 0 && a % perSm == 0 ? (int)a / perSm : 0;
            Add("Shader (CUDA-Kerne)", "Shaders (CUDA cores)", Util.Fmt.N0(a) + (sm > 0 ? $" · {sm} SM" : ""));
            if (sm > 0)
            {
                // GTX 16xx und MX (auch Turing) haben weder RT- noch Tensor-Kerne
                if (arch >= 6 && (arch != 6 || Name.Contains("RTX", StringComparison.OrdinalIgnoreCase))) Add("RT-Kerne / Tensor-Kerne", "RT cores / Tensor cores", $"{sm} / {Util.Fmt.N0(sm * (arch == 6 ? 8 : 4))}");
                Add("Textureinheiten (TMU)", "Texture units (TMU)", Util.Fmt.N0(sm * (arch >= 6 ? 4 : 8)), true);
            }
        }
        if (archName.Length > 0) Add("Architektur", "Architecture", archName);
        int maj = 0, min = 0;
        if (Get("nvmlDeviceGetCudaComputeCapability", out var cc) && ((delegate* unmanaged<nint, int*, int*, int>)cc)(_dev, &maj, &min) == 0)
            Add("CUDA-Fähigkeit", "CUDA compute capability", $"{maj}.{min}", true);

        if (Get("nvmlDeviceGetEnforcedPowerLimit", out var pl) && ((delegate* unmanaged<nint, uint*, int>)pl)(_dev, &a) == 0)
            Add("Leistungsgrenze", "Power limit", $"{a / 1000} W");
        uint lo = 0, hi = 0;
        if (Get("nvmlDeviceGetPowerManagementDefaultLimit", out var dl) && ((delegate* unmanaged<nint, uint*, int>)dl)(_dev, &b) == 0
            && Get("nvmlDeviceGetPowerManagementLimitConstraints", out var lc) && ((delegate* unmanaged<nint, uint*, uint*, int>)lc)(_dev, &lo, &hi) == 0)
            Add("Leistungsgrenze (Standard / Bereich)", "Power limit (default / range)", $"{b / 1000} W / {lo / 1000}–{hi / 1000} W", true);
        if (Get("nvmlDeviceGetTemperatureThreshold", out var tt))
        {
            var f = (delegate* unmanaged<nint, int, uint*, int>)tt;
            uint gpuMax = 0, shutdown = 0;
            f(_dev, 3, &gpuMax);
            f(_dev, 0, &shutdown);
            if (gpuMax is > 40 and < 130 || shutdown is > 40 and < 130)
                Add("Temperaturgrenze", "Temperature limit", string.Join(" · ", new[]
                {
                    gpuMax is > 40 and < 130 ? Util.L.T($"drosselt ab {gpuMax} °C", $"throttles from {gpuMax} °C") : "",
                    shutdown is > 40 and < 130 ? Util.L.T($"Notabschaltung {shutdown} °C", $"emergency shutdown {shutdown} °C") : "",
                }.Where(x => x.Length > 0)), true);
        }

        if (Get("nvmlDeviceGetCurrPcieLinkGeneration", out var g1) && Get("nvmlDeviceGetMaxPcieLinkGeneration", out var g2)
            && Get("nvmlDeviceGetCurrPcieLinkWidth", out var w1) && Get("nvmlDeviceGetMaxPcieLinkWidth", out var w2)
            && ((delegate* unmanaged<nint, uint*, int>)g1)(_dev, &a) == 0 && ((delegate* unmanaged<nint, uint*, int>)g2)(_dev, &b) == 0
            && ((delegate* unmanaged<nint, uint*, int>)w1)(_dev, &c) == 0 && ((delegate* unmanaged<nint, uint*, int>)w2)(_dev, &d) == 0)
            Add("PCI Express", "PCI Express", Util.L.T($"{b}.0 x{d} (gerade {a}.0 x{c})", $"{b}.0 x{d} (now {a}.0 x{c})"));
        ulong* bar = stackalloc ulong[3];
        if (Get("nvmlDeviceGetBAR1MemoryInfo", out var b1) && ((delegate* unmanaged<nint, ulong*, int>)b1)(_dev, bar) == 0 && _mem(_dev, mem) == 0)
            Add("Resizable BAR", "Resizable BAR", bar[0] >= mem[0] / 2 ? Util.L.T("an", "on") : Util.L.T("aus", "off"));
        if (Get("nvmlSystemGetDriverVersion", out var drv) && ((delegate* unmanaged<byte*, uint, int>)drv)(buf, 96) == 0)
            Add("Treiber", "Driver", Text());
        if (Get("nvmlDeviceGetVbiosVersion", out var vb) && ((delegate* unmanaged<nint, byte*, uint, int>)vb)(_dev, buf, 96) == 0)
            Add("vBIOS", "vBIOS", Text(), true);
        if (Get("nvmlDeviceGetNumFans", out var nf) && ((delegate* unmanaged<nint, uint*, int>)nf)(_dev, &a) == 0 && a > 0)
            Add("Lüfter", "Fans", a.ToString(), true);
        return list;
    }

    public unsafe void Dispose()
    {
        try { _shutdown(); } catch { }
        NativeLibrary.Free(_lib);
    }
}
