using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace GimboBench.Core.Sensors;

/// <summary>
/// AMD-Radeon-Grafik über die ADL-Bibliothek des Treibers (atiadlxx.dll). Neuere Karten (Vega 20, RDNA) liefern alles
/// aus dem PMLog: Temperatur, Hotspot, Takt, Speichertakt, Last, Lüfter, Leistung. Ältere Karten (Overdrive 5/6)
/// Temperatur, Takt, Last, Lüfter und Leistung über die alten Abfragen. Strukturen nach den Headern des ADL-SDK
/// (GPUOpen display-library), Größen in <see cref="SizesOk"/> geprüft. Alle Aufrufe hinter einem Lock: ADL ist nicht threadsicher.
/// </summary>
public sealed unsafe class Adl : IGpuSensors
{
    private const int MaxSensors = 256;
    private const int SensorGfxClk = 1, SensorMemClk = 2, SensorTempEdge = 8, SensorTempMem = 9, SensorFanPercent = 15, SensorActivityGfx = 19,
        SensorAsicPower = 23, SensorTempHotspot = 27, SensorTempGfx = 28, SensorBoardPower = 73;

    private readonly nint _lib;
    private readonly nint _ctx;
    private readonly int _index;
    private readonly object _gate = new();
    private readonly delegate* unmanaged<nint, int, PmLogOutput*, int> _pmlog;
    private readonly delegate* unmanaged<nint, int, int, Temperature*, int> _od5Temp;
    private readonly delegate* unmanaged<nint, int, PmActivity*, int> _od5Activity;
    private readonly delegate* unmanaged<nint, int, int, FanSpeedValue*, int> _od5Fan;
    private readonly delegate* unmanaged<nint, int, int, int*, int> _od6Power;
    private readonly delegate* unmanaged<nint, int> _destroy;
    private double _load = double.NaN, _mhz = double.NaN;

    public string Name { get; } = "";

    [StructLayout(LayoutKind.Sequential)]
    internal struct AdapterInfo
    {
        public int Size, AdapterIndex;
        public fixed byte Udid[256];
        public int BusNumber, DeviceNumber, FunctionNumber, VendorId;
        public fixed byte AdapterName[256];
        public fixed byte DisplayName[256];
        public int Present, Exist;
        public fixed byte DriverPath[256];
        public fixed byte DriverPathExt[256];
        public fixed byte PnpString[256];
        public int OsDisplayIndex;
    }

