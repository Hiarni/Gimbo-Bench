using System.Management;
using GimboBench.Core.Util;
using Microsoft.Win32;
using static GimboBench.Core.SystemInfo.WmiValues;

namespace GimboBench.Core.SystemInfo;

/// <summary>Eine Angabe; <paramref name="Advanced"/> nur in der erweiterten Ansicht (für Übertakter und Technikfans).</summary>
public sealed record InfoRow(string De, string En, string Value, bool Advanced = false, string? Section = null)
{
    public string Name => L.T(De, En);

    /// <summary>Erklärung beim Darüberfahren, nur für nicht selbsterklärende Angaben.</summary>
    public InfoHint? Hint => InfoHints.For(De, Area);

    /// <summary>Schlüssel der Gruppe: gleich heißende Zeilen (Speichertakt bei RAM und Grafik) bekommen so die passende Erklärung.</summary>
    public string? Area { get; init; }

    public bool HasHint => Hint != null;
}

public sealed class InfoGroup
{
    public string Key { get; init; } = "";
    public string De { get; init; } = "";
    public string En { get; init; } = "";
    public string Title => L.T(De, En);
    public string Headline { get; set; } = "";
    public List<InfoRow> Rows { get; } = [];

    /// <summary>Ganze Gruppe nur in der erweiterten Ansicht (z. B. Speicher-Timings).</summary>
    public bool Advanced { get; init; }

    /// <summary>Über die ganze Breite, Zeilen in Spalten nach <see cref="InfoRow.Section"/> (Timings).</summary>
    public bool Wide { get; init; }

    /// <summary>Hinweis unter der Überschrift (z. B. woher die Werte kommen).</summary>
    public string Note { get; set; } = "";

    /// <summary>Nur Zwischenüberschrift eines Bereichs auf der Systemseite (ohne Zeilen).</summary>
    public bool IsHeading { get; init; }

    /// <summary>Einzige Karte ihres Bereichs: über die ganze Breite, Zeilen in zwei Spalten (sonst bliebe daneben eine Lücke).</summary>
    public bool Solo { get; set; }

    /// <summary>Über beide Spalten: breite Gruppen, Einzelkarten und Zwischenüberschriften.</summary>
    public bool Span => Wide || IsHeading || Solo;

    /// <summary>Bereich auf der Systemseite (Filter und Zwischenüberschriften): Prozessor, Speicher, Grafik …</summary>
    public static string AreaOf(string key) => key switch
    {
        "cpu" or "oc" or "clock" => "cpu",
        "ram" or "timings" => "ram",
        "gpu" => "gpu",
        "board" => "board",
        "disk" or "smart" => "disk",
        "os" or "perf" => "os",
        "net" => "net",
        _ when key.StartsWith("display", StringComparison.Ordinal) => "display",
        _ when key.StartsWith("spd", StringComparison.Ordinal) => "ram",
        _ => "other",
    };

    public static readonly (string Key, string De, string En)[] Areas =
    [
        ("cpu", "Prozessor", "Processor"), ("ram", "Arbeitsspeicher", "Memory"), ("gpu", "Grafik", "Graphics"),
        ("display", "Bildschirme", "Displays"), ("board", "Mainboard und Firmware", "Motherboard and firmware"),
        ("disk", "Laufwerke", "Drives"), ("os", "Windows", "Windows"), ("net", "Netzwerk", "Network"), ("other", "Weiteres", "More"),
    ];

    /// <summary>Zeilen nach Abschnitt gruppiert (für breite Gruppen wie die Timings).</summary>
    public List<InfoSection> Sections => Rows.GroupBy(r => r.Section ?? "").Select(x => new InfoSection(x.Key, x.ToList())).ToList();

    public void Add(string de, string en, string? value, bool advanced = false, string? section = null)
    {
        if (!string.IsNullOrWhiteSpace(value)) Rows.Add(new InfoRow(de, en, value.Trim(), advanced, section) { Area = Key });
    }
}

public sealed record InfoSection(string Title, List<InfoRow> Rows);

public sealed record RamModule(string Slot, long Bytes, int Speed, string Maker, string Part, string Type);

public sealed record DiskDevice(string Model, long Bytes, string Media, string Bus, string Letters);

