using System.Runtime.InteropServices;

namespace GimboBench.Core.Sensors;

/// <summary>
/// Ergänzt NVML um Angaben, die nur die NVIDIA-Schnittstelle NVAPI kennt (liegt jedem Treiber bei, ohne Adminrechte):
/// Basis- und Boost-Takt der Karte und den eingestellten Übertaktungs-Versatz (P0) für Grafik und Speicher. Nur lesend.
/// </summary>
public static unsafe class NvApi
{
    public sealed record Clocks(int BaseMhz, int BoostMhz, int MemMhz);

    public sealed record Offsets(int GpuMhz, int MemMhz, bool Editable);

    private static nint _qi;
    private static nint _gpu;
    private static bool _tried;

    private static readonly object Gate = new();

    private static bool Init()
    {
        lock (Gate) return InitOnce();
    }

    private static bool InitOnce()
    {
        if (_tried) return _gpu != 0;
        _tried = true;
        try
        {
            if (!NativeLibrary.TryLoad("nvapi64.dll", typeof(NvApi).Assembly, DllImportSearchPath.System32, out var lib)) return false;
            _qi = NativeLibrary.GetExport(lib, "nvapi_QueryInterface");
            var qi = (delegate* unmanaged<uint, nint>)_qi;
            var init = qi(0x0150E828);
            var enumGpus = qi(0xE5AC921F);
            if (init == 0 || enumGpus == 0 || ((delegate* unmanaged<int>)init)() != 0) return false;
            var handles = stackalloc nint[64];
            uint n = 0;
            // nur bei genau einer NVIDIA-Karte: ihre Reihenfolge muss nicht der von NVML entsprechen, Werte einer anderen Karte wären falsch
            if (((delegate* unmanaged<nint*, uint*, int>)enumGpus)(handles, &n) != 0 || n != 1) return false;
            _gpu = handles[0];
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static nint Fn(uint id) => _qi == 0 ? 0 : ((delegate* unmanaged<uint, nint>)_qi)(id);

    /// <summary>Basis-, Boost- und Speichertakt laut Karte (inklusive Werksübertaktung), sonst null.</summary>
    public static Clocks? ReadClocks()
    {
        if (!Init()) return null;
        var f = Fn(0xDCB616C3); // NvAPI_GPU_GetAllClockFrequencies
        if (f == 0) return null;
        int Get(uint type, int domain)
        {
            var b = stackalloc uint[66];
            for (int i = 0; i < 66; i++) b[i] = 0;
            b[0] = 264 | (3u << 16);
            b[1] = type;
            if (((delegate* unmanaged<nint, uint*, int>)f)(_gpu, b) != 0) return 0;
            return (b[2 + domain * 2] & 1) != 0 ? (int)(b[3 + domain * 2] / 1000) : 0;
        }
        int bas = Get(1, 0), boost = Get(2, 0), mem = Get(1, 4);
        return bas > 0 || boost > 0 ? new Clocks(bas, boost, mem) : null;
    }

    private static nint _thermal;
    private static uint _thermalMask;

    /// <summary>
    /// Hotspot (heißeste Stelle des Grafikchips) in °C über NvAPI_GPU_ThermalGetSensors, sonst NaN.
    /// Aufbau V2 (168 Byte): Version, Maske, 8 reserviert, 32 Werte in 1/256 °C; Wert 1 ist der Hotspot (geprüft auf RTX 4070 SUPER).
    /// </summary>
    public static double ReadHotspot()
    {
        if (!Init()) return double.NaN;
        var b = stackalloc uint[42];
        if (_thermal == 0)
        {
            _thermal = Fn(0x65FE3AAD);
            if (_thermal == 0) return double.NaN;
            // höchste gültige Maske suchen: jedes Bit einzeln, bis der Treiber ablehnt
            int bits = 0;
            for (; bits < 32; bits++)
            {
                new Span<uint>(b, 42).Clear();
                b[0] = 168 | (2u << 16);
                b[1] = 1u << bits;
                if (((delegate* unmanaged<nint, uint*, int>)_thermal)(_gpu, b) != 0) break;
            }
            _thermalMask = bits >= 32 ? uint.MaxValue : (1u << bits) - 1;
        }
        if (_thermalMask < 3) return double.NaN;
        new Span<uint>(b, 42).Clear();
        b[0] = 168 | (2u << 16);
        b[1] = _thermalMask;
        if (((delegate* unmanaged<nint, uint*, int>)_thermal)(_gpu, b) != 0) return double.NaN;
        double core = ((int*)b)[10] / 256.0, hot = ((int*)b)[11] / 256.0;
        return hot is > 10 and < 130 && hot >= core - 1 ? hot : double.NaN;
    }

    /// <summary>Übertaktungs-Versatz im Leistungszustand P0 (MHz), sonst null.</summary>
    public static Offsets? ReadOffsets()
    {
        if (!Init()) return null;
        var f = Fn(0x6FF81213); // NvAPI_GPU_GetPstates20
        if (f == 0) return null;
        // NV_GPU_PERF_PSTATES20_INFO_V1: Kopf 20 Byte, 16 Zustände zu 456 Byte, je Takt-Eintrag 44 Byte
        var buf = new byte[0x1C94];
        fixed (byte* b = buf)
        {
            *(uint*)b = 0x1C94 | (1u << 16);
            if (((delegate* unmanaged<nint, byte*, int>)f)(_gpu, b) != 0) return null;
            uint states = *(uint*)(b + 8), clocks = *(uint*)(b + 12);
            bool editable = (*(uint*)(b + 4) & 1) != 0;
            for (int p = 0; p < Math.Min(16, (int)states); p++)
            {
                byte* e = b + 20 + p * 456;
                if (*(uint*)e != 0) continue; // nur P0
                int gpu = 0, mem = 0;
                for (int c = 0; c < Math.Min(8, (int)clocks); c++)
                {
                    byte* ce = e + 8 + c * 44;
                    int delta = *(int*)(ce + 12) / 1000;
                    switch (*(uint*)ce)
                    {
                        case 0: gpu = delta; break;
                        case 4: mem = delta; break;
                    }
                }
                return new Offsets(gpu, mem, editable);
            }
        }
        return null;
    }
}
