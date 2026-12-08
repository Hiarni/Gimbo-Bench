using System.Text.Json;
using GimboBench.Core.Bench;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>Ergebnis des Auslesens mit Treiber: Gruppen wie in der Systeminfo und eine Meldung, falls etwas fehlte.</summary>
public sealed class LowLevelReport
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string? Error { get; set; }
    public List<SetupGroup> Groups { get; set; } = [];

    /// <summary>Nur zur Entwicklung (--pmdump): rohe PM-Tabelle mit Version, um neue Tabellenversionen zuzuordnen.</summary>
    public string? PmDump { get; set; }

    public static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
}

/// <summary>
/// Liest mit PawnIO, was ohne Treiber verborgen bleibt: Speicher-Timings, Fabric- und Speichertakt, SoC-Spannungen,
/// Leistungsgrenzen und SPD der Module. Läuft in einem eigenen Prozess mit Administratorrechten (--lowlevel).
/// </summary>
public static class LowLevelReader
{
    public static bool Dump { get; set; }

    [ThreadStatic] private static LowLevelReport? _current;

    public static LowLevelReport Read()
    {
        var rep = new LowLevelReport();
        _current = rep;
        if (PawnIo.InstalledVersion() is null)
        {
            rep.Error = "nopawnio";
            return rep;
        }
        var groups = new List<InfoGroup>();
        try
        {
            if (CpuDetails.IsAmd) ReadAmd(groups);
            else rep.Error = "intel";
        }
        catch (Exception ex)
        {
            rep.Error = ex.Message;
        }
        try
        {
            if (Spd.Read() is { Count: > 0 } spd) groups.AddRange(spd);
        }
        catch
        {
            // ohne SPD weiter
        }
        rep.Groups = groups.Select(ToSetup).ToList();
        return rep;
    }

    private static SetupGroup ToSetup(InfoGroup g) => new()
    {
        Key = g.Key,
        De = g.De,
        En = g.En,
        Headline = g.Headline,
        Rows = g.Rows.Select(r => new SetupRow { De = r.De, En = r.En, Value = r.Value, Advanced = r.Advanced, Section = r.Section }).ToList(),
    };

    private static string V(float v) => float.IsFinite(v) && v is > 0.3f and < 2.5f ? v.ToString("0.0000", L.Culture) + " V" : "";

    private static string Mhz(float v) => float.IsFinite(v) && v is > 200 and < 6000 ? Fmt.N0(Math.Round(v)) + " MHz" : "";

    private static string W(float limit, float now, string unit) =>
        float.IsFinite(limit) && limit is > 1 and < 2000 ? $"{Fmt.N0(limit)} {unit}" + (float.IsFinite(now) && now > 0 && now < limit * 2 ? L.T($" (gerade {Fmt.N0(now)} {unit})", $" (now {Fmt.N0(now)} {unit})") : "") : "";

