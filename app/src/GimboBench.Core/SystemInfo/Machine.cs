using System.Management;
using System.Runtime.Intrinsics.X86;
using GimboBench.Core.Util;
using Microsoft.Win32;

namespace GimboBench.Core.SystemInfo;

public sealed record InfoRow(string De, string En, string Value)
{
    public string Name => L.T(De, En);
}

public sealed class InfoGroup
{
    public string Key { get; init; } = "";
    public string De { get; init; } = "";
    public string En { get; init; } = "";
    public string Title => L.T(De, En);
    public string Headline { get; set; } = "";
    public List<InfoRow> Rows { get; } = [];

    public void Add(string de, string en, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) Rows.Add(new InfoRow(de, en, value.Trim()));
    }
}

public sealed record RamModule(string Slot, long Bytes, int Speed, string Maker, string Part, string Type);

public sealed record DiskDevice(string Model, long Bytes, string Media, string Bus, string Letters);

/// <summary>Was in diesem PC steckt: Prozessor, Speicher, Grafik, Mainboard, Laufwerke, Windows. Einmal gelesen (WMI ist langsam).</summary>
public sealed class Machine
{
    public string CpuName { get; private set; } = "";
    public int Cores { get; private set; }
    public int Threads { get; private set; } = Environment.ProcessorCount;
    public int BaseMhz { get; private set; }
    public int L2Kb { get; private set; }
    public int L3Kb { get; private set; }
    public string CpuSocket { get; private set; } = "";
    public string[] CpuFeatures { get; private set; } = [];
    public long RamBytes { get; private set; }
    public List<RamModule> RamModules { get; } = [];
    public List<string> Gpus { get; } = [];
    public string Board { get; private set; } = "";
    public string Bios { get; private set; } = "";
    public string Os { get; private set; } = "";
    public List<DiskDevice> Disks { get; } = [];
    public string Display { get; set; } = "";

    public string RamSummary
    {
        get
        {
            if (RamBytes <= 0) return "";
            var speed = RamModules.Count > 0 ? RamModules.Max(m => m.Speed) : 0;
            var type = RamModules.FirstOrDefault()?.Type ?? "";
            var text = $"{Math.Round(RamBytes / 1024.0 / 1024 / 1024)} GB";
            if (type.Length > 0) text += " " + type;
            if (speed > 0) text += $"-{speed}";
            if (RamModules.Count > 0) text += L.T($" · {RamModules.Count} Module", $" · {RamModules.Count} modules");
            return text;
        }
    }

    public string GpuSummary => Gpus.FirstOrDefault() ?? "";

    private static Machine? _current;
    private static readonly object Gate = new();

    public static Machine Current
    {
        get
        {
            lock (Gate) return _current ??= Read();
        }
    }

    /// <summary>Für Bildschirmfotos: feste Beispieldaten statt der echten Hardware.</summary>
    public static void UseDemo(Machine m)
    {
        lock (Gate) _current = m;
    }

    public static Machine Demo() => new()
    {
        _demo = true,
        CpuName = "AMD Ryzen 7 5700X 8-Core Processor",
        Cores = 8,
        Threads = 16,
        BaseMhz = 3400,
        L2Kb = 4096,
        L3Kb = 32768,
        CpuSocket = "AM4",
        CpuFeatures = ["SSE4.2", "AVX", "AVX2", "FMA3", "AES", "SHA", "BMI2"],
        RamBytes = 64L << 30,
        Board = "Demo B550 Board",
        Os = "Windows 11 Pro 25H2 (26200)",
        Display = "2560 × 1440 · 165 Hz",
        RamModules =
        {
            new("DIMM A2", 16L << 30, 3600, "G.Skill", "F4-3600C16-16GTZN", "DDR4"),
            new("DIMM B2", 16L << 30, 3600, "G.Skill", "F4-3600C16-16GTZN", "DDR4"),
            new("DIMM A1", 16L << 30, 3600, "G.Skill", "F4-3600C16-16GTZN", "DDR4"),
            new("DIMM B1", 16L << 30, 3600, "G.Skill", "F4-3600C16-16GTZN", "DDR4"),
        },
        Gpus = { "NVIDIA GeForce RTX 4070 SUPER" },
        Disks =
        {
            new("Samsung SSD 990 PRO 2TB", 2_000_398_934_016, "SSD", "NVMe", "C:"),
            new("WDC WD40EFRX-68N32N0", 4_000_787_030_016, "HDD", "SATA", "D:"),
        },
    };

