using System.Text.Json;
using GimboBench.Core.Bench;
using GimboBench.Core.Settings;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>Zuletzt ausgelesene Werte für Übertakter (in %APPDATA%\Gimbo Bench\lowlevel.json), damit sie nach dem Neustart der App noch da sind.</summary>
public static class LowLevelStore
{
    private static string FilePath => Path.Combine(AppSettings.Folder, "lowlevel.json");

    public static LowLevelReport? Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<LowLevelReport>(File.ReadAllText(FilePath)) : null;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(LowLevelReport rep)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            rep.PmDump = null;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(rep, LowLevelReport.Json));
        }
        catch
        {
            // ohne Speichern weiter
        }
    }

    /// <summary>
    /// Gelten die Werte noch? Nur wenn seit dem letzten Windows-Start gelesen und BIOS sowie Speicher-Bestückung gleich sind.
    /// Der Vergleich der Kennung fängt den Schnellstart von Windows ab: dort läuft die Betriebszeit über das Ausschalten weiter.
    /// </summary>
    public static bool IsCurrent(LowLevelReport rep)
    {
        var boot = DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (rep.Time.ToUniversalTime() < boot) return false;
        return rep.Fingerprint is null || rep.Fingerprint == Fingerprint();
    }

    private static string? _fingerprint;

    /// <summary>BIOS-Version und -Datum sowie Takt, Spannung und Platz jedes Speichermoduls (ohne Adminrechte lesbar).</summary>
    public static string Fingerprint()
    {
        if (_fingerprint != null) return _fingerprint;
        var parts = new List<string>();
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            parts.Add($"{k?.GetValue("BIOSVersion")}|{k?.GetValue("BIOSReleaseDate")}");
        }
        catch
        {
        }
        try
        {
            if (Smbios.Read() is { } sm)
                parts.AddRange(sm.Modules.Select(m => $"{m.Locator}:{m.ConfiguredMts}:{m.VoltageMv}"));
        }
        catch
        {
        }
        return _fingerprint = string.Join(";", parts);
    }

    public static bool IsLowLevelKey(string key) => key is "timings" or "oc" || key.StartsWith("spd", StringComparison.Ordinal);

    /// <summary>Als Gruppen für die Systemseite: nur in der erweiterten Ansicht, Timings über die ganze Breite.</summary>
    public static List<InfoGroup> ToGroups(LowLevelReport rep)
    {
        var list = new List<InfoGroup>();
        foreach (var s in rep.Groups)
        {
            var g = new InfoGroup { Key = s.Key, De = s.De, En = s.En, Headline = s.Headline, Advanced = true, Wide = s.Key == "timings" };
            foreach (var r in s.Rows) g.Rows.Add(new InfoRow(r.De, r.En, r.Value, r.Advanced, r.Section));
            list.Add(g);
        }
        return list;
    }

    /// <summary>Beispielwerte für Demo und Screenshots: Ryzen 7 7800X3D mit DDR5-6000 CL30 (EXPO), wie man es oft findet.</summary>
    public static LowLevelReport Demo()
    {
        string P = "Primär", S = "Sekundär", T = "Tertiär", M = "Betrieb";
        var t = new SetupGroup { Key = "timings", De = "Speicher-Timings", En = "Memory timings", Headline = "30-38-38-96 · 1T" };
        void A(string sec, string n, string v) => t.Rows.Add(new SetupRow { De = n, En = n, Value = v, Section = L.T(sec, sec switch { "Primär" => "Primary", "Sekundär" => "Secondary", "Tertiär" => "Tertiary", _ => "Mode" }) });
        A(P, "tCL", "30"); A(P, "tRCDRD", "38"); A(P, "tRCDWR", "38"); A(P, "tRP", "38"); A(P, "tRAS", "96"); A(P, "tRC", "134");
        A(P, "tRFC", "884 (295 ns)"); A(P, "tRFC2", "480 (160 ns)"); A(P, "tRFCsb", "390 (130 ns)");
        A(S, "tRRDS", "8"); A(S, "tRRDL", "12"); A(S, "tFAW", "32"); A(S, "tWTRS", "4"); A(S, "tWTRL", "16"); A(S, "tWR", "90");
        A(S, "tRTP", "23"); A(S, "tCWL", "28"); A(S, "tREFI", "11700");
        A(T, "tRDRDSCL", "8"); A(T, "tRDRDSC", "1"); A(T, "tRDRDSD", "8"); A(T, "tRDRDDD", "8"); A(T, "tWRWRSCL", "23");
        A(T, "tWRWRSC", "1"); A(T, "tWRWRSD", "15"); A(T, "tWRWRDD", "15"); A(T, "tRDWR", "16"); A(T, "tWRRD", "6");
        A(M, "Command Rate", "1T"); A(M, "Gear Down Mode", L.T("aus", "off")); A(M, "Power Down", L.T("aus", "off"));
        var oc = new SetupGroup { Key = "oc", De = "Takte, Spannungen und Grenzen", En = "Clocks, voltages and limits", Headline = "FCLK 2 000 MHz" };
        void O(string de, string en, string v) => oc.Rows.Add(new SetupRow { De = de, En = en, Value = v });
        O("Speichertakt (MCLK)", "Memory clock (MCLK)", "3 000 MHz");
        O("Speichercontroller (UCLK)", "Memory controller (UCLK)", "3 000 MHz · 1:1");
        O("Infinity Fabric (FCLK)", "Infinity Fabric (FCLK)", L.T("2 000 MHz", "2,000 MHz"));
        O("SoC-Spannung (VSOC)", "SoC voltage (VSOC)", L.T("1,2500 V", "1.2500 V"));
        O("VDDP", "VDDP", L.T("1,0000 V", "1.0000 V"));
        O("VDD Misc", "VDD Misc", L.T("1,1000 V", "1.1000 V"));
        O("SMU-Firmware", "SMU firmware", "84.79.223");
        O("PM-Tabelle", "PM table", "0x540105");
        var spd = new SetupGroup { Key = "spd1", De = "Speichermodul 1 (SPD)", En = "Memory module 1 (SPD)", Headline = "G.Skill F5-6000J3038F16G" };
        void D(string de, string en, string v) => spd.Rows.Add(new SetupRow { De = de, En = en, Value = v });
        D("Steckplatz", "Slot", L.T("Kanal A DIMM 1", "Channel A DIMM 1"));
        D("Modulhersteller", "Module maker", "G.Skill");
        D("Teilenummer", "Part number", "F5-6000J3038F16G");
        D("Hergestellt", "Manufactured", L.T("KW 14 / 2024", "week 14 / 2024"));
        D("Speicherchips", "DRAM chips", "SK hynix");
        D("JEDEC-Grundwerte", "JEDEC base", "DDR5-4800 · 40-40-40-77");
        D("EXPO-Profil 1", "EXPO profile 1", L.T("DDR5-6000 · 1,350 V", "DDR5-6000 · 1.350 V"));
        return new LowLevelReport { Time = DateTime.Now, Groups = [t, oc, spd] };
    }
}
