using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace GimboBench.Gpu;

/// <param name="Luid">Kennung von Windows, gilt nur bis zum nächsten Neustart (für die Sensoren zur Laufzeit).</param>
/// <param name="Key">Bleibt über Neustarts gleich: Hersteller, Gerät, Untersystem, Revision und bei gleichen Karten die Nummer.</param>
/// <param name="Rank">Platz in der Hochleistungs-Rangfolge von Windows (0 = stärkste); int.MaxValue, wenn Windows sie nicht kennt.</param>
public sealed record GpuAdapter(int Index, string Name, long VramBytes, uint VendorId, bool Software, long Luid = 0, string Key = "", int Rank = int.MaxValue)
;

/// <summary>Direct3D-11-Gerät mit BGRA-Unterstützung, damit Direct2D die Anzeige ins Bild zeichnen kann.</summary>
public static class GpuDevice
{
    public static List<GpuAdapter> Adapters()
    {
        var list = new List<GpuAdapter>();
        using var f = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint i = 0; f.EnumAdapters1(i, out var a).Success; i++)
        {
            using (a)
            {
                var d = a.Description1;
                bool sw = (d.Flags & AdapterFlags.Software) != 0;
                var id = $"{d.VendorId:X4}:{d.DeviceId:X4}:{d.SubsystemId:X8}:{d.Revision:X2}";
                list.Add(new GpuAdapter((int)i, d.Description.Trim(), (long)(ulong)(nuint)d.DedicatedVideoMemory, d.VendorId, sw,
                                        (long)d.Luid.HighPart << 32 | d.Luid.LowPart, $"{id}#{list.Count(x => x.Key.StartsWith(id + "#"))}"));
            }
        }
        // Rangfolge „Hochleistung“ von Windows: AMD-APUs melden den im BIOS reservierten Speicher (UMA, bis 16 GB) als eigenen Grafikspeicher
        // und gewannen sonst gegen die Grafikkarte daneben
        try
        {
            using var f6 = f.QueryInterfaceOrNull<IDXGIFactory6>();
            for (uint r = 0; f6 != null && f6.EnumAdapterByGpuPreference(r, GpuPreference.HighPerformance, out IDXGIAdapter1? a).Success; r++)
            {
                using (a)
                {
                    var l = a!.Description1.Luid;
                    long luid = (long)l.HighPart << 32 | l.LowPart;
                    int i = list.FindIndex(x => x.Luid == luid);
                    if (i >= 0 && list[i].Rank == int.MaxValue) list[i] = list[i] with { Rank = (int)r };
                }
            }
        }
        catch
        {
            // vor Windows 10 1803 gibt es die Rangfolge nicht: dann zählt der Grafikspeicher
        }
        return list;
    }

    /// <summary>Namen der echten Karten, stärkste zuerst (für die Reihenfolge in den Systemangaben).</summary>
    public static IReadOnlyList<string> NamesByRank() =>
        [.. Adapters().Where(a => !a.Software).OrderBy(a => a.Rank).ThenByDescending(a => a.VramBytes).Select(a => a.Name)];

    /// <summary>Als stärkste gilt die erste in der Hochleistungs-Rangfolge von Windows, ohne sie die mit dem meisten eigenen Grafikspeicher.</summary>
    public static int Best(List<GpuAdapter> list) =>
        list.Where(a => !a.Software).OrderBy(a => a.Rank).ThenByDescending(a => a.VramBytes).Select(a => a.Index).DefaultIfEmpty(0).First();

    public static (ID3D11Device Device, ID3D11DeviceContext Context, IDXGIAdapter1 Adapter, IDXGIFactory2 Factory) Create(int adapterIndex)
    {
        var factory = DXGI.CreateDXGIFactory1<IDXGIFactory2>();
        IDXGIAdapter1? adapter = null;
        try
        {
            var list = Adapters();
            if (adapterIndex < 0 || adapterIndex >= list.Count) adapterIndex = Best(list);
            // Windows-Ersatzgrafik (VM, kein Treiber) rechnet auf dem Prozessor: ein „Grafikwert“ davon wäre falsch
            if (adapterIndex >= list.Count || list[adapterIndex].Software)
                throw new InvalidOperationException(Core.Util.L.T("Keine Grafikkarte mit Treiber gefunden (nur die Windows-Ersatzgrafik).",
                                                                  "No graphics card with a driver found (only the Windows fallback renderer)."));
            factory.EnumAdapters1((uint)adapterIndex, out adapter).CheckError();
            FeatureLevel[] levels = [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0];
            D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport, levels, out ID3D11Device device, out ID3D11DeviceContext context).CheckError();
            return (device, context, adapter, factory);
        }
        catch
        {
            // keine Hardware-Grafik (VM, Remotedesktop): nichts liegen lassen
            adapter?.Dispose();
            factory.Dispose();
            throw;
        }
    }
}

/// <summary>Übersetzt beim ersten Gebrauch, danach aus %LOCALAPPDATA%\Gimbo Bench\shader (lädt in Millisekunden).</summary>
public static class Shaders
{
    private static readonly string CacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gimbo Bench", "shader");

    public static string Source(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Shaders." + name + ".hlsl")
                      ?? throw new FileNotFoundException("Shader fehlt: " + name);
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    }

    public static ReadOnlyMemory<byte> Compile(string name, string entry, string profile, params (string Name, string Value)[] defines)
    {
        var src = Source(name);
        var keyText = src + "|" + entry + "|" + profile + "|" + string.Join(",", defines.Select(d => d.Name + "=" + d.Value));
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyText)))[..24];
        var file = Path.Combine(CacheDir, $"{name}-{entry}-{key}.cso");
        try
        {
            // nur unbeschädigte Dateien: am Ende steht die SHA-256 des Codes (eine halbe oder verfälschte Datei wird neu übersetzt)
            if (File.Exists(file) && File.ReadAllBytes(file) is { Length: > 64 } b && SHA256.HashData(b.AsSpan(0, b.Length - 32)).AsSpan().SequenceEqual(b.AsSpan(b.Length - 32)))
                return b.AsMemory(0, b.Length - 32);
        }
        catch
        {
        }
        var macros = defines.Select(d => new ShaderMacro(d.Name, d.Value)).ToArray();
        ReadOnlyMemory<byte> code;
        try
        {
            code = Compiler.Compile(src, macros, entry, name + ".hlsl", profile, ShaderFlags.OptimizationLevel3);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Shader {name}/{entry}: {ex.Message}", ex);
        }
        try
        {
            Directory.CreateDirectory(CacheDir);
            File.WriteAllBytes(file, [.. code.Span, .. SHA256.HashData(code.Span)]);
        }
        catch
        {
        }
        return code;
    }
}
