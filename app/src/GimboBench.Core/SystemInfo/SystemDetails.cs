using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using GimboBench.Core.Bench;
using GimboBench.Core.Util;
using Microsoft.Win32;

namespace GimboBench.Core.SystemInfo;

/// <summary>
/// Ausführliche Systeminfo für die Seite „System“: alles, was Windows ohne eigenen Treiber hergibt, nach Bereichen.
/// Jeder Bereich wird für sich gelesen; was nicht geht (fehlende Rechte, alte Windows-Version), bleibt einfach weg.
/// </summary>
public static class SystemDetails
{
    /// <summary>
    /// Zeilen, die nicht ins Ergebnis gehören: Momentaufnahmen (Temperatur, Spannung und Leistung im Leerlauf, Akku; unter Last stehen
    /// sie im „Takt während der Messung“), Installationsdatum, Laufzeit und Partitionen (Laufwerksnamen).
    /// </summary>
    public static bool SkipRow(string de) =>
        SkipRows.Contains(de) || de.StartsWith("Partition ", StringComparison.Ordinal);

    private static readonly string[] SkipRows = ["Installiert am", "Laufzeit seit Start", "Prozessor-Temperatur (Tctl)", "Prozessor-Temperatur (Paket)",
        "CCD-Temperaturen", "Kernspannung (VCORE)", "Leistungsaufnahme gerade", "Ladestand", "Stromquelle", "Verbrauch jetzt"];

    /// <summary>
    /// Systemangaben zum Speichern im Ergebnis und zum Vergleichen mit anderen PCs: ohne Netzwerk, ohne Installationsdatum und Laufzeit
    /// (sagen nichts über die Leistung und verraten zu viel).
    /// </summary>
    public static List<SetupGroup> Snapshot(IEnumerable<InfoGroup> groups)
    {
        return groups.Where(g => g.Key is not ("net" or "smart"))
            .Select(g => new SetupGroup
            {
                Key = g.Key,
                De = g.De,
                En = g.En,
                Headline = g.Headline,
                Rows = g.Rows.Where(r => !SkipRow(r.De)).Select(r => new SetupRow { De = r.De, En = r.En, Value = r.Value, Advanced = r.Advanced || g.Advanced, Section = r.Section }).ToList(),
            })
            .Where(g => g.Rows.Count > 0)
            .ToList();
    }

    /// <summary>
    /// Die beim Start gelesenen Gruppen, aber Energie-Einstellungen und Bildschirme frisch: beides ändert sich ohne Neustart
    /// (Energiesparplan, Netzteil/Akku, HDR, Auflösung), und ein Ergebnis soll den Stand der Messung zeigen.
    /// </summary>
    /// <param name="gpu">getestete Karte; weicht sie von der Übersicht ab (von Hand gewählt), die Grafik-Details dieser Karte</param>
    public static List<InfoGroup> Fresh(IReadOnlyList<InfoGroup> groups, string? gpu = null)
    {
        List<InfoGroup>? displays;
        try { displays = DisplayDetails.Read(); } catch { displays = null; }
        var list = new List<InfoGroup>();
        bool displaysDone = false;
        foreach (var g in groups)
        {
            // VBS über WMI nicht neu fragen: ändert sich nur mit einem Neustart, und das hier läuft beim Speichern im Fenster-Thread
            if (g.Key == "perf") list.Add(Safe("perf", g.De, g.En, g.Headline, ng => Performance(ng, g)));
            else if (g.Key == "gpu" && !string.IsNullOrEmpty(gpu) && !string.Equals(gpu, g.Headline, StringComparison.OrdinalIgnoreCase))
                list.Add(Safe("gpu", g.De, g.En, gpu, ng => ng.Rows.AddRange(GpuRows(gpu))));
            else if (g.Key.StartsWith("display", StringComparison.Ordinal) && displays != null)
            {
                if (!displaysDone) list.AddRange(displays);
                displaysDone = true;
            }
            else list.Add(g);
        }
        if (!displaysDone && displays is { Count: > 0 }) list.InsertRange(Math.Min(3, list.Count), displays);
        return list;
    }

