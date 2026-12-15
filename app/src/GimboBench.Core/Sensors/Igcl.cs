using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GimboBench.Core.Sensors;

/// <summary>
/// Intel-Grafik (Arc und integriert) über die Intel Graphics Control Library des Treibers (ControlLib.dll).
/// Die Strukturen stehen als Byte-Puffer mit den Stellen aus igcl_api.h (x64): so kann keine falsch nachgebaute Struktur
/// Werte vertauschen. Watt und Last ergeben sich aus Zählern (Energie, Arbeitszeit) zwischen zwei Abfragen.
/// </summary>
public sealed unsafe class Igcl : IGpuSensors
{
    // ctl_init_args_t 36 Byte, ctl_device_adapter_properties_t 320 Byte, ctl_power_telemetry_t 1024 Byte
    private const int InitSize = 36, PropsSize = 320, TelemetrySize = 1024;
    // Stellen in ctl_power_telemetry_t; jeder Eintrag (ctl_oc_telemetry_item_t) ist 24 Byte: bool @0, Einheit @4, Typ @8, Wert @16
    private const int TimeStamp = 8, GpuEnergy = 32, GpuClock = 80, GpuTemp = 104, GlobalActivity = 128, VramClock = 256, VramTemp = 352, CardEnergy = 384, Fan0 = 688;
    private const int UnitPercent = 11;

