using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using GimboBench.Core.Util;

namespace GimboBench.Core.SystemInfo;

/// <summary>
/// Tiefe Prozessor-Angaben ohne Treiber: CPUID (Kennung, Befehlssätze, Caches mit Assoziativität)
/// und die Kern-Aufteilung von Windows (CPU-Sets: Kerne, Cache-Gruppen/CCDs, P- und E-Kerne, bevorzugte Kerne).
/// </summary>
public static class CpuDetails
{
    public sealed record Cache(int Level, string Kind, long Bytes, int Ways, int Line, int Instances);

    public sealed record LogicalCpu(int Index, int Core, int Llc, int Efficiency, int Scheduling);

    private static (uint A, uint B, uint C, uint D) Id(uint leaf, uint sub = 0)
    {
        if (!X86Base.IsSupported) return default;
        var (a, b, c, d) = X86Base.CpuId((int)leaf, (int)sub);
        return ((uint)a, (uint)b, (uint)c, (uint)d);
    }

    private static bool Bit(uint v, int bit) => ((v >> bit) & 1) != 0;

    public static bool IsAmd => Vendor() == "AuthenticAMD";

    public static bool IsIntel => Vendor() == "GenuineIntel";

    /// <summary>Name des Prozessors laut CPUID (Leaf 0x80000002–4), z. B. „AMD Ryzen 7 5700X 8-Core Processor“.</summary>
    public static string Name()
    {
        if (Id(0x80000000).A < 0x80000004) return "";
        var bytes = new byte[48];
        for (uint i = 0; i < 3; i++)
        {
            var (a, b, c, d) = Id(0x80000002 + i);
            BitConverter.TryWriteBytes(bytes.AsSpan((int)i * 16), a);
            BitConverter.TryWriteBytes(bytes.AsSpan((int)i * 16 + 4), b);
            BitConverter.TryWriteBytes(bytes.AsSpan((int)i * 16 + 8), c);
            BitConverter.TryWriteBytes(bytes.AsSpan((int)i * 16 + 12), d);
        }
        return System.Text.Encoding.ASCII.GetString(bytes).TrimEnd('\0', ' ').Trim();
    }

    public static string Vendor()
    {
        var (_, b, c, d) = Id(0);
        Span<byte> s = stackalloc byte[12];
        BitConverter.TryWriteBytes(s[..4], b);
        BitConverter.TryWriteBytes(s[4..8], d);
        BitConverter.TryWriteBytes(s[8..], c);
        return System.Text.Encoding.ASCII.GetString(s);
    }

    /// <summary>CPUID-Kennung wie im Datenblatt: Familie, Modell, Stepping (hex) und die rohe Signatur.</summary>
    public static (int Family, int Model, int Stepping, uint Signature) Signature()
    {
        var (a, _, _, _) = Id(1);
        int fam = (int)((a >> 8) & 0xF), model = (int)((a >> 4) & 0xF), step = (int)(a & 0xF);
        if (fam == 0xF) fam += (int)((a >> 20) & 0xFF);
        if (fam is 6 or >= 0xF) model += (int)((a >> 16) & 0xF) << 4;
        return (fam, model, step, a);
    }

