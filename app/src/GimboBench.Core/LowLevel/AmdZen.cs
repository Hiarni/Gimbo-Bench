using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>
/// AMD Ryzen (Zen 2 bis Zen 5) über PawnIO auslesen, nur lesend:
/// Speicher-Timings aus dem Speichercontroller (UMC, über SMN) und Takte, Spannungen und Leistungsgrenzen aus der
/// Firmware-Tabelle des Prozessors (PM-Tabelle der SMU). Registerlagen nach den öffentlichen Datenblättern und
/// den bekannten Auslese-Werkzeugen nachgebaut.
/// </summary>
public sealed class AmdZen : IDisposable
{
    private readonly PawnIo _fam17;
    private PawnIo? _smu;

    private AmdZen(PawnIo fam17) => _fam17 = fam17;

    public static AmdZen Open() => new(PawnIo.Open("AMDFamily17"));

    public void Dispose()
    {
        _fam17.Dispose();
        _smu?.Dispose();
    }

    public uint Smn(uint addr) => PawnIo.Locked(PawnIo.PciMutex, () => (uint)_fam17.Execute("ioctl_read_smn", [addr], 1)[0]);

    private static uint Bits(uint v, int hi, int lo) => (v >> lo) & (uint)((1L << (hi - lo + 1)) - 1);

    // ------------------------------------------------------------------ PM-Tabelle

    public sealed record PmTable(uint Version, float[] Values)
    {
        public float At(int offset) => offset >= 0 && offset / 4 < Values.Length ? Values[offset / 4] : float.NaN;
    }

    /// <summary>Warum die PM-Tabelle fehlt (für die Anzeige), sonst null.</summary>
    public string? PmError { get; private set; }

    /// <summary>
    /// Liest die PM-Tabelle. Die Firmware lehnt das Auffrischen gelegentlich ab („Interner Fehler“), etwa wenn gerade ein
    /// anderes Programm mit ihr spricht oder sie beschäftigt ist: dann kurz warten und erneut versuchen.
    /// </summary>
    public PmTable? ReadPmTable()
    {
        Exception? last = null;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (attempt > 0) Thread.Sleep(40 * attempt);
            try
            {
                var t = ReadPmTableOnce();
                PmError = null;
                return t;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }
        PmError = last?.Message;
        return null;
    }

    private PmTable ReadPmTableOnce()
    {
        {
            _smu ??= PawnIo.Open("RyzenSMU");
            return PawnIo.Locked(PawnIo.PciMutex, () =>
            {
                var r = _smu.Execute("ioctl_resolve_pm_table", [], 2);
                uint version = (uint)r[0];
                _smu.Execute("ioctl_update_pm_table", [], 0);
                Thread.Sleep(5);
                _smu.Execute("ioctl_update_pm_table", [], 0);
                var q = _smu.Execute("ioctl_read_pm_table", [], 512);
                var f = new float[q.Length * 2];
                for (int i = 0; i < q.Length; i++)
                {
                    f[i * 2] = BitConverter.UInt32BitsToSingle((uint)q[i]);
                    f[i * 2 + 1] = BitConverter.UInt32BitsToSingle((uint)(q[i] >> 32));
                }
                return new PmTable(version, f);
            });
        }
    }