    private static Machine Read()
    {
        var m = new Machine();
        Try(() =>
        {
            foreach (var o in Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L2CacheSize, L3CacheSize, SocketDesignation FROM Win32_Processor"))
            {
                m.CpuName = Str(o["Name"]);
                m.Cores += Int(o["NumberOfCores"]);
                m.Threads = Math.Max(m.Threads, Int(o["NumberOfLogicalProcessors"]));
                m.BaseMhz = Int(o["MaxClockSpeed"]);
                m.L2Kb = Int(o["L2CacheSize"]);
                m.L3Kb = Int(o["L3CacheSize"]);
                m.CpuSocket = Str(o["SocketDesignation"]);
            }
        });
        if (m.CpuName.Length == 0)
            m.CpuName = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "";
        m.CpuName = System.Text.RegularExpressions.Regex.Replace(m.CpuName, @"\s+", " ").Trim();
        m.CpuFeatures = Features();

        Try(() =>
        {
            foreach (var o in Query("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem")) m.RamBytes = Long(o["TotalPhysicalMemory"]);
            foreach (var o in Query("SELECT BankLabel, DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer, PartNumber, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            {
                int speed = Int(o["ConfiguredClockSpeed"]);
                if (speed <= 0) speed = Int(o["Speed"]);
                var slot = (Str(o["BankLabel"]).Replace("P0 ", "").Replace("CHANNEL", "Kanal/Channel") + " " + Str(o["DeviceLocator"])).Trim();
                if (slot.StartsWith("Kanal/Channel", StringComparison.Ordinal)) slot = L.T("Kanal", "Channel") + slot["Kanal/Channel".Length..];
                var maker = Str(o["Manufacturer"]);
                if (maker.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || maker.StartsWith("0000", StringComparison.Ordinal)) maker = "";
                m.RamModules.Add(new RamModule(slot, Long(o["Capacity"]), speed, maker, Str(o["PartNumber"]),
                    Int(o["SMBIOSMemoryType"]) switch { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", 35 => "LPDDR5", _ => "" }));
            }
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Name FROM Win32_VideoController"))
            {
                var n = Str(o["Name"]);
                if (n.Length > 0 && !n.Contains("Basic", StringComparison.OrdinalIgnoreCase) && !n.Contains("Virtual", StringComparison.OrdinalIgnoreCase)) m.Gpus.Add(n);
            }
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Manufacturer, Product FROM Win32_BaseBoard")) m.Board = (Str(o["Manufacturer"]) + " " + Str(o["Product"])).Trim();
            foreach (var o in Query("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
            {
                var date = Str(o["ReleaseDate"]);
                m.Bios = Str(o["SMBIOSBIOSVersion"]) + (date.Length >= 8 ? $" ({date[6..8]}.{date[4..6]}.{date[..4]})" : "");
            }
        });
        Try(() =>
        {
            var k = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            var name = Registry.GetValue(k, "ProductName", "") as string ?? "Windows";
            var build = Registry.GetValue(k, "CurrentBuildNumber", "") as string ?? "";
            if (int.TryParse(build, out var b) && b >= 22000) name = name.Replace("Windows 10", "Windows 11");
            var disp = Registry.GetValue(k, "DisplayVersion", "") as string ?? "";
            m.Os = $"{name} {disp} ({build})".Replace("  ", " ");
        });
        Try(() => m.ReadDisks());
        return m;
    }

    private void ReadDisks()
    {
        const string ns = @"root\Microsoft\Windows\Storage";
        var letters = new Dictionary<int, List<string>>();
        try
        {
            using var parts = new ManagementObjectSearcher(ns, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition");
            foreach (ManagementObject p in parts.Get())
            {
                var letter = p["DriveLetter"] is char c && c != ' ' ? c.ToString() : Str(p["DriveLetter"]);
                if (letter.Length != 1 || !char.IsLetter(letter[0])) continue;
                var n = Int(p["DiskNumber"]);
                if (!letters.TryGetValue(n, out var l)) letters[n] = l = [];
                l.Add(letter.ToUpperInvariant() + ":");
            }
        }
        catch
        {
        }
        using var s = new ManagementObjectSearcher(ns, "SELECT DeviceId, FriendlyName, Size, MediaType, BusType FROM MSFT_PhysicalDisk");
        foreach (ManagementObject o in s.Get())
        {
            var busType = Int(o["BusType"]);
            if (busType is 14 or 15) continue; // virtuelle Datenträger (VHD, Dateien)
            var media = Int(o["MediaType"]) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "" };
            var bus = busType switch { 17 => "NVMe", 11 => "SATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 18 => "SCM", _ => "" };
            if (bus == "NVMe" && media.Length == 0) media = "SSD";
            letters.TryGetValue(Int(o["DeviceId"]), out var l);
            Disks.Add(new DiskDevice(Str(o["FriendlyName"]), Long(o["Size"]), media, bus, l is null ? "" : string.Join(" ", l.OrderBy(x => x))));
        }
        Disks.Sort((a, b) => string.CompareOrdinal(a.Letters.Length == 0 ? "~" : a.Letters, b.Letters.Length == 0 ? "~" : b.Letters));
    }

    /// <summary>Welcher Datenträger hinter einem Laufwerksbuchstaben steckt (z. B. „Samsung SSD 990 PRO · NVMe“).</summary>
    public DiskDevice? DiskFor(string drive)
    {
        var letter = drive.TrimEnd('\\').ToUpperInvariant();
        return Disks.FirstOrDefault(d => d.Letters.Split(' ').Contains(letter, StringComparer.OrdinalIgnoreCase));
    }

    private static string[] Features()
    {
        var f = new List<string>();
        if (Sse42.IsSupported) f.Add("SSE4.2");
        if (Avx.IsSupported) f.Add("AVX");
        if (Avx2.IsSupported) f.Add("AVX2");
        if (Fma.IsSupported) f.Add("FMA3");
        if (Avx512F.IsSupported) f.Add("AVX-512");
        if (System.Runtime.Intrinsics.X86.Aes.IsSupported) f.Add("AES");
        if (Bmi2.IsSupported) f.Add("BMI2");
        return [.. f];
    }

    private bool _demo;
    private List<InfoGroup>? _groups;

    /// <summary>Ausführliche Systeminfo (einmal gelesen, dauert einen Moment). Im Demo-Modus nur die Beispielwerte.</summary>
    public List<InfoGroup> Groups()
    {
        if (_demo) return BasicGroups();
        lock (Gate) return _groups ??= SystemDetails.Read(this);
    }

    private List<InfoGroup> BasicGroups()
    {
        var list = new List<InfoGroup>();
        var cpu = new InfoGroup { Key = "cpu", De = "Prozessor", En = "Processor", Headline = CpuName };
        cpu.Add("Kerne / Threads", "Cores / threads", Cores > 0 ? $"{Cores} / {Threads}" : $"{Threads}");
        cpu.Add("Grundtakt", "Base clock", BaseMhz > 0 ? $"{Fmt.N0(BaseMhz)} MHz" : null);
        cpu.Add("L2-Cache", "L2 cache", L2Kb > 0 ? Fmt.Bytes(L2Kb * 1024.0) : null);
        cpu.Add("L3-Cache", "L3 cache", L3Kb > 0 ? Fmt.Bytes(L3Kb * 1024.0) : null);
        cpu.Add("Sockel", "Socket", CpuSocket);
        cpu.Add("Befehlssätze", "Instruction sets", string.Join(" · ", CpuFeatures));
        list.Add(cpu);

        var ram = new InfoGroup { Key = "ram", De = "Arbeitsspeicher", En = "Memory", Headline = RamSummary };
        foreach (var r in RamModules)
            ram.Add(r.Slot, r.Slot, $"{Fmt.Bytes(r.Bytes)} · {r.Type} {(r.Speed > 0 ? r.Speed + " MT/s" : "")} · {r.Maker} {r.Part}".Replace("  ", " "));
        list.Add(ram);

        var gpu = new InfoGroup { Key = "gpu", De = "Grafik", En = "Graphics", Headline = GpuSummary };
        for (int i = 0; i < Gpus.Count; i++) gpu.Add($"Grafikkarte {i + 1}", $"Graphics card {i + 1}", Gpus[i]);
        gpu.Add("Bildschirm", "Display", Display);
        list.Add(gpu);

        var disks = new InfoGroup { Key = "disk", De = "Laufwerke", En = "Drives", Headline = Disks.Count > 0 ? L.T($"{Disks.Count} Datenträger", $"{Disks.Count} drives") : "" };
        foreach (var d in Disks)
            disks.Add(d.Letters.Length > 0 ? d.Letters : "–", d.Letters.Length > 0 ? d.Letters : "–", $"{d.Model} · {Fmt.Bytes(d.Bytes)} · {d.Media} {d.Bus}".TrimEnd(' ', '·'));
        list.Add(disks);

        var sys = new InfoGroup { Key = "sys", De = "System", En = "System", Headline = Os };
        sys.Add("Mainboard", "Motherboard", Board);
        sys.Add("BIOS", "BIOS", Bios);
        sys.Add("Windows", "Windows", Os);
        list.Add(sys);
        return list;
    }

    private static IEnumerable<ManagementBaseObject> Query(string wql)
    {
        using var s = new ManagementObjectSearcher(wql);
        foreach (var o in s.Get()) yield return o;
    }

    private static void Try(Action a)
    {
        try { a(); }
        catch { }
    }

    private static string Str(object? o) => o?.ToString()?.Trim() ?? "";

    private static int Int(object? o) => o is null ? 0 : int.TryParse(o.ToString(), out var v) ? v : 0;

    private static long Long(object? o) => o is null ? 0 : long.TryParse(o.ToString(), out var v) ? v : 0;
}