    /// <summary>Alle Befehlssatz-Erweiterungen, die CPUID meldet, in sinnvollen Gruppen.</summary>
    public static List<string> Features()
    {
        var f = new List<string>();
        var (maxLeaf, _, _, _) = Id(0);
        var (maxExt, _, _, _) = Id(0x80000000);
        var (_, _, c1, d1) = Id(1);
        var (_, b7, c7, d7) = maxLeaf >= 7 ? Id(7) : default;
        var (a71, _, _, _) = maxLeaf >= 7 ? Id(7, 1) : default;
        var (_, _, ce, de) = maxExt >= 0x80000001 ? Id(0x80000001) : default;
        void F(bool on, string n)
        {
            if (on) f.Add(n);
        }
        F(Bit(de, 29), "x86-64");
        F(Bit(d1, 23), "MMX");
        F(Bit(d1, 25), "SSE");
        F(Bit(d1, 26), "SSE2");
        F(Bit(c1, 0), "SSE3");
        F(Bit(c1, 9), "SSSE3");
        F(Bit(c1, 19), "SSE4.1");
        F(Bit(c1, 20), "SSE4.2");
        F(Bit(ce, 6), "SSE4A");
        F(Bit(c1, 28), "AVX");
        F(Bit(b7, 5), "AVX2");
        F(Bit(c1, 12), "FMA3");
        F(Bit(ce, 16), "FMA4");
        F(Bit(a71, 4), "AVX-VNNI");
        if (Bit(b7, 16))
        {
            var sub = new List<string> { "F" };
            void S(bool on, string n)
            {
                if (on) sub.Add(n);
            }
            S(Bit(b7, 28), "CD");
            S(Bit(b7, 30), "BW");
            S(Bit(b7, 17), "DQ");
            S(Bit(b7, 31), "VL");
            S(Bit(b7, 21), "IFMA");
            S(Bit(c7, 1), "VBMI");
            S(Bit(c7, 6), "VBMI2");
            S(Bit(c7, 11), "VNNI");
            S(Bit(a71, 5), "BF16");
            S(Bit(c7, 12), "BITALG");
            S(Bit(c7, 14), "VPOPCNTDQ");
            S(Bit(d7, 23), "FP16");
            f.Add($"AVX-512 ({string.Join(", ", sub)})");
        }
        F(Bit(d7, 24), "AMX");
        F(Bit(c1, 25), "AES");
        F(Bit(c7, 9), "VAES");
        F(Bit(c1, 1), "CLMUL");
        F(Bit(b7, 29), "SHA");
        F(Bit(c7, 8), "GFNI");
        F(Bit(c1, 29), "F16C");
        F(Bit(b7, 3), "BMI1");
        F(Bit(b7, 8), "BMI2");
        F(Bit(b7, 19), "ADX");
        F(Bit(c1, 23), "POPCNT");
        F(Bit(ce, 5), "LZCNT");
        F(Bit(c1, 22), "MOVBE");
        F(Bit(c1, 30), "RDRAND");
        F(Bit(b7, 18), "RDSEED");
        F(Bit(c1, 5), "VT-x");
        F(Bit(ce, 2), "AMD-V");
        return f;
    }

    /// <summary>
    /// Caches je Stufe: Größe je Stück, Assoziativität, Zeilengröße und wie oft es sie gibt. Von Windows, das jeden Cache
    /// einzeln kennt (auch verschiedene L2/L3 bei P-/E-Kernen oder Zen 5/5c); nur wenn das fehlt, aus CPUID 4 bzw. 0x8000001D.
    /// </summary>
    public static List<Cache> Caches()
    {
        try
        {
            GetLogicalProcessorInformationEx(RelationCache, null, out uint len);
            if (len > 0)
            {
                var buf = new byte[len];
                if (GetLogicalProcessorInformationEx(RelationCache, buf, out len) && ParseCaches(buf.AsSpan(0, (int)len)) is { Count: > 0 } fromWindows)
                    return fromWindows;
            }
        }
        catch { }
        return CpuidCaches();
    }

    private const int RelationCache = 2;

    /// <summary>
    /// Liest SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX-Einträge (je Cache einer): Art @0, Größe @4, dann CACHE_RELATIONSHIP
    /// mit Stufe @8, Assoziativität @9 (0xFF = voll), Zeile @10, Größe @12, Typ @16 (0 gemeinsam, 1 Befehle, 2 Daten).
    /// Gleiche Caches werden gezählt.
    /// </summary>
    internal static List<Cache> ParseCaches(ReadOnlySpan<byte> buf)
    {
        var count = new Dictionary<(int Level, int Type, long Bytes, int Ways, int Line), int>();
        for (int off = 0; off + 20 <= buf.Length;)
        {
            int size = BitConverter.ToInt32(buf[(off + 4)..]);
            if (size < 20 || off + size > buf.Length) break;
            int type = BitConverter.ToInt32(buf[(off + 16)..]);
            if (BitConverter.ToInt32(buf[off..]) == RelationCache && type is >= 0 and <= 2)
            {
                var key = (Level: (int)buf[off + 8], Type: type, Bytes: (long)BitConverter.ToUInt32(buf[(off + 12)..]),
                    Ways: buf[off + 9] == 0xFF ? 0 : buf[off + 9], Line: (int)BitConverter.ToUInt16(buf[(off + 10)..]));
                if (key.Level is >= 1 and <= 4 && key.Bytes > 0) count[key] = count.GetValueOrDefault(key) + 1;
            }
            off += size;
        }
        return count.OrderBy(c => c.Key.Level).ThenByDescending(c => c.Key.Type).ThenByDescending(c => c.Key.Bytes)
            .Select(c => new Cache(c.Key.Level, c.Key.Type switch { 2 => "D", 1 => "I", _ => "" }, c.Key.Bytes, c.Key.Ways, c.Key.Line, c.Value))
            .ToList();
    }

