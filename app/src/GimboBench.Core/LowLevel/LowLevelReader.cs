using System.Text.Json;
using GimboBench.Core.Bench;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>Ergebnis des Auslesens mit Treiber: Gruppen wie in der Systeminfo und eine Meldung, falls etwas fehlte.</summary>
public sealed class LowLevelReport
{
    public DateTime Time { get; set; } = DateTime.Now;

    /// <summary>Sprache der Texte beim Auslesen ("de"/"en"): Werte wie „an/aus“ oder Abschnitte stehen fest in dieser Sprache.</summary>
    public string? Lang { get; set; }

    /// <summary>Kennung von BIOS und Speicher-Bestückung beim Auslesen (siehe <see cref="LowLevelStore.Fingerprint"/>).</summary>
    public string? Fingerprint { get; set; }

    /// <summary>Letzter Windows-Start beim Speichern (siehe <see cref="WindowsStart"/>).</summary>
    public DateTime? Start { get; set; }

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
        var rep = new LowLevelReport { Lang = L.German ? "de" : "en", Fingerprint = LowLevelStore.Fingerprint() };
        _current = rep;
        var groups = new List<InfoGroup>();
        // ohne PawnIO nur der Laufwerkszustand: SMART braucht allein Adminrechte
        bool pawn = PawnIo.InstalledVersion() is not null;
        if (!pawn) rep.Error = "nopawnio";
        if (pawn)
        {
            try
            {
                // nur Ryzen (ab Familie 17h) wie bei den Sensoren: ältere AMD (FX, A-Serie) haben andere Register und kein RyzenSMU
                if (CpuDetails.IsAmd && CpuDetails.Signature().Family >= 0x17) ReadAmd(groups);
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
            try
            {
                AddCpuSensors(groups);
            }
            catch
            {
                // ohne Prozessor-Sensoren weiter
            }
        }
        try
        {
            var disks = DiskHealth.ReadAll();
            if (DiskHealth.ToGroup(disks) is { } dg) groups.Add(dg);
            if (Dump && _current != null)
                _current.PmDump += Environment.NewLine + string.Join(Environment.NewLine, disks.Where(d => d.RawAttributes != null)
                    .Select(d => d.Model + ": " + string.Join(" ", d.RawAttributes!.OrderBy(a => a.Key).Select(a => $"{a.Key}={a.Value.Current}/{a.Value.Raw}"))));
        }
        catch
        {
            // ohne Laufwerkszustand weiter
        }
        rep.Groups = groups.Select(ToSetup).ToList();
        return rep;
    }