    public static List<InfoGroup> Read(Machine m)
    {
        var list = new List<InfoGroup>
        {
            Safe("cpu", "Prozessor", "Processor", m.CpuName, g => Cpu(m, g)),
            Safe("ram", "Arbeitsspeicher", "Memory", m.RamSummary, g => Ram(m, g)),
            Safe("gpu", "Grafik", "Graphics", m.GpuSummary, g => Gpu(m.GpuSummary, g)),
            Safe("board", "Mainboard und Firmware", "Motherboard and firmware", m.Board, Board),
            Safe("battery", "Akku", "Battery", "", Battery),
            Safe("disk", "Laufwerke", "Drives", m.Disks.Count > 0 ? L.T($"{m.Disks.Count} Datenträger", $"{m.Disks.Count} drives") : "", Disks),
            Safe("os", "Windows", "Windows", m.Os, Windows),
            Safe("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "", Performance),
            Safe("net", "Netzwerk", "Network", "", Network),
        };
        try
        {
            list.InsertRange(3, DisplayDetails.Read());
        }
        catch
        {
            // ohne Bildschirmangaben weiter
        }
        list.RemoveAll(g => g.Rows.Count == 0);
        return list;
    }

    private static InfoGroup Safe(string key, string de, string en, string headline, Action<InfoGroup> fill)
    {
        var g = new InfoGroup { Key = key, De = de, En = en, Headline = headline };
        try { fill(g); } catch { }
        return g;
    }

    // ------------------------------------------------------------------ Prozessor

    private static void Cpu(Machine m, InfoGroup g)
    {
        // mehrere Sockel (Server, VMware-VM mit 8 × 1 Kern): Kerne zusammenzählen, Angaben nur einmal
        var cpus = Machine.Query("SELECT Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, SocketDesignation, VirtualizationFirmwareEnabled, CurrentVoltage FROM Win32_Processor").ToList();
        foreach (var o in cpus.Take(1))
        {
            g.Add("Hersteller", "Manufacturer", Str(o["Manufacturer"]) switch { "AuthenticAMD" => "AMD", "GenuineIntel" => "Intel", var s => s });
            g.Add("Kerne / Threads", "Cores / threads", $"{cpus.Sum(c => Int(c["NumberOfCores"]))} / {cpus.Sum(c => Int(c["NumberOfLogicalProcessors"]))}");
            if (cpus.Count > 1) g.Add("Prozessoren", "Processors", cpus.Count.ToString());
            g.Add("Grundtakt", "Base clock", Int(o["MaxClockSpeed"]) is > 0 and var mhz ? $"{Fmt.N0(mhz)} MHz" : null);
            g.Add("Sockel", "Socket", Str(o["SocketDesignation"]));
            // Spannung laut Firmware-Tabelle (SMBIOS), in Zehntel Volt: WMI liefert sie meist schon ohne Bit 7 (z. B. 11 = 1,1 V).
            // Die echte Kernspannung unter Last kann davon abweichen.
            int cv = Int(o["CurrentVoltage"]);
            double volt = (cv & 0x80) != 0 ? (cv & 0x7F) / 10.0 : cv / 10.0;
            if (volt is > 0.3 and < 3)
                g.Add("Spannung (laut Firmware)", "Voltage (as reported by firmware)", volt.ToString("0.0", L.Culture) + " V", true);
            if (o["VirtualizationFirmwareEnabled"] is bool v) g.Add("Virtualisierung", "Virtualization", v ? L.T("aktiv", "enabled") : L.T("aus", "disabled"), true);
        }
        var id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "Identifier", "") as string;
        g.Add("Generation", "Generation", Codename(id ?? ""));
        var topo = CpuDetails.Topology();
        g.Add("Aufbau", "Layout", CpuDetails.Layout(topo));
        if (CpuDetails.PreferredCores(topo) is { Count: > 0 } pref)
            g.Add("Bevorzugte Kerne", "Preferred cores",
                L.T($"Kern {string.Join(", ", pref)} (die schnellsten, Windows belegt sie zuerst)", $"core {string.Join(", ", pref)} (the fastest, Windows uses them first)"), true);
        if (Smbios.Read() is { ExternalClockMhz: > 0 } sm)
            g.Add("Referenztakt", "Reference clock", L.T($"{sm.ExternalClockMhz} MHz (laut Firmware)", $"{sm.ExternalClockMhz} MHz (as reported by firmware)"), true);
        var sig = CpuDetails.Signature();
        if (sig.Signature != 0)
            g.Add("Familie / Modell / Stepping", "Family / model / stepping", $"{sig.Family:X}h / {sig.Model:X}h / {sig.Stepping:X} · CPUID {sig.Signature:X}", true);
        else
            g.Add("Familie / Modell / Stepping", "Family / model / stepping", id?.Replace("AMD64 ", "").Replace("Intel64 ", "").Replace("Family", L.T("Familie", "Family")), true);
        // Intel: 8 Byte, Revision in den oberen 4; AMD: 4 Byte
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "Update Revision", null) is byte[] { Length: >= 4 } rev
            && BitConverter.ToUInt32(rev, rev.Length >= 8 ? 4 : 0) is var mc and > 0)
            g.Add("Microcode", "Microcode", "0x" + mc.ToString("X"), true);
        // Caches: Win32_CacheMemory (Level 3 = L1, 4 = L2, 5 = L3), Summe über alle Kerne
        var caches = new Dictionary<int, long>();
        foreach (var o in Machine.Query("SELECT Level, InstalledSize FROM Win32_CacheMemory"))
            caches[Int(o["Level"])] = caches.GetValueOrDefault(Int(o["Level"])) + Long(o["InstalledSize"]);
        var cpuCaches = CpuDetails.Caches();
        if (cpuCaches.Count == 0 && caches.TryGetValue(3, out var l1)) g.Add("L1-Cache", "L1 cache", Fmt.Bytes(l1 * 1024.0), true);
        // Summe einer Stufe aus dem Cache-Aufbau, wenn jede Anzahl bekannt ist (sonst WMI)
        long Total(int level) => cpuCaches.Where(c => c.Level == level).ToList() is { Count: > 0 } l && l.All(c => c.Instances > 0)
            ? l.Sum(c => c.Bytes * c.Instances) : 0;
        long l2Sum = Total(2), l3Sum = Total(3);
        g.Add("L2-Cache", "L2 cache", l2Sum > 0 ? Fmt.Bytes(l2Sum) : m.L2Kb > 0 ? Fmt.Bytes(m.L2Kb * 1024.0) : caches.TryGetValue(4, out var l2) ? Fmt.Bytes(l2 * 1024.0) : null);
        g.Add("L3-Cache", "L3 cache", l3Sum > 0 ? Fmt.Bytes(l3Sum) : m.L3Kb > 0 ? Fmt.Bytes(m.L3Kb * 1024.0) : caches.TryGetValue(5, out var l3) ? Fmt.Bytes(l3 * 1024.0) : null);
        if (cpuCaches.Count > 0)
            g.Add("Cache-Aufbau", "Cache layout", string.Join(Environment.NewLine, cpuCaches.Select(c => $"L{c.Level}{c.Kind}  " + CpuDetails.Describe(c))), true);
        g.Add("Befehlssätze", "Instruction sets", string.Join(" · ", CpuDetails.Features()), true);
    }

    /// <summary>Kern-Generation aus Familie und Modell (CPUID), z. B. „Zen 3 (Vermeer)“; leer, wenn unbekannt.</summary>
    internal static string? Codename(string identifier)
    {
        var m = System.Text.RegularExpressions.Regex.Match(identifier, @"Family (\d+) Model (\d+)");
        if (!m.Success) return null;
        int fam = int.Parse(m.Groups[1].Value), model = int.Parse(m.Groups[2].Value);
        bool amd = identifier.StartsWith("AMD", StringComparison.Ordinal) || fam >= 23;
        if (amd)
            return (fam, model) switch
            {
                (23, 1) => "Zen (Summit Ridge)",
                (23, 8) => "Zen+ (Pinnacle Ridge)",
                (23, 17) => "Zen (Raven Ridge)",
                (23, 24) => "Zen+ (Picasso)",
                (23, 49) => "Zen 2 (Castle Peak / Rome)",
                (23, 96) => "Zen 2 (Renoir)",
                (23, 104) => "Zen 2 (Lucienne)",
                (23, 113) => "Zen 2 (Matisse)",
                (23, 144) => "Zen 2 (Van Gogh)",
                (25, 1) => "Zen 3 (Milan)",
                (25, 8) => "Zen 3 (Chagall)",
                (25, 33) => "Zen 3 (Vermeer)",
                (25, 68) => "Zen 3+ (Rembrandt)",
                (25, 80) => "Zen 3 (Cezanne)",
                (25, 17) => "Zen 4 (Genoa)",
                (25, 24) => "Zen 4 (Storm Peak)",
                (25, 97) => "Zen 4 (Raphael)",
                (25, 116) or (25, 120) => "Zen 4 (Phoenix)",
                (25, 117) => "Zen 4 (Hawk Point)",
                (26, 68) => "Zen 5 (Granite Ridge)",
                (26, 32) or (26, 36) => "Zen 5 (Strix Point)",
                (26, 112) => "Zen 5 (Strix Halo)",
                (26, 2) or (26, 17) => "Zen 5 (Turin)",
                (23, _) => "Zen / Zen 2",
                (25, _) => "Zen 3 / Zen 4",
                (26, _) => "Zen 5",
                _ => null,
            };
        if (fam != 6) return null;
        return model switch
        {
            94 or 78 => L.T("Skylake (6. Gen.)", "Skylake (6th gen)"),
            158 => L.T("Kaby Lake / Coffee Lake (7.–9. Gen.)", "Kaby Lake / Coffee Lake (7th–9th gen)"),
            142 => L.T("Kaby Lake / Whiskey Lake / Comet Lake (7.–10. Gen., Laptop)", "Kaby Lake / Whiskey Lake / Comet Lake (7th–10th gen, laptop)"),
            165 or 166 => L.T("Comet Lake (10. Gen.)", "Comet Lake (10th gen)"),
            126 => L.T("Ice Lake (10. Gen.)", "Ice Lake (10th gen)"),
            140 or 141 => L.T("Tiger Lake (11. Gen.)", "Tiger Lake (11th gen)"),
            167 => L.T("Rocket Lake (11. Gen.)", "Rocket Lake (11th gen)"),
            151 or 154 => L.T("Alder Lake (12. Gen.)", "Alder Lake (12th gen)"),
            183 or 191 => L.T("Raptor Lake (13./14. Gen.)", "Raptor Lake (13th/14th gen)"),
            186 => L.T("Raptor Lake (13. Gen., mobil)", "Raptor Lake (13th gen, mobile)"),
            170 or 172 => "Meteor Lake (Core Ultra 100)",
            189 => "Lunar Lake (Core Ultra 200V)",
            197 or 198 => "Arrow Lake (Core Ultra 200)",
            204 => "Panther Lake (Core Ultra 300)",
            _ => null,
        };
    }

    // ------------------------------------------------------------------ Arbeitsspeicher

    private static void Ram(Machine m, InfoGroup g)
    {
        g.Add("Gesamt", "Total", m.RamBytes > 0 ? Fmt.Bytes(m.RamBytes) : null);
        int slots = 0;
        long maxKb = 0;
        foreach (var o in Machine.Query("SELECT MemoryDevices, MaxCapacityEx, MaxCapacity FROM Win32_PhysicalMemoryArray"))
        {
            slots += Int(o["MemoryDevices"]);
            maxKb = Math.Max(maxKb, Math.Max(Long(o["MaxCapacityEx"]), Long(o["MaxCapacity"])));
        }
        var mods = Machine.Query("SELECT BankLabel, DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer, PartNumber, SMBIOSMemoryType, ConfiguredVoltage, MinVoltage, MaxVoltage, FormFactor, Attributes FROM Win32_PhysicalMemory").ToList();
        if (slots > 0) g.Add("Steckplätze belegt", "Slots used", $"{mods.Count} / {slots}");
        g.Add("Höchstausbau", "Maximum capacity", maxKb > 0 ? Fmt.Bytes(maxKb * 1024.0) : null, true);
        // Takt: tatsächlich eingestellt (MT/s) und echter Takt (die Hälfte, DDR = zwei Übertragungen je Takt)
        var cfgs = mods.Select(o => Machine.MtPerSec(Int(o["ConfiguredClockSpeed"]), Int(o["Speed"]), Int(o["SMBIOSMemoryType"]))).Where(x => x > 0).ToList();
        var rateds = mods.Select(o => Int(o["Speed"])).Where(x => x > 0).ToList();
        var memType = mods.Select(o => Machine.MemoryTypeName(Int(o["SMBIOSMemoryType"]))).FirstOrDefault(x => x.Length > 0) ?? "";
        if (cfgs.Count > 0)
        {
            int run = cfgs.Min();
            g.Add("Speichertakt", "Memory speed", $"{memType}-{run}".TrimStart('-') + $" · {Fmt.N0(run / 2)} MHz");
            if (rateds.Count > 0 && rateds.Min() > run)
                g.Add("Nenntakt der Module", "Rated module speed", L.T($"{rateds.Min()} MT/s – läuft langsamer (XMP/EXPO aus?)", $"{rateds.Min()} MT/s – running slower (XMP/EXPO off?)"));
        }
        var volts = mods.Select(o => Int(o["ConfiguredVoltage"])).Where(v => v > 0).Distinct().ToList();
        var channels = mods.Select(o => Channel(Str(o["BankLabel"]), Str(o["DeviceLocator"]))).Where(c => c.Length > 0).Distinct().Count();
        // verlöteter LPDDR meldet jeden schmalen Kanal einzeln („8 Channel“): dort keine Betriebsart
        if (channels > 0 && !memType.StartsWith("LP", StringComparison.Ordinal))
            g.Add("Betriebsart", "Channel mode", channels switch
            {
                1 => L.T("Single-Channel (ein Kanal, halbe Bandbreite)", "single channel (half the bandwidth)"),
                2 => "Dual-Channel",
                3 => "Triple-Channel",
                4 => "Quad-Channel",
                _ => $"{channels} Channel",
            });
        var parts = mods.Select(o => Str(o["PartNumber"])).Where(x => x.Length > 0).Distinct().ToList();
        if (parts.Count > 1)
            g.Add("Bestückung", "Population", L.T($"{parts.Count} verschiedene Modelle gemischt (kann Takt und Timings begrenzen)", $"{parts.Count} different kits mixed (may limit speed and timings)"), true);
        var forms = mods.Select(o => Int(o["FormFactor"]) switch { 8 => "DIMM", 12 => "SO-DIMM", _ => "" }).Where(f => f.Length > 0).Distinct().ToList();
        if (forms.Count > 0) g.Add("Bauform", "Form factor", string.Join(" / ", forms), true);
        if (volts.Count > 0) g.Add("Spannung (laut BIOS)", "Voltage (as reported by BIOS)", string.Join(" / ", volts.Select(v => (v / 1000.0).ToString("0.000", L.Culture) + " V")));
        var sm2 = Smbios.Read();
        if (sm2 is { Modules.Count: > 0 })
        {
            bool ecc = sm2.Modules.Any(x => x.TotalWidth > x.DataWidth && x.DataWidth > 0 && x.TotalWidth != 0xFFFF); // 0xFFFF = unbekannt
            g.Add("ECC", "ECC", ecc ? L.T("aktiv (Fehlerkorrektur)", "active (error correction)") : L.T("nein", "no"), true);
        }
        var vmin = mods.Select(o => Int(o["MinVoltage"])).Where(v => v > 0).DefaultIfEmpty(0).Min();
        var vmax = mods.Select(o => Int(o["MaxVoltage"])).Where(v => v > 0).DefaultIfEmpty(0).Max();
        if (vmin > 0 && vmax > 0)
            g.Add("Spannung der Module (min / max)", "Module voltage (min / max)", $"{(vmin / 1000.0).ToString("0.000", L.Culture)} / {(vmax / 1000.0).ToString("0.000", L.Culture)} V", true);
        foreach (var o in mods)
        {
            int rated = Int(o["Speed"]), cfg = Machine.MtPerSec(Int(o["ConfiguredClockSpeed"]), rated, Int(o["SMBIOSMemoryType"]));
            var slot = (Str(o["BankLabel"]).Replace("P0 ", "") + " " + Str(o["DeviceLocator"])).Trim();
            // Zeilenname fest je Sprache (nicht nach der gerade eingestellten), damit der Vergleich Läufe beider Sprachen zuordnet
            string slotDe = slot.Replace("CHANNEL", "Kanal"), slotEn = slot.Replace("CHANNEL", "Channel");
            var maker = Str(o["Manufacturer"]);
            var smMod = sm2?.Modules.FirstOrDefault(x => x.Locator == Str(o["DeviceLocator"]) && x.Bank == Str(o["BankLabel"]));
            if (maker.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || maker.StartsWith("0000", StringComparison.Ordinal) || System.Text.RegularExpressions.Regex.IsMatch(maker, "^[0-9A-Fa-f]{4}$"))
                maker = (smMod is { } sx ? Smbios.Jedec(sx.MakerId) : null) ?? Smbios.MakerFromPart(Str(o["PartNumber"])) ?? "";
            var type = Machine.MemoryTypeName(Int(o["SMBIOSMemoryType"]));
            var speed = cfg > 0 ? $"{cfg} MT/s" + (rated > cfg ? L.T($" (Modul {rated})", $" (module {rated})") : "") : rated > 0 ? $"{rated} MT/s" : "";
            var rank = (Int(o["Attributes"]) is > 0 and var at ? at : smMod?.Rank ?? 0) switch { 1 => "Single Rank", 2 => "Dual Rank", 4 => "Quad Rank", _ => "" };
            g.Add(slotDe, slotEn, string.Join(" · ", new[] { Fmt.Bytes(Long(o["Capacity"])), $"{type} {speed}".Trim(), rank, $"{maker} {Str(o["PartNumber"])}".Trim() }.Where(x => x.Length > 0)), true);
        }
    }

    /// <summary>
    /// Kanal eines Speichermoduls aus Bank- oder Steckplatzname („P0 CHANNEL A“, „DIMM_A1“, „ChannelB-DIMM0“).
    /// Intel ab der 12. Generation zählt je Speichercontroller neu („Controller0-ChannelA“, „Controller1-ChannelA“): der Controller gehört dazu.
    /// </summary>
    internal static string Channel(string bank, string locator)
    {
        var ctrl = System.Text.RegularExpressions.Regex.Match(bank + " " + locator, @"Controller\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        string prefix = ctrl.Success ? ctrl.Groups[1].Value + ":" : "";
        foreach (var text in new[] { bank, locator })
        {
            var m = System.Text.RegularExpressions.Regex.Match(text, @"CHANNEL\s*([A-H])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return prefix + m.Groups[1].Value.ToUpperInvariant();
        }
        var d = System.Text.RegularExpressions.Regex.Match(locator, @"(?:DIMM|SLOT)[\s_-]*([A-H])\d", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return d.Success ? d.Groups[1].Value.ToUpperInvariant() : "";
    }

    // ------------------------------------------------------------------ Grafik

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<InfoRow>> GpuCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Angaben zu einer getesteten Karte, die nicht die der Übersicht ist, vorab im Hintergrund lesen:
    /// <see cref="Fresh"/> läuft beim Speichern im Fenster-Thread, WMI und NVML ließen das Fenster dort stocken.</summary>
    public static void PrefetchGpu(string? tested)
    {
        // nur vorab: hängt WMI gerade, liest Fresh beim Speichern wie früher selbst (und fängt den Fehler dort ab), der Test läuft trotzdem
        if (string.IsNullOrEmpty(tested)) return;
        try { GpuRows(tested); } catch { }
    }

    /// <summary>Treiber und Speicher ändern sich nicht während einer Sitzung: je Karte einmal lesen.</summary>
    private static List<InfoRow> GpuRows(string tested) => GpuCache.GetOrAdd(tested, t =>
    {
        var g = new InfoGroup { Key = "gpu" };
        Gpu(t, g);
        return g.Rows;
    });

    private static void Gpu(string tested, InfoGroup g)
    {
        int i = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in Machine.Query("SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController"))
        {
            var n = Str(o["Name"]);
            if (!Machine.RealGpu(n)) continue;
            i++;
            names.Add(n);
            var prefix = i > 1 ? $" {i}" : "";
            g.Add("Grafikkarte" + prefix, "Graphics card" + prefix, n);
            var date = Str(o["DriverDate"]);
            g.Add("Treiberversion (Windows)" + prefix, "Driver version (Windows)" + prefix,
                Str(o["DriverVersion"]) + Fmt.WmiDate(date), true);
        }
        // nur für eine NVIDIA-Karte, und dann genau die getestete: NVML öffnet bei einer einzigen NVIDIA-Karte sonst diese auch für
        // die Prozessor-Grafik daneben, bei mehreren die erste am PCI-Bus (oft die kleine für den zweiten Bildschirm)
        using var nv = tested.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ? Sensors.Nvml.TryOpen(tested) : null;
        if (nv != null)
            foreach (var (de, en, v, adv) in nv.Details()) g.Add(de, en, v, adv);
        else
        {
            // nur erkannte Karten: Treiber-Einträge ausgebauter Karten bleiben in der Registry stehen (passt kein Name, alle zeigen)
            var vm = VideoMemory().ToList();
            if (vm.Any(v => names.Contains(v.Name))) vm = vm.Where(v => names.Contains(v.Name)).ToList();
            foreach (var (name, bytes) in vm)
                g.Add("Grafikspeicher" + (i > 1 ? $" ({name})" : ""), "Video memory" + (i > 1 ? $" ({name})" : ""), Fmt.Bytes(bytes));
        }
    }

    /// <summary>Grafikspeicher je Karte aus dem Treiber-Eintrag (Win32_VideoController meldet höchstens 4 GB).</summary>
    internal static IEnumerable<(string Name, long Bytes)> VideoMemory()
    {
        using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        if (cls == null) yield break;
        foreach (var sub in cls.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)))
        {
            using var k = cls.OpenSubKey(sub);
            if (k?.GetValue("HardwareInformation.qwMemorySize") is long q && q > 0)
                yield return (k.GetValue("DriverDesc") as string ?? "", q);
        }
    }

    // ------------------------------------------------------------------ Mainboard und Firmware

    private static void Board(InfoGroup g)
    {
        foreach (var o in Machine.Query("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
        {
            var sys = $"{Str(o["Manufacturer"])} {Str(o["Model"])}".Trim();
            if (!sys.Contains("To Be Filled", StringComparison.OrdinalIgnoreCase) && !sys.Contains("System Product", StringComparison.OrdinalIgnoreCase)
                && !sys.Contains("Default string", StringComparison.OrdinalIgnoreCase))
                g.Add("System", "System", sys, true);
        }
        foreach (var o in Machine.Query("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
        {
            g.Add("Mainboard", "Motherboard", $"{Str(o["Manufacturer"])} {Str(o["Product"])}".Trim());
            var ver = Str(o["Version"]);
            if (ver.Length > 0 && !ver.Contains("Default", StringComparison.OrdinalIgnoreCase) && ver != "x.x") g.Add("Revision", "Revision", ver, true);
        }
        foreach (var o in Machine.Query("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate, SMBIOSMajorVersion, SMBIOSMinorVersion FROM Win32_BIOS"))
        {
            var date = Str(o["ReleaseDate"]);
            g.Add("BIOS", "BIOS", $"{Str(o["Manufacturer"])} {Str(o["SMBIOSBIOSVersion"])}".Trim() + Fmt.WmiDate(date));
            g.Add("SMBIOS", "SMBIOS", $"{Int(o["SMBIOSMajorVersion"])}.{Int(o["SMBIOSMinorVersion"])}", true);
        }
        if (GetFirmwareType(out var fw)) g.Add("Startmodus", "Boot mode", fw == 2 ? "UEFI" : fw == 1 ? "Legacy (BIOS)" : null, true);
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null) is int sb)
            g.Add("Secure Boot", "Secure Boot", sb == 1 ? L.T("an", "on") : L.T("aus", "off"), true);
        try
        {
            foreach (var o in Machine.Query("SELECT SpecVersion, IsEnabled_InitialValue FROM Win32_Tpm", @"root\cimv2\Security\MicrosoftTpm"))
                g.Add("TPM", "TPM", Str(o["SpecVersion"]).Split(',').FirstOrDefault() is { Length: > 0 } v ? "TPM " + v.Trim() : L.T("vorhanden", "present"), true);
        }
        catch
        {
            // nur mit Administratorrechten lesbar
        }
    }

    // ------------------------------------------------------------------ Laufwerke

    private static void Disks(InfoGroup g)
    {
        const string ns = Machine.StorageNs;
        // jede Abfrage für sich: fällt der Speicher-Anbieter aus, bleiben die übrigen Angaben
        var letters = Machine.DriveLetters(30);
        var styles = new Dictionary<int, string>();
        try
        {
            foreach (var d in Machine.Query("SELECT Number, PartitionStyle FROM MSFT_Disk", ns, 30)) styles[Int(d["Number"])] = Int(d["PartitionStyle"]) switch { 1 => "MBR", 2 => "GPT", _ => "" };
        }
        catch
        {
        }
        // Temperatur und Abnutzung: nur auf manchen Systemen ohne Administratorrechte lesbar
        var reliability = new Dictionary<string, (int Temp, int Wear)>();
        try
        {
            foreach (var o in Machine.Query("SELECT DeviceId, Temperature, Wear FROM MSFT_StorageReliabilityCounter", ns, 30)) reliability[Str(o["DeviceId"])] = (Int(o["Temperature"]), Int(o["Wear"]));
        }
        catch
        {
        }
        var rows = new List<(string Key, string Text)>();
        try
        {
            foreach (var o in Machine.Query("SELECT DeviceId, FriendlyName, Size, MediaType, BusType, FirmwareVersion, HealthStatus, SpindleSpeed FROM MSFT_PhysicalDisk", ns, 30))
            {
                if (Machine.DiskKind(Int(o["MediaType"]), Int(o["BusType"])) is not var (media, bus)) continue;
                int num = Int(o["DeviceId"]);
                letters.TryGetValue(num, out var l);
                var parts = new List<string> { Str(o["FriendlyName"]), Fmt.Bytes(Long(o["Size"])), $"{media} {bus}".Trim() };
                var fwv = Str(o["FirmwareVersion"]);
                if (fwv.Length > 0) parts.Add("FW " + fwv);
                if (Long(o["SpindleSpeed"]) is > 0 and < 100000 and var rpm) parts.Add($"{rpm} U/min".Replace("U/min", L.T("U/min", "rpm")));
                if (styles.TryGetValue(num, out var st) && st.Length > 0) parts.Add(st);
                parts.Add(Int(o["HealthStatus"]) switch { 0 => L.T("gesund", "healthy"), 1 => L.T("Warnung", "warning"), 2 => L.T("fehlerhaft", "unhealthy"), _ => "" });
                if (reliability.TryGetValue(num.ToString(), out var rel))
                {
                    if (rel.Temp > 0) parts.Add($"{rel.Temp} °C");
                    if (rel.Wear > 0) parts.Add(L.T($"Abnutzung {rel.Wear} %", $"wear {rel.Wear} %"));
                }
                var key = l is null ? "~" + num.ToString("00") : string.Join(" ", l.OrderBy(x => x));
                rows.Add((key, string.Join(" · ", parts.Where(p => p.Length > 0))));
            }
        }
        catch
        {
            // ohne Angaben zu den Datenträgern weiter, die Partitionen kommen trotzdem
        }
        foreach (var (k, t) in rows.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            string nameDe = k[0] == '~' ? $"Datenträger {int.Parse(k[1..])}" : k, nameEn = k[0] == '~' ? $"Disk {int.Parse(k[1..])}" : k;
            g.Add(nameDe, nameEn, t);
        }
        // Partitionen mit Dateisystem und Füllstand (nicht im gespeicherten Ergebnis)
        foreach (var o in Machine.Query("SELECT DeviceID, VolumeName, FileSystem, Size, FreeSpace FROM Win32_LogicalDisk WHERE DriveType = 3"))
        {
            long size = Long(o["Size"]), free = Long(o["FreeSpace"]);
            if (size <= 0) continue;
            var label = Str(o["VolumeName"]);
            var id = Str(o["DeviceID"]);
            g.Add($"Partition {id}", $"Partition {id}",
                string.Join(" · ", new[] { label, Str(o["FileSystem"]), L.T($"{Fmt.Bytes(free)} frei von {Fmt.Bytes(size)}", $"{Fmt.Bytes(free)} free of {Fmt.Bytes(size)}"), L.T($"{(size - free) * 100 / size} % belegt", $"{(size - free) * 100 / size} % used") }.Where(x => x.Length > 0)));
        }
    }

    // ------------------------------------------------------------------ Windows

    private static void Windows(InfoGroup g)
    {
        const string k = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        var name = Registry.GetValue(k, "ProductName", "") as string ?? "Windows";
        var build = Registry.GetValue(k, "CurrentBuildNumber", "") as string ?? "";
        var ubr = Registry.GetValue(k, "UBR", null) is int u ? "." + u : "";
        if (int.TryParse(build, out var b) && b >= 22000) name = name.Replace("Windows 10", "Windows 11");
        g.Add("Ausgabe", "Edition", name);
        g.Add("Version", "Version", Registry.GetValue(k, "DisplayVersion", "") as string);
        g.Add("Build", "Build", build + ubr);
        g.Add("Architektur", "Architecture", RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant() == "x64" ? "64 Bit (x64)" : RuntimeInformation.OSArchitecture.ToString(), true);
        if (Registry.GetValue(k, "InstallDate", null) is int inst)
            g.Add("Installiert am", "Installed on", DateTimeOffset.FromUnixTimeSeconds(inst).LocalDateTime.ToString(L.T("dd.MM.yyyy", "dd MMM yyyy"), L.Culture), true);
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        g.Add("Laufzeit seit Start", "Uptime", up.TotalDays >= 1 ? L.T($"{(int)up.TotalDays} T {up.Hours} h", $"{(int)up.TotalDays} d {up.Hours} h") : $"{up.Hours} h {up.Minutes} min", true);
        foreach (var o in Machine.Query("SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
            g.Add("Auslagerungsdatei", "Page file", Fmt.Bytes(Long(o["AllocatedBaseSize"]) * 1048576.0), true);
        g.Add(".NET", ".NET", RuntimeInformation.FrameworkDescription, true);
    }

    // ------------------------------------------------------------------ Einstellungen, die Messwerte verändern

    private static void Performance(InfoGroup g) => Performance(g, null);

    private static void Performance(InfoGroup g, InfoGroup? old)
    {
        g.Add("Energiesparplan", "Power plan", PowerPlan());
        DisplayDetails.WindowsGraphics(g);
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", null) is int hags)
            g.Add("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", hags == 2 ? L.T("an", "on") : L.T("aus", "off"));
        var gm = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled", null);
        g.Add("Spielmodus", "Game Mode", gm is int v && v == 0 ? L.T("aus", "off") : L.T("an", "on"));
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", null) is int hvci)
            g.Add("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", hvci == 1 ? L.T("an (kostet etwas Leistung)", "on (costs some performance)") : L.T("aus", "off"));
        if (old?.Rows.FirstOrDefault(r => r.De == "Virtualisierungsbasierte Sicherheit") is { } vbs) g.Rows.Add(vbs);
        else try
        {
            foreach (var o in Machine.Query("SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard"))
                g.Add("Virtualisierungsbasierte Sicherheit", "Virtualization-based security", Int(o["VirtualizationBasedSecurityStatus"]) == 2 ? L.T("läuft", "running") : L.T("aus", "off"));
        }
        catch
        {
        }
        if (GetSystemPowerStatus(out var ps) && ps.AcLineStatus != 255)
            // ohne Ladestand: er steht in jedem Ergebnis und machte Läufe desselben Laptops sonst scheinbar verschieden
            g.Add("Stromversorgung", "Power source", ps.AcLineStatus == 1 ? L.T("Netzteil", "AC power") : L.T("Akku", "battery"));
    }

    private static string? PowerPlan()
    {
        if (PowerGetActiveScheme(0, out var guidPtr) != 0) return null;
        try
        {
            uint size = 0;
            PowerReadFriendlyName(0, guidPtr, 0, 0, 0, ref size);
            if (size == 0) return null;
            var buf = Marshal.AllocHGlobal((int)size);
            try
            {
                return PowerReadFriendlyName(0, guidPtr, 0, 0, buf, ref size) == 0 ? Marshal.PtrToStringUni(buf) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        finally
        {
            LocalFree(guidPtr);
        }
    }

    // ------------------------------------------------------------------ Akku (Laptops)

    /// <summary>Akku laut Windows (ACPI): Kapazität neu und jetzt, daraus der Zustand, Ladezyklen, Ladestand und Entladung.</summary>
    private static void Battery(InfoGroup g)
    {
        // einzelne Klassen fehlen je nach Gerät; Desktop-PCs haben keine, dann bleibt die Gruppe leer und verschwindet
        static List<ManagementBaseObject> Wmi(string wql)
        {
            try { return Machine.Query(wql, @"root\wmi").ToList(); } catch { return []; }
        }
        var info = Wmi("SELECT InstanceName, DesignedCapacity, DeviceName, ManufactureName FROM BatteryStaticData");
        if (info.Count == 0) return;
        var full = Wmi("SELECT InstanceName, FullChargedCapacity FROM BatteryFullChargedCapacity").ToDictionary(o => Str(o["InstanceName"]), o => Long(o["FullChargedCapacity"]));
        var cycles = Wmi("SELECT InstanceName, CycleCount FROM BatteryCycleCount").ToDictionary(o => Str(o["InstanceName"]), o => Long(o["CycleCount"]));
        var status = Wmi("SELECT InstanceName, RemainingCapacity, DischargeRate, PowerOnline FROM BatteryStatus").ToDictionary(o => Str(o["InstanceName"]), o => o);
        string Wh(long mwh) => (mwh / 1000.0).ToString("0.0", L.Culture) + " Wh";
        foreach (var o in info)
        {
            string id = Str(o["InstanceName"]);
            string? section = info.Count > 1 ? Str(o["DeviceName"]) : null;
            long design = Long(o["DesignedCapacity"]), now = full.GetValueOrDefault(id);
            g.Add("Akku", "Battery", $"{Str(o["ManufactureName"])} {Str(o["DeviceName"])}", section: section);
            if (design > 0) g.Add("Kapazität neu", "Design capacity", Wh(design), section: section);
            if (now > 0) g.Add("Kapazität jetzt", "Full charge capacity", Wh(now), section: section);
            if (design > 0 && now > 0 && now / (double)design is > 0.2 and < 1.3 and var health)
            {
                g.Add("Zustand", "Health", L.T($"{health * 100:0} % der ursprünglichen Kapazität", $"{health * 100:0} % of the original capacity"), section: section);
                g.Headline = L.T($"Zustand {health * 100:0} %", $"Health {health * 100:0} %");
            }
            if (cycles.GetValueOrDefault(id) is > 0 and < 100000 and var c) g.Add("Ladezyklen", "Charge cycles", Fmt.N0(c), section: section);
            if (status.TryGetValue(id, out var s))
            {
                long rest = Long(s["RemainingCapacity"]), rate = Long(s["DischargeRate"]);
                if (now > 0 && rest is > 0 && rest <= now * 1.05) g.Add("Ladestand", "Charge", $"{Math.Min(100, rest * 100.0 / now):0} %", section: section);
                bool plugged = s["PowerOnline"] is true;
                g.Add("Stromquelle", "Power source", plugged ? L.T("Netzteil", "Power adapter") : L.T("Akku", "Battery"), section: section);
                if (!plugged && rate is > 0 and < 500000) g.Add("Verbrauch jetzt", "Draw right now", (rate / 1000.0).ToString("0.0", L.Culture) + " W", section: section);
            }
        }
    }

    private static void Network(InfoGroup g)
    {
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                     .Where(n => !n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) && !n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase))
                     // Filtertreiber (WFP, QoS) erscheinen als eigene Schnittstellen; nur echte, verbundene Adapter
                     .Where(n => !n.Description.Contains("Filter", StringComparison.OrdinalIgnoreCase) && !n.Description.Contains("Scheduler", StringComparison.OrdinalIgnoreCase))
                     .Where(n => n.GetIPProperties().GatewayAddresses.Count > 0)
                     .DistinctBy(n => n.Description))
        {
            var speed = n.Speed > 0 ? (n.Speed >= 1_000_000_000 ? $"{n.Speed / 1e9:0.#} Gbit/s" : $"{n.Speed / 1e6:0} Mbit/s") : "";
            var kind = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "WLAN" : n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : "";
            g.Add(kind.Length > 0 ? kind : n.Name, kind.Length > 0 ? kind : n.Name, $"{n.Description} · {speed}".TrimEnd(' ', '·'));
        }
    }

    // ------------------------------------------------------------------ Hilfen


    private static string Str(object? o) => o?.ToString()?.Trim() ?? "";

    private static int Int(object? o) => o is null ? 0 : int.TryParse(o.ToString(), out var v) ? v : 0;

    private static long Long(object? o) => o is null ? 0 : long.TryParse(o.ToString(), out var v) ? v : 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetFirmwareType(out int type);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus s);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(nint root, out nint guid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(nint root, nint scheme, nint sub, nint setting, nint buffer, ref uint size);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint p);
}