    public string? SmuVersion()
    {
        try
        {
            _smu ??= PawnIo.Open("RyzenSMU");
            var v = (uint)PawnIo.Locked(PawnIo.PciMutex, () => _smu.Execute("ioctl_get_smu_version", [], 1))[0];
            return $"{(v >> 16) & 0xFF}.{(v >> 8) & 0xFF}.{v & 0xFF}";
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ Speichercontroller

    /// <summary>Erster aktiver Kanal (UMC). DDR4/AM4: Basis 0x50000, Abstand 1 MiB; aktiv, wenn Bit 19 in 0x50DF0 frei ist.</summary>
    private uint? FirstChannel(int count = 8)
    {
        for (uint ch = 0; ch < count; ch++)
        {
            uint off = ch << 20;
            bool active = Bits(Smn(0x50DF0 + off), 19, 19) == 0;
            bool dimm = (Smn(0x50000 + off) & 1) != 0 || (Smn(0x50008 + off) & 1) != 0;
            if (active && dimm) return off;
        }
        return null;
    }

    /// <summary>Timings (DDR4, Zen 2/3) als Gruppe in drei Spalten. <paramref name="mclk"/> in MHz für die ns-Angaben.</summary>
    public InfoGroup? Ddr4Timings(double mclk)
    {
        if (FirstChannel() is not uint o) return null;
        uint R(uint a) => Smn(a + o);
        uint cfg = R(0x50200), t204 = R(0x50204), t208 = R(0x50208), t20c = R(0x5020C), t210 = R(0x50210), t214 = R(0x50214),
             t218 = R(0x50218), t220 = R(0x50220), t224 = R(0x50224), t228 = R(0x50228), t230 = R(0x50230), t234 = R(0x50234),
             t12c = R(0x5012C);
        // tRFC steht je Chip-Select-Paar: das Register eines leeren Paares hält nur den Grundwert 0x21060138
        uint rfc0 = R(0x50260), rfc1 = R(0x50264);
        bool cs0 = (R(0x50000) & 1) != 0, cs2 = (R(0x50008) & 1) != 0;
        uint rfc = !cs0 && cs2 ? rfc1 : rfc0 == 0 || rfc0 != rfc1 && rfc0 == 0x21060138 ? rfc1 : rfc0;
        if (t204 == 0 || t204 == 0xFFFFFFFF) return null;

        if (mclk <= 0) mclk = Bits(cfg, 6, 0) / 3.0 * 100;
        var g = new InfoGroup { Key = "timings", De = "Speicher-Timings", En = "Memory timings", Advanced = true, Wide = true };
        string P = L.T("Primär", "Primary"), S = L.T("Sekundär", "Secondary"), T = L.T("Tertiär", "Tertiary"), M = L.T("Betrieb", "Mode");
        string ns(uint clk) => mclk > 0 ? $"{clk} ({(clk * 1000.0 / mclk).ToString("0", L.Culture)} ns)" : clk.ToString();
        uint cl = Bits(t204, 5, 0), rcdrd = Bits(t204, 21, 16), rcdwr = Bits(t204, 29, 24), ras = Bits(t204, 14, 8), rp = Bits(t208, 21, 16), rc = Bits(t208, 7, 0);
        bool t2 = Bits(cfg, 10, 10) == 1, gdm = Bits(cfg, 11, 11) == 1, pd = Bits(t12c, 28, 28) == 1;
        g.Headline = $"{cl}-{rcdrd}-{rp}-{ras} · {(t2 ? "2T" : "1T")}" + (gdm ? " · GDM" : "");

        void A(string sec, string name, uint v) => g.Add(name, name, v.ToString(), false, sec);
        A(P, "tCL", cl);
        A(P, "tRCDRD", rcdrd);
        A(P, "tRCDWR", rcdwr);
        A(P, "tRP", rp);
        A(P, "tRAS", ras);
        A(P, "tRC", rc);
        g.Add("tRFC", "tRFC", ns(Bits(rfc, 10, 0)), false, P);
        g.Add("tRFC2", "tRFC2", ns(Bits(rfc, 21, 11)), false, P);
        g.Add("tRFC4", "tRFC4", ns(Bits(rfc, 31, 22)), false, P);

        A(S, "tRRDS", Bits(t20c, 4, 0));
        A(S, "tRRDL", Bits(t20c, 12, 8));
        A(S, "tFAW", Bits(t210, 6, 0));
        A(S, "tWTRS", Bits(t214, 12, 8));
        A(S, "tWTRL", Bits(t214, 22, 16));
        A(S, "tWR", Bits(t218, 6, 0));
        A(S, "tRTP", Bits(t20c, 28, 24));
        A(S, "tCWL", Bits(t214, 5, 0));
        A(S, "tREFI", Bits(t230, 15, 0));
        A(S, "tMOD", Bits(t234, 13, 8));
        A(S, "tMRD", Bits(t234, 5, 0));

        A(T, "tRDRDSCL", Bits(t220, 27, 24));
        A(T, "tRDRDSC", Bits(t220, 19, 16));
        A(T, "tRDRDSD", Bits(t220, 11, 8));
        A(T, "tRDRDDD", Bits(t220, 3, 0));
        A(T, "tWRWRSCL", Bits(t224, 29, 24));
        A(T, "tWRWRSC", Bits(t224, 19, 16));
        A(T, "tWRWRSD", Bits(t224, 11, 8));
        A(T, "tWRWRDD", Bits(t224, 3, 0));
        A(T, "tRDWR", Bits(t228, 12, 8));
        A(T, "tWRRD", Bits(t228, 3, 0));

        g.Add("Command Rate", "Command rate", t2 ? "2T" : "1T", false, M);
        g.Add("Gear Down Mode", "Gear Down Mode", gdm ? L.T("an", "on") : L.T("aus", "off"), false, M);
        g.Add("Power Down", "Power Down", pd ? L.T("an", "on") : L.T("aus", "off"), false, M);
        return g;
    }

    /// <summary>Timings DDR5 (Zen 4/5, AM5) als Gruppe in Spalten. Register wie DDR4, aber andere Bitbreiten und RFC je Chip-Select.</summary>
    public InfoGroup? Ddr5Timings(double mclk)
    {
        if (FirstChannel(12) is not uint o) return null;
        uint R(uint a) => Smn(a + o);
        uint cfg = R(0x50200), t204 = R(0x50204), t208 = R(0x50208), t20c = R(0x5020C), t210 = R(0x50210), t214 = R(0x50214),
             t218 = R(0x50218), t220 = R(0x50220), t224 = R(0x50224), t228 = R(0x50228), t230 = R(0x50230), t12c = R(0x5012C);
        if (t204 == 0 || t204 == 0xFFFFFFFF) return null;
        // RFC und RFCsb je Chip-Select: der erste aktive mit Wert
        uint rfc = 0, rfcsb = 0;
        for (uint cs = 0; cs < 4; cs++)
        {
            if ((R(0x50000 + 4 * cs) & 1) == 0) continue;
            if (rfc == 0) rfc = R(0x50260 + 4 * cs);
            if (rfcsb == 0) rfcsb = R(0x502C0 + 4 * cs);
        }
        if (mclk <= 0) mclk = Bits(cfg, 15, 0);
        var g = new InfoGroup { Key = "timings", De = "Speicher-Timings", En = "Memory timings", Advanced = true, Wide = true };
        string P = L.T("Primär", "Primary"), S = L.T("Sekundär", "Secondary"), T = L.T("Tertiär", "Tertiary"), M = L.T("Betrieb", "Mode");
        string ns(uint clk) => mclk > 0 ? $"{clk} ({(clk * 1000.0 / mclk).ToString("0", L.Culture)} ns)" : clk.ToString();
        uint cl = Bits(t204, 5, 0), rcdrd = Bits(t204, 21, 16), rcdwr = Bits(t204, 29, 24), ras = Bits(t204, 14, 8), rp = Bits(t208, 21, 16), rc = Bits(t208, 7, 0);
        bool t2 = Bits(cfg, 17, 17) == 1, gdm = Bits(cfg, 18, 18) == 1, pd = Bits(t12c, 28, 28) == 1;
        g.Headline = $"{cl}-{rcdrd}-{rp}-{ras} · {(t2 ? "2T" : "1T")}" + (gdm ? " · GDM" : "");

        void A(string sec, string name, uint v) => g.Add(name, name, v.ToString(), false, sec);
        A(P, "tCL", cl);
        A(P, "tRCDRD", rcdrd);
        A(P, "tRCDWR", rcdwr);
        A(P, "tRP", rp);
        A(P, "tRAS", ras);
        A(P, "tRC", rc);
        if (rfc != 0)
        {
            g.Add("tRFC", "tRFC", ns(Bits(rfc, 15, 0)), false, P);
            g.Add("tRFC2", "tRFC2", ns(Bits(rfc, 31, 16)), false, P);
        }
        if (rfcsb != 0) g.Add("tRFCsb", "tRFCsb", ns(Bits(rfcsb, 10, 0)), false, P);

        A(S, "tRRDS", Bits(t20c, 4, 0));
        A(S, "tRRDL", Bits(t20c, 12, 8));
        A(S, "tFAW", Bits(t210, 7, 0));
        A(S, "tWTRS", Bits(t214, 12, 8));
        A(S, "tWTRL", Bits(t214, 22, 16));
        A(S, "tWR", Bits(t218, 7, 0));
        A(S, "tRTP", Bits(t20c, 28, 24));
        A(S, "tCWL", Bits(t214, 5, 0));
        A(S, "tREFI", Bits(t230, 15, 0));

        A(T, "tRDRDSCL", Bits(t220, 29, 24));
        A(T, "tRDRDSC", Bits(t220, 19, 16));
        A(T, "tRDRDSD", Bits(t220, 11, 8));
        A(T, "tRDRDDD", Bits(t220, 3, 0));
        A(T, "tWRWRSCL", Bits(t224, 29, 24));
        A(T, "tWRWRSC", Bits(t224, 19, 16));
        A(T, "tWRWRSD", Bits(t224, 13, 8));
        A(T, "tWRWRDD", Bits(t224, 3, 0));
        A(T, "tRDWR", Bits(t228, 13, 8));
        A(T, "tWRRD", Bits(t228, 3, 0));

        g.Add("Command Rate", "Command rate", t2 ? "2T" : "1T", false, M);
        g.Add("Gear Down Mode", "Gear Down Mode", gdm ? L.T("an", "on") : L.T("aus", "off"), false, M);
        g.Add("Power Down", "Power Down", pd ? L.T("an", "on") : L.T("aus", "off"), false, M);
        return g;
    }
}