/// <summary>Was in diesem PC steckt: Prozessor, Speicher, Grafik, Mainboard, Laufwerke, Windows. Einmal gelesen (WMI ist langsam).</summary>
public sealed class Machine
{
    public string CpuName { get; private set; } = "";
    public int BaseMhz { get; private set; }
    public int L2Kb { get; private set; }
    public int L3Kb { get; private set; }
    public long RamBytes { get; private set; }
    public List<RamModule> RamModules { get; } = [];
    public List<string> Gpus { get; } = [];
    public string Board { get; private set; } = "";
    public string Os { get; private set; } = "";
    public List<DiskDevice> Disks { get; } = [];

    public string RamSummary
    {
        get
        {
            if (RamBytes <= 0) return "";
            // der Speicher läuft mit dem Takt des langsamsten Moduls (wie in den Systemangaben)
            var speed = RamModules.Select(m => m.Speed).Where(s => s > 0).DefaultIfEmpty(0).Min();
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

    /// <summary>Namen der Grafikkarten, stärkste zuerst (Direct3D kennt die Hochleistungs-Rangfolge von Windows, der Kern nicht); vor dem ersten Lesen setzen.</summary>
    public static Func<IReadOnlyList<string>>? GpuOrder { get; set; }
    private static readonly object Gate = new();
    private readonly object GroupsGate = new();

    public static Machine Current
    {
        get
        {
            // schneller Weg ohne Sperre, sobald gelesen (die ausführliche Systeminfo hat ihre eigene Sperre)
            if (Volatile.Read(ref _current) is { } c) return c;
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
        CpuName = "AMD Ryzen 7 7800X3D 8-Core Processor",
        BaseMhz = 4200,
        L2Kb = 8192,
        L3Kb = 98304,
        RamBytes = 32L << 30,
        Board = "ASUS TUF GAMING B650-PLUS WIFI",
        Os = "Windows 11 Pro 25H2 (26200)",
        RamModules =
        {
            new("DIMM A2", 16L << 30, 6000, "G.Skill", "F5-6000J3038F16G", "DDR5"),
            new("DIMM B2", 16L << 30, 6000, "G.Skill", "F5-6000J3038F16G", "DDR5"),
        },
        Gpus = { "NVIDIA GeForce RTX 4080 SUPER" },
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
            foreach (var o in Query("SELECT Name, MaxClockSpeed, L2CacheSize, L3CacheSize FROM Win32_Processor"))
            {
                m.CpuName = Str(o["Name"]);
                m.BaseMhz = Int(o["MaxClockSpeed"]);
                m.L2Kb = Int(o["L2CacheSize"]);
                m.L3Kb = Int(o["L3CacheSize"]);
            }
        });
        if (m.CpuName.Length == 0)
            m.CpuName = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "";
        m.CpuName = System.Text.RegularExpressions.Regex.Replace(m.CpuName, @"\s+", " ").Trim();

        Try(() =>
        {
            foreach (var o in Query("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem")) m.RamBytes = Long(o["TotalPhysicalMemory"]);
            foreach (var o in Query("SELECT BankLabel, DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer, PartNumber, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            {
                int speed = MtPerSec(Int(o["ConfiguredClockSpeed"]), Int(o["Speed"]), Int(o["SMBIOSMemoryType"]));
                if (speed <= 0) speed = Int(o["Speed"]);
                var slot = (Str(o["BankLabel"]).Replace("P0 ", "").Replace("CHANNEL", "Kanal/Channel") + " " + Str(o["DeviceLocator"])).Trim();
                if (slot.StartsWith("Kanal/Channel", StringComparison.Ordinal)) slot = L.T("Kanal", "Channel") + slot["Kanal/Channel".Length..];
                var maker = Str(o["Manufacturer"]);
                if (maker.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || maker.StartsWith("0000", StringComparison.Ordinal)) maker = "";
                m.RamModules.Add(new RamModule(slot, Long(o["Capacity"]), speed, maker, Str(o["PartNumber"]),
                    MemoryTypeName(Int(o["SMBIOSMemoryType"]))));
            }
            // Windows zählt den Teil nicht mit, den die Grafik im Prozessor fest belegt (16 GB stünden sonst als 14 GB da)
            long installed = m.RamModules.Sum(x => x.Bytes);
            if (installed > m.RamBytes) m.RamBytes = installed;
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Name FROM Win32_VideoController"))
            {
                var n = Str(o["Name"]);
                if (RealGpu(n)) m.Gpus.Add(n);
            }
            // die stärkste zuerst, wie die automatische Wahl im Grafiktest: Rangfolge von Windows, ohne sie der meiste eigene Speicher
            // (nach Speicher allein stünde eine AMD-APU mit 16 GB UMA vor der Grafikkarte daneben)
            if (m.Gpus.Count > 1)
            {
                var vram = SystemDetails.VideoMemory().GroupBy(v => v.Name).ToDictionary(x => x.Key, x => x.Max(v => v.Bytes));
                List<string> order = [];
                try { order = [.. GpuOrder?.Invoke() ?? []]; } catch { }
                int Rank(string g) => order.IndexOf(g) is >= 0 and var i ? i : int.MaxValue;
                var sorted = m.Gpus.OrderBy(Rank).ThenByDescending(g => vram.GetValueOrDefault(g)).ToList();
                m.Gpus.Clear();
                m.Gpus.AddRange(sorted);
            }
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Manufacturer, Product FROM Win32_BaseBoard")) m.Board = (Str(o["Manufacturer"]) + " " + Str(o["Product"])).Trim();
        });
        Try(() =>
        {
            var (name, build) = WindowsName();
            var disp = Registry.GetValue(WindowsKey, "DisplayVersion", "") as string ?? "";
            m.Os = $"{name} {disp} ({build})".Replace("  ", " ");
        });
        Try(() => m.ReadDisks());
        return m;
    }

    /// <summary>Echte Grafik, nicht der Windows-Standardtreiber oder ein virtueller Adapter (Fernzugriff).</summary>
    internal static bool RealGpu(string name) =>
        name.Length > 0 && !name.Contains("Basic", StringComparison.OrdinalIgnoreCase) && !name.Contains("Virtual", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Firmware vor SMBIOS 3.0 meldet bei DDR3 und älter (auch LPDDR3) den eingestellten Takt in MHz statt MT/s: dann etwa die Hälfte
    /// des Nenntakts. Dann gilt der Nenntakt, denn verdoppelt gäbe 1066 → 2132 statt 2133 und einen falschen „läuft langsamer“.
    /// </summary>
    internal static int MtPerSec(int configured, int rated, int smbiosType) =>
        smbiosType is 20 or 21 or 24 or 29 && rated > 0 && Math.Abs(configured * 2 - rated) <= 2 ? rated : configured;

    /// <summary>Speichertyp aus SMBIOS (Typ 17, „Memory Type“); leer, wenn unbekannt.</summary>
    internal static string MemoryTypeName(int smbiosType) =>
        smbiosType switch { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 29 => "LPDDR3", 30 => "LPDDR4", 34 => "DDR5", 35 => "LPDDR5", _ => "" };

    internal const string StorageNs = @"root\Microsoft\Windows\Storage";

    /// <summary>Laufwerksbuchstaben je Datenträger-Nummer; leer, wenn der Speicher-Anbieter fehlt.</summary>
    internal static Dictionary<int, List<string>> DriveLetters(int seconds = 5)
    {
        var letters = new Dictionary<int, List<string>>();
        try
        {
            foreach (var p in Query("SELECT DiskNumber, DriveLetter FROM MSFT_Partition", StorageNs, seconds))
            {
                // ohne Buchstabe meldet WMI das Zeichen 0; IsLetter sortiert es aus
                var letter = p["DriveLetter"] is char c ? c.ToString() : Str(p["DriveLetter"]);
                if (letter.Length != 1 || !char.IsLetter(letter[0])) continue;
                var n = Int(p["DiskNumber"]);
                if (!letters.TryGetValue(n, out var l)) letters[n] = l = [];
                l.Add(letter.ToUpperInvariant() + ":");
            }
        }
        catch
        {
        }
        return letters;
    }

    /// <summary>Medium und Anschluss aus MSFT_PhysicalDisk; null für virtuelle Datenträger (VHD, Dateien).</summary>
    internal static (string Media, string Bus)? DiskKind(int mediaType, int busType)
    {
        if (busType is 14 or 15) return null;
        var media = mediaType switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "" };
        var bus = busType switch { 17 => "NVMe", 11 => "SATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 18 => "SCM", _ => "" };
        return (bus == "NVMe" && media.Length == 0 ? "SSD" : media, bus);
    }

    private void ReadDisks()
    {
        // läuft beim Start im Hintergrund (wie SystemDetails.Disks): der Speicher-Anbieter braucht nach dem Hochfahren oder mit
        // schlafender Festplatte länger, sonst blieben die Laufwerke die ganze Sitzung leer; alle übrigen Abfragen bleiben bei 5 s
        var letters = DriveLetters(30);
        foreach (var o in Query("SELECT DeviceId, FriendlyName, Size, MediaType, BusType FROM MSFT_PhysicalDisk", StorageNs, 30))
        {
            if (DiskKind(Int(o["MediaType"]), Int(o["BusType"])) is not var (media, bus)) continue;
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

    private bool _demo;
    private List<InfoGroup>? _groups;

    /// <summary>Ausführliche Systeminfo (einmal gelesen, dauert einen Moment). Im Demo-Modus nur die Beispielwerte.</summary>
    public List<InfoGroup> Groups()
    {
        if (_demo) return BasicGroups();
        lock (GroupsGate) return _groups ??= SystemDetails.Read(this);
    }

    /// <summary>Angaben des Demo-PCs (Bildschirmfotos), so ausführlich wie auf einem echten PC.</summary>
    private List<InfoGroup> BasicGroups()
    {
        InfoGroup G(string key, string de, string en, string head, params (string De, string En, string V, bool Adv)[] rows)
        {
            var g = new InfoGroup { Key = key, De = de, En = en, Headline = head };
            foreach (var r in rows) g.Add(r.De, r.En, r.V, r.Adv);
            return g;
        }
        string on = L.T("an", "on");
        return
        [
            G("cpu", "Prozessor", "Processor", CpuName,
              ("Hersteller", "Manufacturer", "AMD", false), ("Kerne / Threads", "Cores / threads", "8 / 16", false),
              ("Grundtakt", "Base clock", L.Dec("4 201 MHz"), false), ("Sockel", "Socket", "AM5", false),
              ("Virtualisierung", "Virtualization", L.T("aktiv", "enabled"), true), ("Generation", "Generation", "Zen 4 (Raphael)", false),
              ("Aufbau", "Layout", L.T("8 Kerne an einem gemeinsamen L3", "8 cores sharing one L3"), false),
              ("Bevorzugte Kerne", "Preferred cores", L.T("Kern 2, 5 (die schnellsten, Windows belegt sie zuerst)", "core 2, 5 (the fastest, Windows uses them first)"), true),
              ("Referenztakt", "Reference clock", L.T("100 MHz (laut Firmware)", "100 MHz (as reported by firmware)"), true),
              ("Familie / Modell / Stepping", "Family / model / stepping", "19h / 61h / 2 · CPUID A60F12", true),
              ("Microcode", "Microcode", "0xA601209", true),
              ("L2-Cache", "L2 cache", L.Dec("8,00 MB"), false), ("L3-Cache", "L3 cache", L.T("96,0 MB (3D V-Cache)", "96.0 MB (3D V-Cache)"), false),
              ("Cache-Aufbau", "Cache layout", string.Join(Environment.NewLine,
                  L.T("L1D  8 × 32 KB · 8-fach · 64 B", "L1D  8 × 32 KB · 8-way · 64 B"),
                  L.T("L1I  8 × 32 KB · 8-fach · 64 B", "L1I  8 × 32 KB · 8-way · 64 B"),
                  L.T("L2  8 × 1 MB · 8-fach · 64 B", "L2  8 × 1 MB · 8-way · 64 B"),
                  L.T("L3  96 MB · 16-fach · 64 B", "L3  96 MB · 16-way · 64 B")), true),
              ("Befehlssätze", "Instruction sets", "x86-64 · MMX · SSE · SSE2 · SSE3 · SSSE3 · SSE4.1 · SSE4.2 · SSE4A · AVX · AVX2 · FMA3 · AVX-512 (F, CD, BW, DQ, VL, IFMA, VBMI, VBMI2, VNNI, BF16, BITALG, VPOPCNTDQ) · AES · VAES · CLMUL · SHA · GFNI · F16C · BMI1 · BMI2 · ADX · POPCNT · LZCNT · MOVBE · RDRAND · RDSEED · AMD-V", true)),
            G("ram", "Arbeitsspeicher", "Memory", RamSummary,
              ("Gesamt", "Total", L.Dec("31,6 GB"), false), ("Steckplätze belegt", "Slots used", "2 / 4", false),
              ("Höchstausbau", "Maximum capacity", "192 GB", true), ("Speichertakt", "Memory speed", "DDR5-6000 · 3 000 MHz", false),
              ("Betriebsart", "Channel mode", "Dual-Channel", false), ("Bauform", "Form factor", "DIMM", true),
              ("Spannung (laut BIOS)", "Voltage (as reported by BIOS)", L.Dec("1,350 V"), false), ("ECC", "ECC", L.T("nein", "no"), true),
              ("Spannung der Module (min / max)", "Module voltage (min / max)", L.Dec("1,100 / 1,350 V"), true),
              ("Kanal A DIMM 1", "Channel A DIMM 1", L.Dec("16,0 GB · DDR5 6000 MT/s · Single Rank · G.Skill F5-6000J3038F16G"), true),
              ("Kanal B DIMM 1", "Channel B DIMM 1", L.Dec("16,0 GB · DDR5 6000 MT/s · Single Rank · G.Skill F5-6000J3038F16G"), true)),
            G("gpu", "Grafik", "Graphics", GpuSummary,
              ("Grafikkarte", "Graphics card", "NVIDIA GeForce RTX 4080 SUPER", false),
              ("Treiberversion (Windows)", "Driver version (Windows)", "32.0.16.2147 (28.11.2026)", true), ("Treiber", "Driver", "621.47", false),
              ("Grafikspeicher", "Video memory", L.Dec("16,0 GB · 256 Bit"), false), ("vBIOS", "vBIOS", "95.03.45.40.A5", true),
              ("PCI Express", "PCI Express", L.T("4.0 x16 (gerade 4.0 x16)", "4.0 x16 (now 4.0 x16)"), false),
              ("Leistungsgrenze", "Power limit", "320 W", false), ("Leistungsgrenze (Standard / Bereich)", "Power limit (default / range)", "320 W / 150–352 W", true),
              ("Speichertakt", "Memory clock", L.T("11 501 MHz · 23,0 Gbit/s je Pin", "11,501 MHz · 23.0 Gbps per pin"), false),
              ("Speicherbandbreite", "Memory bandwidth", "736 GB/s", false),
              ("Basistakt", "Base clock", Fmt.N0(2295) + " MHz", false),
              ("Boost-Takt", "Boost clock", L.T("2 550 MHz (laut Karte, real meist höher)", "2,550 MHz (as rated, usually higher in practice)"), false),
              ("Höchsttakt Grafik", "Max graphics clock", Fmt.N0(3105) + " MHz", true),
              ("Übertaktung (Versatz)", "Overclock (offset)", L.T("Grafik +150 MHz · Speicher +1000 MHz", "graphics +150 MHz · memory +1000 MHz"), false),
              ("Shader (CUDA-Kerne)", "Shaders (CUDA cores)", Fmt.N0(10240) + " · 80 SM", false), ("RT-Kerne / Tensor-Kerne", "RT cores / Tensor cores", "80 / 320", false),
              ("Textureinheiten (TMU)", "Texture units (TMU)", "320", true),
              ("Resizable BAR", "Resizable BAR", on, false), ("Architektur", "Architecture", "Ada Lovelace", false),
              ("CUDA-Fähigkeit", "CUDA compute capability", "8.9", true),
              ("Temperaturgrenze", "Temperature limit", L.T("drosselt ab 90 °C · Notabschaltung 98 °C", "throttles from 90 °C · emergency shutdown 98 °C"), true),
              ("Lüfter", "Fans", "3", true)),
            G("display1", "Bildschirm 1", "Display 1", "LG ULTRAGEAR 27GR95QE",
              ("Auflösung jetzt", "Current resolution", L.T("2560 × 1440 · 240 Hz · Hauptbildschirm", "2560 × 1440 · 240 Hz · primary"), false),
              ("Anschluss", "Connection", "DisplayPort", false),
              ("Höchste Bildrate bei dieser Auflösung", "Highest refresh rate at this resolution", "240 Hz", false),
              ("Größte Auflösung", "Largest resolution", "2560 × 1440", true), ("Anzeigemodi", "Display modes", L.T("31 Auflösungen", "31 resolutions"), true),
              ("Farbtiefe", "Color depth", L.T("10 Bit je Farbe · RGB", "10 bit per color · RGB"), false),
              ("HDR", "HDR", on, false), ("SDR-Helligkeit im HDR-Betrieb", "SDR brightness in HDR mode", "200 cd/m²", true),
              ("Skalierung", "Scaling", "100 %", false), ("Native Auflösung", "Native resolution", "2560 × 1440", false),
              ("Bildratenbereich (laut Monitor)", "Refresh range (as reported)", L.T("48–240 Hz · variable Bildrate (FreeSync)", "48–240 Hz · variable refresh (FreeSync)"), false),
              ("HDR-Formate", "HDR formats", "SDR · HDR10 (PQ) · HLG", false),
              ("Helligkeit (laut Monitor)", "Brightness (as reported)", L.T("bis 1 000 cd/m² · Vollbild 200 cd/m²", "up to 1,000 cd/m² · full screen 200 cd/m²"), false),
              ("Farbräume", "Color spaces", "BT.2020 RGB · BT.2020 YCC · DCI-P3", true),
              ("Größe", "Size", L.Dec("26,5″ (59 × 34 cm)"), false), ("Hersteller / Modellnummer", "Maker / model code", "GSM · 7781", true),
              ("Baujahr", "Year of manufacture", L.T("2025 (KW 9)", "2025 (week 9)"), true), ("EDID-Version", "EDID version", "1.4", true)),
            G("board", "Mainboard und Firmware", "Motherboard and firmware", Board,
              ("Mainboard", "Motherboard", Board, false), ("Revision", "Revision", "Rev 1.xx", true),
              ("BIOS", "BIOS", "American Megatrends Inc. 3287 (14.10.2026)", false), ("SMBIOS", "SMBIOS", "3.6", true),
              ("Startmodus", "Boot mode", "UEFI", true), ("Secure Boot", "Secure Boot", on, true), ("TPM", "TPM", "TPM 2.0", true)),
            G("disk", "Laufwerke", "Drives", L.T("2 Datenträger", "2 drives"),
              ("C:", "C:", L.T("Samsung SSD 990 PRO 2TB · 1,82 TB · SSD NVMe · FW 4B2QJXD7 · GPT · gesund · 41 °C", "Samsung SSD 990 PRO 2TB · 1.82 TB · SSD NVMe · FW 4B2QJXD7 · GPT · healthy · 41 °C"), false),
              ("D:", "D:", L.T("WDC WD40EFRX-68N32N0 · 3,64 TB · HDD SATA · 5400 U/min · GPT · gesund", "WDC WD40EFRX-68N32N0 · 3.64 TB · HDD SATA · 5400 rpm · GPT · healthy"), false),
              ("Partition C:", "Partition C:", L.T("Windows · NTFS · 1,21 TB frei von 1,82 TB · 33 % belegt", "Windows · NTFS · 1.21 TB free of 1.82 TB · 33 % used"), false),
              ("Partition D:", "Partition D:", L.T("Daten · NTFS · 2,10 TB frei von 3,64 TB · 42 % belegt", "Data · NTFS · 2.10 TB free of 3.64 TB · 42 % used"), false)),
            G("os", "Windows", "Windows", Os,
              ("Ausgabe", "Edition", "Windows 11 Pro", false), ("Version", "Version", "25H2", false), ("Build", "Build", "26200.7462", false),
              ("Architektur", "Architecture", "64 Bit (x64)", true), ("Auslagerungsdatei", "Page file", L.Dec("16,0 GB"), true), (".NET", ".NET", ".NET 10.0.15", true)),
            G("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "",
              ("Energiesparplan", "Power plan", L.T("Ausbalanciert", "Balanced"), false),
              ("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", on, false),
              ("Spielmodus", "Game Mode", on, false),
              ("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", L.T("aus", "off"), false),
              ("Stromversorgung", "Power source", L.T("Netzteil", "AC power"), false)),
        ];
    }

    /// <summary>WMI-Abfrage für alle Systemangaben (auch SystemDetails, Spd).</summary>
    /// <param name="seconds">Zeitlimit je Antwort: ein kaputtes WMI oder ein hängender Speicher-Anbieter hängt sonst ohne Ende</param>
    internal static IEnumerable<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2", int seconds = 5)
    {
        using var s = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(wql), new System.Management.EnumerationOptions { Timeout = TimeSpan.FromSeconds(seconds) });
        foreach (var o in s.Get()) yield return o;
    }

    private static void Try(Action a)
    {
        try { a(); }
        catch { }
    }
}