    private static List<Cache> CpuidCaches()
    {
        var list = new List<Cache>();
        uint leaf;
        if (IsAmd)
        {
            var (maxExt, _, _, _) = Id(0x80000000);
            var (_, _, ce, _) = Id(0x80000001);
            if (maxExt < 0x8000001D || !Bit(ce, 22)) return list;
            leaf = 0x8000001D;
        }
        else
        {
            var (maxLeaf, _, _, _) = Id(0);
            if (maxLeaf < 4) return list;
            leaf = 4;
        }
        int threads = Environment.ProcessorCount;
        // Anzahl je Stufe aus dem Kern-Aufbau von Windows: CPUID meldet nur die größtmögliche Teilung
        // (bei abgeschaltetem SMT doppelt so viele Threads je Cache, wie wirklich laufen)
        var topo = Topology();
        int cores = topo.Select(t => t.Core).Distinct().Count();
        int perCore = cores > 0 ? topo.GroupBy(t => t.Core).Max(g => g.Count()) : 1;
        int llcs = topo.Select(t => t.Llc).Distinct().Count();
        bool hybrid = topo.Select(t => t.Efficiency).Distinct().Count() > 1;
        for (uint i = 0; i < 16; i++)
        {
            var (a, b, c, _) = Id(leaf, i);
            int type = (int)(a & 0x1F);
            if (type == 0) break;
            int level = (int)((a >> 5) & 7);
            int sharing = (int)((a >> 14) & 0xFFF) + 1;
            int line = (int)(b & 0xFFF) + 1;
            int parts = (int)((b >> 12) & 0x3FF) + 1;
            int ways = (int)((b >> 22) & 0x3FF) + 1;
            long sets = (long)c + 1;
            bool full = Bit(a, 9);
            long bytes = ways * parts * line * sets;
            int inst =
                hybrid && level < 3 ? 0 // P- und E-Kerne haben verschiedene L1/L2: Anzahl offen lassen
                : cores > 0 && level < 3 && sharing <= Math.Max(2, perCore) ? cores // je Kern
                : llcs > 0 && level >= 3 ? llcs
                : Math.Max(1, (int)Math.Ceiling(threads / (double)Math.Min(sharing, threads)));
            list.Add(new Cache(level, type switch { 1 => "D", 2 => "I", _ => "" }, bytes, full ? 0 : ways, line, inst));
        }
        return list;
    }