    private static void ReadAmd(List<InfoGroup> groups)
    {
        using var zen = AmdZen.Open();
        var sig = CpuDetails.Signature();
        var pm = zen.ReadPmTable();
        var o = PmOffsets.For(sig.Family, pm?.Version ?? 0);
        if (Dump && pm != null && _current != null)
            _current.PmDump = $"0x{pm.Version:X6}" + Environment.NewLine + string.Join(Environment.NewLine, pm.Values.Select((v, i) => $"0x{i * 4:X3} {v.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));

        float mclk = pm != null && o.Mclk >= 0 ? pm.At(o.Mclk) : float.NaN;
        var clk = new InfoGroup { Key = "oc", De = "Takte, Spannungen und Grenzen", En = "Clocks, voltages and limits", Advanced = true };
        if (pm != null && o.Known)
        {
            float fclk = pm.At(o.Fclk), uclk = pm.At(o.Uclk);
            clk.Add("Speichertakt (MCLK)", "Memory clock (MCLK)", Mhz(mclk));
            clk.Add("Speichercontroller (UCLK)", "Memory controller (UCLK)", Mhz(uclk) is { Length: > 0 } u && mclk > 0
                ? u + (Math.Abs(uclk - mclk) < 5 ? " · 1:1" : Math.Abs(uclk * 2 - mclk) < 10 ? " · 1:2" : "") : Mhz(uclk));
            // Auf AM4 (DDR4) läuft der Fabric-Takt am besten synchron zum Speicher; auf AM5 ist er bewusst getrennt
            bool am4 = sig.Family == 0x17 || sig.Family == 0x19 && (pm.Version >> 16) is 0x38 or 0x24;
            clk.Add("Infinity Fabric (FCLK)", "Infinity Fabric (FCLK)", Mhz(fclk) is { Length: > 0 } f && mclk > 0 && am4
                ? f + (Math.Abs(fclk - mclk) < 5 ? L.T(" · synchron zum Speicher", " · in sync with memory") : L.T(" · nicht synchron", " · not in sync")) : Mhz(fclk));
            if (o.Vsoc >= 0) clk.Add("SoC-Spannung (VSOC)", "SoC voltage (VSOC)", V(pm.At(o.Vsoc)));
            if (o.Vddp >= 0) clk.Add("VDDP", "VDDP", V(pm.At(o.Vddp)));
            if (o.VddgIod >= 0) clk.Add("VDDG IOD", "VDDG IOD", V(pm.At(o.VddgIod)));
            if (o.VddgCcd >= 0) clk.Add("VDDG CCD", "VDDG CCD", V(pm.At(o.VddgCcd)));
            if (o.Vmisc >= 0) clk.Add("VDD Misc", "VDD Misc", V(pm.At(o.Vmisc)));
            if (o.Ppt >= 0) clk.Add("PPT (Leistung des Sockels)", "PPT (package power)", W(pm.At(o.Ppt), pm.At(o.Ppt + 4), "W"));
            if (o.Tdc >= 0) clk.Add("TDC (Dauerstrom)", "TDC (sustained current)", W(pm.At(o.Tdc), pm.At(o.Tdc + 4), "A"));
            if (o.Edc >= 0) clk.Add("EDC (Spitzenstrom)", "EDC (peak current)", W(pm.At(o.Edc), pm.At(o.Edc + 4), "A"));
            if (o.Thm >= 0) clk.Add("Temperaturgrenze", "Temperature limit", pm.At(o.Thm) is var t && t is > 40 and < 120 ? $"{t:0} °C" : "");
        }
        if (zen.SmuVersion() is { } smu) clk.Add("SMU-Firmware", "SMU firmware", smu);
        if (pm == null && zen.PmError is { } pe) clk.Add("PM-Tabelle", "PM table", L.T("nicht lesbar: ", "not readable: ") + pe);
        if (pm != null) clk.Add("PM-Tabelle", "PM table", $"0x{pm.Version:X6}" + (o.Known ? "" : L.T(" (noch nicht unterstützt)", " (not supported yet)")));
        if (clk.Rows.Count > 0)
        {
            clk.Headline = clk.Rows.FirstOrDefault(r => r.De.StartsWith("Infinity"))?.Value.Split(" · ")[0] is { } fc ? "FCLK " + fc : "";
            groups.Add(clk);
        }

        double mclkMhz = float.IsFinite(mclk) && mclk > 200 ? mclk : 0;
        // DDR4 oder DDR5 sagt die Firmware-Tabelle (SMBIOS-Typ 26 bzw. 34)
        bool ddr5 = Smbios.Read()?.Modules.Any(m => m.MemoryType is 34 or 35) ?? sig.Family >= 0x1A;
        var timings = ddr5 ? zen.Ddr5Timings(mclkMhz) : zen.Ddr4Timings(mclkMhz);
        if (timings != null) groups.Insert(0, timings);
    }

    /// <summary>Für den Hilfsprozess: auslesen und als JSON schreiben.</summary>
    public static void WriteTo(string path)
    {
        LowLevelReport rep;
        try
        {
            rep = Read();
        }
        catch (Exception ex)
        {
            rep = new LowLevelReport { Error = ex.Message };
        }
        File.WriteAllText(path, JsonSerializer.Serialize(rep, LowLevelReport.Json));
    }
}