    /// <summary>
    /// Temperatur, Spannung und Leistung des Prozessors als Momentaufnahme in die Gruppe „Takte, Spannungen und Grenzen“
    /// (bei Intel eine eigene Gruppe, dort gibt es die übrigen Werte noch nicht).
    /// </summary>
    private static void AddCpuSensors(List<InfoGroup> groups)
    {
        using var s = CpuSensors.TryOpen();
        if (s == null) return;
        s.Read();
        Thread.Sleep(500); // Leistung braucht zwei Messpunkte
        var r = s.Read();
        var g = groups.FirstOrDefault(x => x.Key == "oc");
        bool own = g == null;
        g ??= new InfoGroup { Key = "oc", De = "Takte, Spannungen und Grenzen", En = "Clocks, voltages and limits", Advanced = true };
        var rows = new List<InfoRow>();
        void A(string de, string en, string? v)
        {
            if (!string.IsNullOrEmpty(v)) rows.Add(new InfoRow(de, en, v));
        }
        A(CpuDetails.IsAmd ? "Prozessor-Temperatur (Tctl)" : "Prozessor-Temperatur (Paket)", CpuDetails.IsAmd ? "Processor temperature (Tctl)" : "Processor temperature (package)",
          double.IsFinite(r.Temp) ? $"{r.Temp:0.0} °C".Replace(".", L.Culture.NumberFormat.NumberDecimalSeparator) : null);
        if (r.Ccds.Length > 0)
            A("CCD-Temperaturen", "CCD temperatures", string.Join(" · ", r.Ccds.Select(c => $"CCD{c.Index + 1} {c.Temp:0} °C")));
        A("Kernspannung (VCORE)", "Core voltage (VCORE)", V((float)r.Vcore));
        if (!g.Rows.Any(x => x.De.StartsWith("SoC-Spannung", StringComparison.Ordinal))) A("SoC-Spannung (VSOC)", "SoC voltage (VSOC)", V((float)r.Vsoc));
        A("Leistungsaufnahme gerade", "Power draw right now", double.IsFinite(r.Power) ? $"{Fmt.N0(r.Power)} W" : null);
        if (s.IntelLimits() is { } lim)
        {
            static string? Watts(double w) => w is > 1 and < 5000 ? $"{Fmt.N0(w)} W" : null;
            A("PL1 (Dauer-Leistungsgrenze)", "PL1 (long-term power limit)", Watts(lim.Pl1) is { } p1
                ? p1 + (lim.Pl1Seconds is > 0 and < 10000 ? L.T($" für {Fmt.N0(lim.Pl1Seconds)} s gemittelt", $" averaged over {Fmt.N0(lim.Pl1Seconds)} s") : "") : null);
            A("PL2 (Kurzzeit-Leistungsgrenze)", "PL2 (short-term power limit)", Watts(lim.Pl2));
            A("Drosselt ab", "Throttles at", $"{lim.TjMax - lim.TccOffset} °C" + (lim.TccOffset > 0
                ? L.T($" (TjMax {lim.TjMax} °C − {lim.TccOffset} °C Versatz)", $" (TjMax {lim.TjMax} °C − {lim.TccOffset} °C offset)") : " (TjMax)"));
        }
        g.Rows.InsertRange(0, rows);
        if (own && g.Rows.Count > 0) groups.Add(g);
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
        var o = PmOffsets.For(pm?.Version ?? 0);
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

        // shortcut: verlöteter LPDDR (Laptops, APUs) hat andere Register, ungeprüft also lieber keine Timings als falsche; freischalten, sobald auf so einem Gerät geprüft
        if (Smbios.Read()?.Modules.Any(m => m.MemoryType is >= 27 and <= 30 or 35) == true) return;
        double mclkMhz = float.IsFinite(mclk) && mclk > 200 ? mclk : 0;
        bool ddr5 = IsDdr5(sig.Family, sig.Model, pm?.Version ?? 0);
        var timings = ddr5 ? zen.Ddr5Timings(mclkMhz) : zen.Ddr4Timings(mclkMhz);
        if (timings != null) groups.Insert(0, timings);
    }

    /// <summary>
    /// DDR4 oder DDR5? Zuerst nach der PM-Tabelle (Matisse/Vermeer DDR4, Raphael/Granite Ridge DDR5), dann nach der Firmware
    /// (SMBIOS-Typ 26 = DDR4, 34/35 = DDR5), zuletzt nach der Prozessorfamilie (Zen 4 ab Modell 60h und Zen 5 nur mit DDR5).
    /// </summary>
    internal static bool IsDdr5(int family, int model, uint pmVersion, IEnumerable<int>? smbiosTypes = null)
    {
        switch (pmVersion >> 16)
        {
            case 0x24 or 0x38: return false;
            case 0x54 or 0x62: return true;
        }
        var types = (smbiosTypes ?? Smbios.Read()?.Modules.Select(m => m.MemoryType) ?? []).ToList();
        if (types.Any(t => t is 34 or 35)) return true;
        if (types.Any(t => t == 26)) return false;
        return family >= 0x1A || family == 0x19 && model >= 0x60;
    }

    /// <summary>Für den Hilfsprozess (mit Adminrechten): auslesen und als JSON in eine neue Datei schreiben.</summary>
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
        try
        {
            // nur neu anlegen: eine vorab untergeschobene Datei oder Verknüpfung wird nicht überschrieben
            using var f = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            JsonSerializer.Serialize(f, rep, LowLevelReport.Json);
        }
        catch
        {
            // ohne Ergebnisdatei meldet die App „keine Antwort“
        }
    }
}