    /// <summary>Kern-Aufteilung, wie Windows sie sieht. Leer, wenn die Abfrage fehlschlägt.</summary>
    public static List<LogicalCpu> Topology()
    {
        var list = new List<LogicalCpu>();
        try
        {
            GetSystemCpuSetInformation(0, 0, out uint len, 0, 0);
            if (len == 0) return list;
            var buf = Marshal.AllocHGlobal((int)len);
            try
            {
                if (!GetSystemCpuSetInformation(buf, len, out len, 0, 0)) return list;
                var bytes = new byte[len];
                Marshal.Copy(buf, bytes, 0, (int)len);
                // Nummern gelten je Prozessorgruppe (je 64 Threads): über die Gruppen hinweg fortlaufend machen
                var raw = new List<(int Group, int Lp, int Core, int Llc, int Eff, int Sched)>();
                for (int off = 0; off + 24 <= bytes.Length;)
                {
                    int size = BitConverter.ToInt32(bytes, off);
                    if (size <= 0) break;
                    if (BitConverter.ToInt32(bytes, off + 4) == 0)
                        raw.Add((BitConverter.ToUInt16(bytes, off + 12), bytes[off + 14], bytes[off + 15], bytes[off + 16], bytes[off + 18], bytes[off + 20]));
                    off += size;
                }
                var start = new Dictionary<int, int>();
                int sum = 0;
                foreach (var g in raw.GroupBy(r => r.Group).OrderBy(g => g.Key))
                {
                    start[g.Key] = sum;
                    sum += g.Max(r => r.Lp) + 1;
                }
                foreach (var r in raw.OrderBy(r => r.Group).ThenBy(r => r.Lp))
                    list.Add(new LogicalCpu(start[r.Group] + r.Lp, r.Group << 8 | r.Core, r.Group << 8 | r.Llc, r.Eff, r.Sched));
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            list.Clear();
        }
        return list;
    }

    /// <summary>Kern-Nummern (ab 1), die Windows bevorzugt belegt (CPPC bzw. Turbo Boost Max), nur wenn sich die Kerne unterscheiden.</summary>
    public static List<int> PreferredCores(List<LogicalCpu> topo)
    {
        var cores = topo.GroupBy(t => t.Core).OrderBy(g => g.Key).Select((g, i) => (No: i + 1, Sched: g.Max(x => x.Scheduling), Eff: g.Max(x => x.Efficiency))).ToList();
        if (cores.Count < 2) return [];
        int maxEff = cores.Max(c => c.Eff);
        var big = cores.Where(c => c.Eff == maxEff).ToList();
        int top = big.Max(c => c.Sched);
        var best = big.Where(c => c.Sched == top).Select(c => c.No).ToList();
        return best.Count < big.Count && best.Count <= Math.Max(2, big.Count / 3) ? best : [];
    }

    /// <summary>Logische Prozessoren (ab 0), die zu den bevorzugten Kernen gehören.</summary>
    public static HashSet<int> PreferredLogical(List<LogicalCpu> topo)
    {
        var pref = PreferredCores(topo);
        var coreIds = topo.Select(t => t.Core).Distinct().OrderBy(x => x).ToList();
        return topo.Where(t => pref.Contains(coreIds.IndexOf(t.Core) + 1)).Select(t => t.Index).ToHashSet();
    }

    /// <summary>Beschreibung des Aufbaus: „1 CCD · 8 Kerne“ bzw. „8 P-Kerne + 16 E-Kerne“.</summary>
    public static string? Layout(List<LogicalCpu> topo)
    {
        if (topo.Count == 0) return null;
        var cores = topo.GroupBy(t => t.Core).Select(g => (Eff: g.Max(x => x.Efficiency), Llc: g.First().Llc, Threads: g.Count())).ToList();
        var classes = cores.Select(c => c.Eff).Distinct().OrderByDescending(x => x).ToList();
        if (classes.Count > 1)
        {
            int p = cores.Count(c => c.Eff == classes[0]);
            int e = cores.Count - p;
            return L.T($"{p} Leistungskerne (P) + {e} Effizienzkerne (E)", $"{p} performance cores (P) + {e} efficiency cores (E)");
        }
        var perL3 = cores.GroupBy(c => c.Llc).Select(g => g.Count()).ToList();
        if (perL3.Count > 1)
        {
            // ungleiche Gruppen (z. B. Ryzen AI 9 HX 370: 4 + 8 Kerne) als Summe, gleiche als „je“
            string split = perL3.Distinct().Count() == 1 ? L.T($"je {perL3[0]} Kernen", $"{perL3[0]} cores each") : string.Join(" + ", perL3) + L.T(" Kernen", " cores");
            return IsAmd
                ? L.T($"{perL3.Count} Kern-Gruppen (CCD/CCX) mit {split} und eigenem L3", $"{perL3.Count} core complexes (CCD/CCX) with {split}, own L3 each")
                : L.T($"{perL3.Count} L3-Caches mit {split}", $"{perL3.Count} L3 caches with {split}");
        }
        return L.T($"{cores.Count} Kerne an einem gemeinsamen L3", $"{cores.Count} cores sharing one L3");
    }

    /// <summary>Cache-Zeile wie „8 × 32 KB · 8-fach · 64 B“.</summary>
    public static string Describe(Cache c)
    {
        var size = c.Bytes >= 1 << 20 ? (c.Bytes / (double)(1 << 20)).ToString("0.##", L.Culture) + " MB" : $"{c.Bytes / 1024} KB";
        var ways = c.Ways == 0 ? L.T("vollassoziativ", "fully associative") : L.T($"{c.Ways}-fach", $"{c.Ways}-way");
        var count = c.Instances > 1 ? $"{c.Instances} × {size}" : c.Instances == 0 ? size + L.T(" je Kern (P/E verschieden)", " per core (P/E differ)") : size;
        return count + $" · {ways} · {c.Line} B";
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship, byte[]? buffer, out uint returnedLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(nint information, uint bufferLength, out uint returnedLength, nint process, uint flags);
}
