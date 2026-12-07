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
    /// Systemangaben zum Speichern im Ergebnis und zum Vergleichen mit anderen PCs: ohne Netzwerk, ohne Installationsdatum und Laufzeit
    /// (sagen nichts über die Leistung und verraten zu viel).
    /// </summary>
    public static List<SetupGroup> Snapshot(IEnumerable<InfoGroup> groups)
    {
        string[] skipRows = ["Installiert am", "Laufzeit seit Start"];
        return groups.Where(g => g.Key != "net")
            .Select(g => new SetupGroup
            {
                Key = g.Key,
                De = g.De,
                En = g.En,
                Headline = g.Headline,
                Rows = g.Rows.Where(r => !skipRows.Contains(r.De)).Select(r => new SetupRow { De = r.De, En = r.En, Value = r.Value }).ToList(),
            })
            .Where(g => g.Rows.Count > 0)
            .ToList();
    }

    public static List<InfoGroup> Read(Machine m)
    {
        var list = new List<InfoGroup>
        {
            Safe("cpu", "Prozessor", "Processor", m.CpuName, g => Cpu(m, g)),
            Safe("ram", "Arbeitsspeicher", "Memory", m.RamSummary, g => Ram(m, g)),
            Safe("gpu", "Grafik", "Graphics", m.GpuSummary, Gpu),
            Safe("display", "Bildschirme", "Displays", "", Displays),
            Safe("board", "Mainboard und Firmware", "Motherboard and firmware", m.Board, Board),
            Safe("disk", "Laufwerke", "Drives", m.Disks.Count > 0 ? L.T($"{m.Disks.Count} Datenträger", $"{m.Disks.Count} drives") : "", Disks),
            Safe("os", "Windows", "Windows", m.Os, Windows),
            Safe("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "", Performance),
            Safe("net", "Netzwerk", "Network", "", Network),
        };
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
        foreach (var o in Query("SELECT Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, SocketDesignation, VirtualizationFirmwareEnabled, Architecture FROM Win32_Processor"))
        {
            g.Add("Hersteller", "Manufacturer", Str(o["Manufacturer"]) switch { "AuthenticAMD" => "AMD", "GenuineIntel" => "Intel", var s => s });
            g.Add("Kerne / Threads", "Cores / threads", $"{Int(o["NumberOfCores"])} / {Int(o["NumberOfLogicalProcessors"])}");
            g.Add("Grundtakt", "Base clock", Int(o["MaxClockSpeed"]) is > 0 and var mhz ? $"{Fmt.N0(mhz)} MHz" : null);
            g.Add("Sockel", "Socket", Str(o["SocketDesignation"]));
            if (o["VirtualizationFirmwareEnabled"] is bool v) g.Add("Virtualisierung", "Virtualization", v ? L.T("aktiv", "enabled") : L.T("aus", "disabled"));
        }
        var id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "Identifier", "") as string;
        g.Add("Familie / Modell / Stepping", "Family / model / stepping", id?.Replace("AMD64 ", "").Replace("Intel64 ", "").Replace("Family", L.T("Familie", "Family")));
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "Update Revision", null) is byte[] { Length: >= 8 } rev)
            g.Add("Microcode", "Microcode", "0x" + BitConverter.ToUInt32(rev, 4).ToString("X"));
        // Caches: Win32_CacheMemory (Level 3 = L1, 4 = L2, 5 = L3), Summe über alle Kerne
        var caches = new Dictionary<int, long>();
        foreach (var o in Query("SELECT Level, InstalledSize FROM Win32_CacheMemory"))
            caches[Int(o["Level"])] = caches.GetValueOrDefault(Int(o["Level"])) + Long(o["InstalledSize"]);
        if (caches.TryGetValue(3, out var l1)) g.Add("L1-Cache", "L1 cache", Fmt.Bytes(l1 * 1024.0));
        g.Add("L2-Cache", "L2 cache", m.L2Kb > 0 ? Fmt.Bytes(m.L2Kb * 1024.0) : caches.TryGetValue(4, out var l2) ? Fmt.Bytes(l2 * 1024.0) : null);
        g.Add("L3-Cache", "L3 cache", m.L3Kb > 0 ? Fmt.Bytes(m.L3Kb * 1024.0) : caches.TryGetValue(5, out var l3) ? Fmt.Bytes(l3 * 1024.0) : null);
        var f = new List<string>();
        void F(bool on, string name)
        {
            if (on) f.Add(name);
        }
        F(Sse3.IsSupported, "SSE3");
        F(Ssse3.IsSupported, "SSSE3");
        F(Sse41.IsSupported, "SSE4.1");
        F(Sse42.IsSupported, "SSE4.2");
        F(Avx.IsSupported, "AVX");
        F(Avx2.IsSupported, "AVX2");
        F(Fma.IsSupported, "FMA3");
        F(Avx512F.IsSupported, "AVX-512");
        F(Avx10v1.IsSupported, "AVX10.1");
        F(AvxVnni.IsSupported, "AVX-VNNI");
        F(System.Runtime.Intrinsics.X86.Aes.IsSupported, "AES-NI");
        F(Pclmulqdq.IsSupported, "CLMUL");
        F(Bmi1.IsSupported, "BMI1");
        F(Bmi2.IsSupported, "BMI2");
        F(Popcnt.IsSupported, "POPCNT");
        F(Lzcnt.IsSupported, "LZCNT");
        g.Add("Befehlssätze", "Instruction sets", string.Join(" · ", f));
    }

    // ------------------------------------------------------------------ Arbeitsspeicher

    private static void Ram(Machine m, InfoGroup g)
    {
        g.Add("Gesamt", "Total", m.RamBytes > 0 ? Fmt.Bytes(m.RamBytes) : null);
        int slots = 0;
        long maxKb = 0;
        foreach (var o in Query("SELECT MemoryDevices, MaxCapacityEx, MaxCapacity FROM Win32_PhysicalMemoryArray"))
        {
            slots += Int(o["MemoryDevices"]);
            maxKb = Math.Max(maxKb, Math.Max(Long(o["MaxCapacityEx"]), Long(o["MaxCapacity"])));
        }
        var mods = Query("SELECT BankLabel, DeviceLocator, Capacity, ConfiguredClockSpeed, Speed, Manufacturer, PartNumber, SMBIOSMemoryType, ConfiguredVoltage, FormFactor, DataWidth FROM Win32_PhysicalMemory").ToList();
        if (slots > 0) g.Add("Steckplätze belegt", "Slots used", $"{mods.Count} / {slots}");
        g.Add("Höchstausbau", "Maximum capacity", maxKb > 0 ? Fmt.Bytes(maxKb * 1024.0) : null);
        var volts = mods.Select(o => Int(o["ConfiguredVoltage"])).Where(v => v > 0).Distinct().ToList();
        if (volts.Count > 0) g.Add("Spannung", "Voltage", string.Join(" / ", volts.Select(v => (v / 1000.0).ToString("0.000", L.Culture) + " V")));
        foreach (var o in mods)
        {
            int cfg = Int(o["ConfiguredClockSpeed"]), rated = Int(o["Speed"]);
            var slot = (Str(o["BankLabel"]).Replace("P0 ", "").Replace("CHANNEL", L.T("Kanal", "Channel")) + " " + Str(o["DeviceLocator"])).Trim();
            var maker = Str(o["Manufacturer"]);
            if (maker.Equals("Unknown", StringComparison.OrdinalIgnoreCase) || maker.StartsWith("0000", StringComparison.Ordinal)) maker = "";
            var type = Int(o["SMBIOSMemoryType"]) switch { 20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", 35 => "LPDDR5", _ => "" };
            var speed = cfg > 0 ? $"{cfg} MT/s" + (rated > cfg ? L.T($" (Modul {rated})", $" (module {rated})") : "") : rated > 0 ? $"{rated} MT/s" : "";
            g.Add(slot, slot, string.Join(" · ", new[] { Fmt.Bytes(Long(o["Capacity"])), $"{type} {speed}".Trim(), $"{maker} {Str(o["PartNumber"])}".Trim() }.Where(x => x.Length > 0)));
        }
    }

    // ------------------------------------------------------------------ Grafik

    private static void Gpu(InfoGroup g)
    {
        int i = 0;
        foreach (var o in Query("SELECT Name, AdapterRAM, DriverVersion, DriverDate, VideoProcessor, CurrentHorizontalResolution FROM Win32_VideoController"))
        {
            var n = Str(o["Name"]);
            if (n.Length == 0 || n.Contains("Basic", StringComparison.OrdinalIgnoreCase) || n.Contains("Virtual", StringComparison.OrdinalIgnoreCase)) continue;
            i++;
            var prefix = i > 1 ? $" {i}" : "";
            g.Add(L.T("Grafikkarte", "Graphics card") + prefix, L.T("Grafikkarte", "Graphics card") + prefix, n);
            var date = Str(o["DriverDate"]);
            g.Add("Treiberversion (Windows)" + prefix, "Driver version (Windows)" + prefix,
                Str(o["DriverVersion"]) + (date.Length >= 8 ? $" ({date[6..8]}.{date[4..6]}.{date[..4]})" : ""));
        }
        using var nv = Sensors.Nvml.TryOpen();
        if (nv != null)
            foreach (var (de, en, v) in nv.Details()) g.Add(de, en, v);
    }

    // ------------------------------------------------------------------ Bildschirme

    private static void Displays(InfoGroup g)
    {
        var names = new List<string>();
        try
        {
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT UserFriendlyName, ManufacturerName FROM WmiMonitorID");
            foreach (ManagementObject o in s.Get())
            {
                var name = Decode(o["UserFriendlyName"] as ushort[]);
                var maker = Decode(o["ManufacturerName"] as ushort[]);
                names.Add(name.Length > 0 ? name : maker);
            }
        }
        catch
        {
        }
        var dd = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        int shown = 0;
        for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++, dd.Size = Marshal.SizeOf<DisplayDevice>())
        {
            if ((dd.StateFlags & 1) == 0) continue; // nicht am Desktop
            var mode = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
            if (!EnumDisplaySettings(dd.DeviceName, -1, ref mode)) continue;
            var label = shown < names.Count && names[shown].Length > 0 ? names[shown] : L.T($"Bildschirm {shown + 1}", $"Display {shown + 1}");
            bool primary = (dd.StateFlags & 4) != 0;
            g.Add(label, label, $"{mode.PelsWidth} × {mode.PelsHeight} · {mode.DisplayFrequency} Hz · {mode.BitsPerPel} Bit" + (primary ? L.T(" · Hauptbildschirm", " · primary") : ""));
            shown++;
        }
        if (shown > 0) g.Headline = L.T($"{shown} angeschlossen", $"{shown} connected");
    }

    private static string Decode(ushort[]? a) => a == null ? "" : new string(a.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();

    // ------------------------------------------------------------------ Mainboard und Firmware

    private static void Board(InfoGroup g)
    {
        foreach (var o in Query("SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
        {
            var sys = $"{Str(o["Manufacturer"])} {Str(o["Model"])}".Trim();
            if (!sys.Contains("To Be Filled", StringComparison.OrdinalIgnoreCase) && !sys.Contains("System Product", StringComparison.OrdinalIgnoreCase))
                g.Add("System", "System", sys);
        }
        foreach (var o in Query("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
        {
            g.Add("Mainboard", "Motherboard", $"{Str(o["Manufacturer"])} {Str(o["Product"])}".Trim());
            var ver = Str(o["Version"]);
            if (ver.Length > 0 && !ver.Contains("Default", StringComparison.OrdinalIgnoreCase) && ver != "x.x") g.Add("Revision", "Revision", ver);
        }
        foreach (var o in Query("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate, SMBIOSMajorVersion, SMBIOSMinorVersion FROM Win32_BIOS"))
        {
            var date = Str(o["ReleaseDate"]);
            g.Add("BIOS", "BIOS", $"{Str(o["Manufacturer"])} {Str(o["SMBIOSBIOSVersion"])}".Trim() + (date.Length >= 8 ? $" ({date[6..8]}.{date[4..6]}.{date[..4]})" : ""));
            g.Add("SMBIOS", "SMBIOS", $"{Int(o["SMBIOSMajorVersion"])}.{Int(o["SMBIOSMinorVersion"])}");
        }
        if (GetFirmwareType(out var fw)) g.Add("Startmodus", "Boot mode", fw == 2 ? "UEFI" : fw == 1 ? "Legacy (BIOS)" : null);
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null) is int sb)
            g.Add("Secure Boot", "Secure Boot", sb == 1 ? L.T("an", "on") : L.T("aus", "off"));
        try
        {
            using var s = new ManagementObjectSearcher(@"root\cimv2\Security\MicrosoftTpm", "SELECT SpecVersion, IsEnabled_InitialValue FROM Win32_Tpm");
            foreach (ManagementObject o in s.Get())
                g.Add("TPM", "TPM", Str(o["SpecVersion"]).Split(',').FirstOrDefault() is { Length: > 0 } v ? "TPM " + v.Trim() : L.T("vorhanden", "present"));
        }
        catch
        {
            // nur mit Administratorrechten lesbar
        }
    }

    // ------------------------------------------------------------------ Laufwerke

    private static void Disks(InfoGroup g)
    {
        const string ns = @"root\Microsoft\Windows\Storage";
        var letters = new Dictionary<int, List<string>>();
        var styles = new Dictionary<int, string>();
        using (var parts = new ManagementObjectSearcher(ns, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
            foreach (ManagementObject p in parts.Get())
            {
                var letter = p["DriveLetter"] is char c && c != ' ' ? c.ToString() : Str(p["DriveLetter"]);
                if (letter.Length != 1 || !char.IsLetter(letter[0])) continue;
                var n = Int(p["DiskNumber"]);
                if (!letters.TryGetValue(n, out var l)) letters[n] = l = [];
                l.Add(letter.ToUpperInvariant() + ":");
            }
        try
        {
            using var disks = new ManagementObjectSearcher(ns, "SELECT Number, PartitionStyle FROM MSFT_Disk");
            foreach (ManagementObject d in disks.Get()) styles[Int(d["Number"])] = Int(d["PartitionStyle"]) switch { 1 => "MBR", 2 => "GPT", _ => "" };
        }
        catch
        {
        }
        // Temperatur und Abnutzung: nur auf manchen Systemen ohne Administratorrechte lesbar
        var reliability = new Dictionary<string, (int Temp, int Wear)>();
        try
        {
            using var r = new ManagementObjectSearcher(ns, "SELECT DeviceId, Temperature, Wear FROM MSFT_StorageReliabilityCounter");
            foreach (ManagementObject o in r.Get()) reliability[Str(o["DeviceId"])] = (Int(o["Temperature"]), Int(o["Wear"]));
        }
        catch
        {
        }
        using var s = new ManagementObjectSearcher(ns, "SELECT DeviceId, FriendlyName, Size, MediaType, BusType, FirmwareVersion, HealthStatus, SpindleSpeed FROM MSFT_PhysicalDisk");
        var rows = new List<(string Key, string Text)>();
        foreach (ManagementObject o in s.Get())
        {
            var busType = Int(o["BusType"]);
            if (busType is 14 or 15) continue;
            var media = Int(o["MediaType"]) switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "" };
            var bus = busType switch { 17 => "NVMe", 11 => "SATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 18 => "SCM", _ => "" };
            if (bus == "NVMe" && media.Length == 0) media = "SSD";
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
        foreach (var (k, t) in rows.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var name = k[0] == '~' ? L.T($"Datenträger {int.Parse(k[1..])}", $"Disk {int.Parse(k[1..])}") : k;
            g.Add(name, name, t);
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
        g.Add("Architektur", "Architecture", RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant() == "x64" ? "64 Bit (x64)" : RuntimeInformation.OSArchitecture.ToString());
        if (Registry.GetValue(k, "InstallDate", null) is int inst)
            g.Add("Installiert am", "Installed on", DateTimeOffset.FromUnixTimeSeconds(inst).LocalDateTime.ToString(L.T("dd.MM.yyyy", "dd MMM yyyy"), L.Culture));
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        g.Add("Laufzeit seit Start", "Uptime", up.TotalDays >= 1 ? L.T($"{(int)up.TotalDays} T {up.Hours} h", $"{(int)up.TotalDays} d {up.Hours} h") : $"{up.Hours} h {up.Minutes} min");
        foreach (var o in Query("SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
            g.Add("Auslagerungsdatei", "Page file", Fmt.Bytes(Long(o["AllocatedBaseSize"]) * 1048576.0));
        g.Add(".NET", ".NET", RuntimeInformation.FrameworkDescription);
    }

    // ------------------------------------------------------------------ Einstellungen, die Messwerte verändern

    private static void Performance(InfoGroup g)
    {
        g.Add("Energiesparplan", "Power plan", PowerPlan());
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", null) is int hags)
            g.Add("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", hags == 2 ? L.T("an", "on") : L.T("aus", "off"));
        var gm = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled", null);
        g.Add("Spielmodus", "Game Mode", gm is int v && v == 0 ? L.T("aus", "off") : L.T("an", "on"));
        if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", null) is int hvci)
            g.Add("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", hvci == 1 ? L.T("an (kostet etwas Leistung)", "on (costs some performance)") : L.T("aus", "off"));
        try
        {
            using var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard");
            foreach (ManagementObject o in s.Get())
                g.Add("Virtualisierungsbasierte Sicherheit", "Virtualization-based security", Int(o["VirtualizationBasedSecurityStatus"]) == 2 ? L.T("läuft", "running") : L.T("aus", "off"));
        }
        catch
        {
        }
        if (GetSystemPowerStatus(out var ps) && ps.AcLineStatus != 255)
            g.Add("Stromversorgung", "Power source", ps.AcLineStatus == 1 ? L.T("Netzteil", "AC power") : L.T($"Akku ({ps.BatteryLifePercent} %)", $"battery ({ps.BatteryLifePercent} %)"));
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

    // ------------------------------------------------------------------ Netzwerk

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

    private static IEnumerable<ManagementBaseObject> Query(string wql)
    {
        using var s = new ManagementObjectSearcher(wql);
        foreach (var o in s.Get()) yield return o;
    }

    private static string Str(object? o) => o?.ToString()?.Trim() ?? "";

    private static int Int(object? o) => o is null ? 0 : int.TryParse(o.ToString(), out var v) ? v : 0;

    private static long Long(object? o) => o is null ? 0 : long.TryParse(o.ToString(), out var v) ? v : 0;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields;
        public int PositionX, PositionY, DisplayOrientation, DisplayFixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public int BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice dd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string device, int mode, ref DevMode dm);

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