    private readonly nint _lib;
    private readonly nint _api;
    private readonly nint _device;
    private readonly object _gate = new();
    private readonly delegate* unmanaged<nint, byte*, int> _telemetry;
    private readonly delegate* unmanaged<nint, int> _close;
    private double _lastTs = double.NaN, _lastGpuEnergy = double.NaN, _lastCardEnergy = double.NaN, _lastBusy = double.NaN;
    private GpuValues _last = new(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

    public string Name { get; }

    private Igcl(nint lib, nint api, nint device, string name, nint telemetry)
    {
        _lib = lib;
        _api = api;
        _device = device;
        Name = name;
        _telemetry = (delegate* unmanaged<nint, byte*, int>)telemetry;
        _close = NativeLibrary.TryGetExport(lib, "ctlClose", out var c) ? (delegate* unmanaged<nint, int>)c : null;
    }

    /// <param name="name">Name der Karte wie in Windows.</param>
    /// <param name="luid">LUID des Adapters aus DXGI (eindeutig, auch bei zwei gleichen Karten); 0 = nur über den Namen.</param>
    public static Igcl? TryOpen(string name, long luid)
    {
        if (!NativeLibrary.TryLoad("ControlLib.dll", typeof(Igcl).Assembly, DllImportSearchPath.System32, out var lib)) return null;
        nint api = 0;
        try
        {
            if (!NativeLibrary.TryGetExport(lib, "ctlInit", out var init)
                || !NativeLibrary.TryGetExport(lib, "ctlEnumerateDevices", out var enumerate)
                || !NativeLibrary.TryGetExport(lib, "ctlGetDeviceProperties", out var props)) throw new InvalidOperationException();
            // V2 hat dieselbe Struktur; ältere Treiber haben nur V1
            if (!NativeLibrary.TryGetExport(lib, "ctlPowerTelemetryGetV2", out var telemetry)
                && !NativeLibrary.TryGetExport(lib, "ctlPowerTelemetryGet", out telemetry)) throw new InvalidOperationException();

            byte* args = stackalloc byte[InitSize];
            new Span<byte>(args, InitSize).Clear();
            *(uint*)args = InitSize;
            *(uint*)(args + 8) = 0x00010001; // AppVersion 1.1
            *(uint*)(args + 12) = 1;         // CTL_INIT_FLAG_USE_LEVEL_ZERO: für Telemetrie nötig
            if (((delegate* unmanaged<byte*, nint*, int>)init)(args, &api) != 0 || api == 0) throw new InvalidOperationException();

            uint count = 0;
            if (((delegate* unmanaged<nint, uint*, nint*, int>)enumerate)(api, &count, null) != 0 || count is 0 or > 64) throw new InvalidOperationException();
            var handles = new nint[count];
            fixed (nint* h = handles)
                if (((delegate* unmanaged<nint, uint*, nint*, int>)enumerate)(api, &count, h) != 0) throw new InvalidOperationException();

            var cards = new List<(nint Handle, string Name, long Luid)>();
            byte* p = stackalloc byte[PropsSize];
            foreach (var h in handles.Take((int)Math.Min(count, (uint)handles.Length)))
            {
                long devLuid = 0;
                new Span<byte>(p, PropsSize).Clear();
                *(uint*)p = PropsSize;
                p[4] = 2;                        // Version 2
                *(long**)(p + 8) = &devLuid;     // pDeviceID: hier schreibt der Treiber die LUID hinein
                *(uint*)(p + 16) = 8;            // device_id_size
                if (((delegate* unmanaged<nint, byte*, int>)props)(h, p) != 0 || *(int*)(p + 20) != 1) continue; // 1 = Grafik
                var span = new ReadOnlySpan<byte>(p + 88, 100);
                int end = span.IndexOf((byte)0);
                cards.Add((h, Encoding.Latin1.GetString(end >= 0 ? span[..end] : span).Trim(), devLuid));
            }
            var pick = cards.FirstOrDefault(c => luid != 0 && c.Luid == luid);
            if (pick.Handle == 0) pick = cards.FirstOrDefault(c => c.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (pick.Handle == 0 && cards.Count == 1) pick = cards[0];
            if (pick.Handle == 0) throw new InvalidOperationException();
            return new Igcl(lib, api, pick.Handle, pick.Name, telemetry);
        }
        catch
        {
            if (api != 0 && NativeLibrary.TryGetExport(lib, "ctlClose", out var c)) ((delegate* unmanaged<nint, int>)c)(api);
            NativeLibrary.Free(lib);
            return null;
        }
    }

    /// <summary>Ein Telemetrie-Eintrag: nur wenn unterstützt, Wert je nach Datentyp; mV und mW in V und W.</summary>
    internal static double Item(byte* t, int offset, out int units)
    {
        units = *(int*)(t + offset + 4);
        if (t[offset] == 0) return double.NaN;
        byte* v = t + offset + 16;
        double value = *(int*)(t + offset + 8) switch
        {
            0 => *(sbyte*)v, 1 => *v, 2 => *(short*)v, 3 => *(ushort*)v, 4 => *(int*)v, 5 => *(uint*)v,
            6 => *(long*)v, 7 => *(ulong*)v, 8 => *(float*)v, 9 => *(double*)v,
            _ => double.NaN,
        };
        return units is 10 or 13 ? value / 1000 : value;
    }

    private static double Item(byte* t, int offset) => Item(t, offset, out _);

    public GpuValues Read()
    {
        lock (_gate)
        {
            byte* t = stackalloc byte[TelemetrySize];
            new Span<byte>(t, TelemetrySize).Clear();
            *(uint*)t = TelemetrySize;
            t[4] = 1; // Version 1: auch die neueren Felder
            if (_telemetry(_device, t) != 0)
            {
                // Karte nicht erreichbar (Treiber-Neustart, Gerät weg): keine Werte statt für immer der letzten, sonst sähe der
                // Stresstest eine eingefrorene Temperatur und seine Temperaturgrenze griffe nie
                _lastTs = double.NaN;
                return _last = new GpuValues(double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            }

            double ts = Item(t, TimeStamp);
            if (double.IsNaN(ts)) ts = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            // unter 50 ms seit der letzten Abfrage liefert der Treiber denselben Stand: dann der alte Wert
            if (ts > _lastTs && ts - _lastTs <= 0.05) return _last; // springt die Uhr zurück, gilt der neue Stand (dann ohne Raten)
            double dt = ts - _lastTs; // NaN beim ersten Mal: dann noch keine Raten
            // Zähler: Energie in J, Arbeitszeit in s; ein Rücksprung (Zähler neu gestartet) gibt keinen Wert
            double Rate(double now, double before) => dt > 0 && now >= before ? (now - before) / dt : double.NaN;
            double gpuE = Item(t, GpuEnergy), cardE = Item(t, CardEnergy), busy = Item(t, GlobalActivity);
            double power = Rate(cardE, _lastCardEnergy); // ganze Karte, sonst nur der Chip
            if (!(power > 0)) power = Rate(gpuE, _lastGpuEnergy); // auch bei 0: manche Treiber melden den Kartenzähler, zählen aber nicht
            double load = Rate(busy, _lastBusy) * 100;
            (_lastTs, _lastGpuEnergy, _lastCardEnergy, _lastBusy) = (ts, gpuE, cardE, busy);

            double fan = Item(t, Fan0, out int fanUnits);
            _last = new GpuValues(
                Math.Min(100, Adl.Range(load, 0, 101)),
                Adl.Range(Item(t, GpuTemp), 1, 150),
                Adl.Range(Item(t, GpuClock), 1, 10000),
                Adl.Range(Item(t, VramClock), 1, 30000),
                Adl.Range(power, 0.1, 1500),
                fanUnits == UnitPercent ? Adl.Range(fan, 0, 100.5) : double.NaN,
                double.NaN, double.NaN, double.NaN, Adl.Range(Item(t, VramTemp), 1, 150));
            return _last;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_close != null) _close(_api);
            NativeLibrary.Free(_lib);
        }
    }
}