    /// <summary>ADLPMLogDataOutput: Größe, dann 256 Paare (unterstützt, Wert), über die Sensor-Nummer angesprochen.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PmLogOutput
    {
        public int Size;
        public fixed int Sensors[MaxSensors * 2];
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Temperature
    {
        public int Size, Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PmActivity
    {
        public int Size, EngineClock, MemoryClock, Vddc, ActivityPercent, CurrentPerformanceLevel, CurrentBusSpeed, CurrentBusLanes, MaximumBusLanes, Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FanSpeedValue
    {
        public int Size, SpeedType, FanSpeed, Flags;
    }

    /// <summary>Größen laut ADL-SDK auf x64; stimmt eine nicht, wird ADL gar nicht erst angesprochen.</summary>
    internal static bool SizesOk => sizeof(AdapterInfo) == 1572 && sizeof(PmLogOutput) == 2052 && sizeof(Temperature) == 8
                                    && sizeof(PmActivity) == 40 && sizeof(FanSpeedValue) == 16;

    // ADL legt mit diesem Rückruf Speicher an (nur für Abfragen, die wir nicht nutzen); darf nie eine Ausnahme werfen
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Alloc(int size)
    {
        try { return size > 0 ? Marshal.AllocHGlobal(size) : 0; } catch { return 0; }
    }

    private Adl(nint lib, nint ctx, int index, string name)
    {
        _lib = lib;
        _ctx = ctx;
        _index = index;
        Name = name;
        _pmlog = (delegate* unmanaged<nint, int, PmLogOutput*, int>)Export("ADL2_New_QueryPMLogData_Get");
        _od5Temp = (delegate* unmanaged<nint, int, int, Temperature*, int>)Export("ADL2_Overdrive5_Temperature_Get");
        _od5Activity = (delegate* unmanaged<nint, int, PmActivity*, int>)Export("ADL2_Overdrive5_CurrentActivity_Get");
        _od5Fan = (delegate* unmanaged<nint, int, int, FanSpeedValue*, int>)Export("ADL2_Overdrive5_FanSpeed_Get");
        _od6Power = (delegate* unmanaged<nint, int, int, int*, int>)Export("ADL2_Overdrive6_CurrentPower_Get");
        _destroy = (delegate* unmanaged<nint, int>)Export("ADL2_Main_Control_Destroy");
    }

    private nint Export(string name) => NativeLibrary.TryGetExport(_lib, name, out var f) ? f : 0;

    /// <param name="name">Name der Karte wie in Windows; bei mehreren AMD-Karten die mit diesem Namen.</param>
    public static Adl? TryOpen(string name)
    {
        if (!SizesOk || !NativeLibrary.TryLoad("atiadlxx.dll", typeof(Adl).Assembly, DllImportSearchPath.System32, out var lib)) return null;
        nint ctx = 0;
        try
        {
            if (!NativeLibrary.TryGetExport(lib, "ADL2_Main_Control_Create", out var create)
                || !NativeLibrary.TryGetExport(lib, "ADL2_Adapter_NumberOfAdapters_Get", out var count)
                || !NativeLibrary.TryGetExport(lib, "ADL2_Adapter_AdapterInfo_Get", out var info)) throw new InvalidOperationException();
            if (((delegate* unmanaged<delegate* unmanaged[Stdcall]<int, nint>, int, nint*, int>)create)(&Alloc, 1, &ctx) != 0 || ctx == 0)
                throw new InvalidOperationException();
            int n = 0;
            if (((delegate* unmanaged<nint, int*, int>)count)(ctx, &n) != 0 || n is <= 0 or > 256) throw new InvalidOperationException();
            var list = new AdapterInfo[n];
            fixed (AdapterInfo* p = list)
                if (((delegate* unmanaged<nint, AdapterInfo*, int, int>)info)(ctx, p, n * sizeof(AdapterInfo)) != 0) throw new InvalidOperationException();

            // jede Karte steht mehrfach drin (je Ausgang); eine Karte = eine PCI-Adresse. ADL meldet die Hersteller-Kennung dezimal (1002).
            var cards = new List<(int Index, string Name)>();
            var seen = new HashSet<(int, int, int)>();
            foreach (var a in list)
            {
                var udid = Text(a.Udid);
                bool amd = a.VendorId is 1002 or 0x1002 || udid.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase);
                if (!amd || a.BusNumber < 0 || !seen.Add((a.BusNumber, a.DeviceNumber, a.FunctionNumber))) continue;
                cards.Add((a.AdapterIndex, Text(a.AdapterName)));
            }
            // shortcut: zwei gleiche AMD-Karten sind über den Namen nicht zu unterscheiden, dann gilt die erste; PCI-Zuordnung über D3DKMT, falls je gemeldet
            var pick = cards.FirstOrDefault(c => c.Name.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (pick.Name == null && cards.Count == 1) pick = cards[0];
            if (pick.Name == null) throw new InvalidOperationException();
            return new Adl(lib, ctx, pick.Index, pick.Name.Trim());
        }
        catch
        {
            if (ctx != 0 && NativeLibrary.TryGetExport(lib, "ADL2_Main_Control_Destroy", out var d)) ((delegate* unmanaged<nint, int>)d)(ctx);
            NativeLibrary.Free(lib);
            return null;
        }
    }

    private static string Text(byte* p)
    {
        var span = new ReadOnlySpan<byte>(p, 256);
        int end = span.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end >= 0 ? span[..end] : span);
    }

    public GpuValues Read()
    {
        lock (_gate)
        {
            double temp = double.NaN, hot = double.NaN, memTemp = double.NaN, mhz = double.NaN, mem = double.NaN, load = double.NaN, fan = double.NaN, power = double.NaN;
            var log = new PmLogOutput();
            bool pmlog = _pmlog != null && _pmlog(_ctx, _index, &log) == 0;
            if (pmlog)
            {
                var l = &log;
                temp = S(l, SensorTempEdge);
                if (double.IsNaN(temp)) temp = S(l, SensorTempGfx); // Prozessor-Grafik (APU) hat keinen Edge-Sensor
                hot = S(l, SensorTempHotspot);
                memTemp = S(l, SensorTempMem);
                mhz = S(l, SensorGfxClk);
                mem = S(l, SensorMemClk);
                load = S(l, SensorActivityGfx);
                fan = S(l, SensorFanPercent);
                power = S(l, SensorBoardPower); // ab RX 7000 die ganze Karte, sonst nur der Chip
                if (double.IsNaN(power)) power = S(l, SensorAsicPower);
            }
            // ältere Karten können „in Ordnung“ ohne einen einzigen Wert melden: dann der alte Weg
            if (!pmlog || double.IsNaN(temp) && double.IsNaN(mhz))
            {
                // ältere Karten (Polaris, Vega 10 und davor)
                var t = new Temperature { Size = sizeof(Temperature) };
                if (_od5Temp != null && _od5Temp(_ctx, _index, 0, &t) == 0) temp = t.Value / 1000.0;
                var a = new PmActivity { Size = sizeof(PmActivity) };
                if (_od5Activity != null && _od5Activity(_ctx, _index, &a) == 0)
                {
                    if (a.EngineClock > 0) mhz = a.EngineClock / 100.0; // in 10 kHz
                    if (a.MemoryClock > 0) mem = a.MemoryClock / 100.0;
                    load = a.ActivityPercent;
                }
                var f = new FanSpeedValue { Size = sizeof(FanSpeedValue), SpeedType = 1 }; // 1 = Prozent
                if (_od5Fan != null && _od5Fan(_ctx, _index, 0, &f) == 0) fan = f.FanSpeed;
                int p = 0;
                if (_od6Power != null && _od6Power(_ctx, _index, 0, &p) == 0) power = p / 256.0; // Watt mit 8 Nachkommabits
            }
            // RX 7000 meldet Momentwerte, Last und Takt springen: über zwei Messungen glätten
            _load = Smooth(_load, Range(load, 0, 100.5));
            _mhz = Smooth(_mhz, Range(mhz, 1, 10000));
            return new GpuValues(Math.Min(100, _load), Range(temp, 1, 150), _mhz, Range(mem, 1, 20000), Range(power, 0.1, 1500),
                Range(fan, 0, 100.5), double.NaN, double.NaN, Range(hot, 1, 150), Range(memTemp, 1, 150));
        }
    }

    private static double S(PmLogOutput* l, int id) => l->Sensors[id * 2] != 0 ? l->Sensors[id * 2 + 1] : double.NaN;

    private static double Smooth(double old, double now) => double.IsNaN(now) ? double.NaN : double.IsNaN(old) ? now : (old + now) / 2;

    /// <summary>Wert nur im glaubwürdigen Bereich, sonst NaN (Treiber melden für fehlende Sensoren teils 0 oder Unsinn).</summary>
    internal static double Range(double v, double min, double max) => v >= min && v <= max ? v : double.NaN;

    public void Dispose()
    {
        lock (_gate)
        {
            if (_destroy != null) _destroy(_ctx);
            NativeLibrary.Free(_lib);
        }
    }
}
