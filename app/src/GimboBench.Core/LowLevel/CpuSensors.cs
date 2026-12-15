using GimboBench.Core.SystemInfo;

namespace GimboBench.Core.LowLevel;

/// <summary>Ein Messpunkt der Prozessor-Sensoren. NaN = nicht verfügbar.</summary>
/// <summary><paramref name="Ccds"/>: nur bestückte CCDs, mit ihrer echten Nummer (ab 0), damit Lücken (Threadripper) richtig heißen.</summary>
public sealed record CpuReading(double Temp, double Power, double Vcore, double Vsoc, (int Index, double Temp)[] Ccds)
{
    public static CpuReading Empty => new(double.NaN, double.NaN, double.NaN, double.NaN, []);
}

/// <summary>
/// Temperatur, Leistungsaufnahme und Spannung des Prozessors über PawnIO, nur lesend (braucht Adminrechte).
/// AMD Zen: Tctl und CCD-Temperaturen aus dem Temperaturregister (SMN 0x59800), Leistung aus dem Energiezähler (RAPL),
/// Kern- und SoC-Spannung aus der SVI2-Telemetrie (Zen 2 und 3 am Desktop).
/// Intel: Paket-Temperatur und Leistung aus den MSR (IA32_PACKAGE_THERM_STATUS, RAPL), Kernspannung aus IA32_PERF_STATUS.
/// </summary>
public sealed class CpuSensors : IDisposable
{
    private readonly PawnIo _io;
    private readonly bool _amd;
    private readonly int _family, _model;
    private readonly double _tctlOffset;
    private readonly uint _ccdBase;
    private readonly int _ccdCount;
    private readonly uint _sviCore, _sviSoc;
    private readonly double _energyUnit;
    private readonly int _tjMax;
    private ulong _lastEnergy;
    private long _lastTicks;

    private CpuSensors(PawnIo io, bool amd)
    {
        _io = io;
        _amd = amd;
        var sig = CpuDetails.Signature();
        _family = sig.Family;
        _model = sig.Model;
        if (amd)
        {
            _tctlOffset = TctlOffset(CpuDetails.Name());
            (_ccdBase, _ccdCount) = CcdLayout(_family, _model);
            (_sviCore, _sviSoc) = SviPlanes(_family, _model);
            _energyUnit = Math.Pow(0.5, (Msr(0xC0010299) >> 8) & 0x1F);
        }
        else
        {
            _tjMax = (int)((Msr(0x1A2) >> 16) & 0xFF) is var t && t is > 50 and < 130 ? t : 100;
            // ältere Intel ohne Energiezähler: nur die Watt fehlen, die Temperatur bleibt
            try { _energyUnit = Math.Pow(0.5, (Msr(0x606) >> 8) & 0x1F); } catch { _energyUnit = double.NaN; }
        }
    }

    /// <summary>Öffnet den passenden Zugang oder gibt null zurück (kein PawnIO, keine Adminrechte, Prozessor unbekannt).</summary>
    public static CpuSensors? TryOpen()
    {
        if (PawnIo.InstalledVersion() is null) return null;
        try
        {
            bool amd = CpuDetails.IsAmd;
            if (amd && CpuDetails.Signature().Family < 0x17 || !amd && !CpuDetails.IsIntel) return null;
            var io = PawnIo.Open(amd ? "AMDFamily17" : "IntelMSR");
            try
            {
                return new CpuSensors(io, amd);
            }
            catch
            {
                io.Dispose();
                throw;
            }
        }
        catch
        {
            // ohne Zugang keine Prozessor-Sensoren
        }
        return null;
    }

    public void Dispose() => _io.Dispose();

    private ulong Msr(uint index) => _io.Execute("ioctl_read_msr", [index], 1)[0];

    private uint Smn(uint addr) => _io.Smn(addr);

    /// <summary>
    /// Intel: Leistungsgrenzen und Drosselgrenze. PL1/PL2 aus MSR_PKG_POWER_LIMIT (0x610) mit den Einheiten aus 0x606,
    /// Drosselgrenze = TjMax − TCC-Versatz (0x1A2, Bits 30:24 wie Linux intel_tcc für neuere Modelle). Bei AMD leer.
    /// shortcut: liest nur die MSR-Grenzen; setzt das BIOS zusätzlich niedrigere über MMIO (MCHBAR), gilt die niedrigere. Nachrüsten, wenn Nutzer abweichende Werte melden.
    /// </summary>
    public (double Pl1, double Pl1Seconds, double Pl2, int TjMax, int TccOffset)? IntelLimits()
    {
        if (_amd) return null;
        try
        {
            var (pl1, tau, pl2) = DecodePowerLimit(Msr(0x610), Msr(0x606));
            int offset = (int)((Msr(0x1A2) >> 24) & 0x7F);
            return (pl1, tau, pl2, _tjMax, offset < _tjMax - 40 ? offset : 0);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// MSR_PKG_POWER_LIMIT laut Intel SDM Bd. 4: PL1 Bits 14:0, an mit Bit 15, Zeitfenster Bits 23:17 (2^Y · (1 + Z/4) Zeiteinheiten);
    /// PL2 Bits 46:32, an mit Bit 47. Einheiten aus MSR_RAPL_POWER_UNIT: Leistung 1/2^(Bits 3:0) W, Zeit 1/2^(Bits 19:16) s.
    /// Abgeschaltete Grenzen sind NaN.
    /// </summary>
    internal static (double Pl1, double Pl1Seconds, double Pl2) DecodePowerLimit(ulong limit, ulong units)
    {
        double pu = Math.Pow(0.5, units & 0xF), tu = Math.Pow(0.5, (units >> 16) & 0xF);
        double pl1 = (limit & 0x8000) != 0 ? (limit & 0x7FFF) * pu : double.NaN;
        double pl2 = (limit & (1UL << 47)) != 0 ? ((limit >> 32) & 0x7FFF) * pu : double.NaN;
        int y = (int)((limit >> 17) & 0x1F), z = (int)((limit >> 22) & 3);
        double tau = double.IsNaN(pl1) ? double.NaN : Math.Pow(2, y) * (1 + z / 4.0) * tu;
        return (pl1, tau, pl2);
    }

    public CpuReading Read()
    {
        double temp = double.NaN, power = double.NaN, vcore = double.NaN, vsoc = double.NaN;
        var ccds = new List<(int, double)>();
        // die ganze Messung unter einer Sperre: einzeln wartete jeder der etwa 11 Werte bis zu 5 s, wenn ein anderes Programm sie hält
        if (_amd) Try(() => PawnIo.Locked(PawnIo.PciMutex, () =>
        {
            Try(() =>
            {
                uint t = Smn(0x59800);
                // −49 °C bei gesetztem Bereichsbit 19 oder TJ_SEL = 11b (Bits 17:16, neuere Zen), wie der Linux-Treiber k10temp
                double c = (t >> 21) * 0.125 - ((t & 0x80000) != 0 || (t & 0x30000) == 0x30000 ? 49 : 0) - _tctlOffset;
                if (c is > -20 and < 125) temp = c;
            });
            if (_ccdCount > 0)
                Try(() =>
                {
                    for (int i = 0; i < _ccdCount; i++)
                    {
                        uint v = Smn(_ccdBase + (uint)i * 4);
                        if ((v & 0x800) == 0 || v == 0xFFFFFFFF) continue; // 0xFFFFFFFF = PCI-Fehlerantwort, hat auch Bit 11
                        double c = (v & 0x7FF) * 0.125 - 49;
                        if (c is > -20 and < 125) ccds.Add((i, c));
                    }
                });
            if (_sviCore != 0)
                Try(() =>
                {
                    vcore = Svi(Smn(_sviCore));
                    vsoc = Svi(Smn(_sviSoc));
                });
            Try(() => power = Energy(Msr(0xC001029B) & 0xFFFFFFFF));
            return 0;
        }));
        else
        {
            Try(() =>
            {
                temp = PackageTemp(Msr(0x1B1), _tjMax);
            });
            Try(() => power = Energy(Msr(0x611) & 0xFFFFFFFF));
            Try(() =>
            {
                double v = ((Msr(0x198) >> 32) & 0xFFFF) / 8192.0;
                if (v is > 0.3 and < 2.0) vcore = v;
            });
        }
        return new CpuReading(temp, power, vcore, vsoc, [.. ccds]);
    }

    /// <summary>
    /// IA32_PACKAGE_THERM_STATUS: Abstand zu TjMax in Bits 23:16 (Maske 0xFF wie Linux coretemp ab Tiger Lake; bei älteren ist Bit 23
    /// reserviert und 0). Das Paket-Register hat kein Gültig-Bit (Bit 31 ist reserviert): Abstand 0 zählt nur mit Bit 0 (drosselt
    /// wegen Hitze), sonst zeigte ein leeres Register TjMax.
    /// </summary>
    internal static double PackageTemp(ulong s, int tjMax)
    {
        int below = (int)((s >> 16) & 0xFF);
        double c = tjMax - below;
        return (below > 0 || (s & 1) != 0) && c is > -20 and < 125 ? c : double.NaN;
    }

    private static void Try(Action a)
    {
        try { a(); } catch { /* dieser Wert fehlt dann */ }
    }

    /// <summary>Leistung aus dem Energiezähler (32 Bit, läuft über): Unterschied zum letzten Aufruf durch die vergangene Zeit.</summary>
    private double Energy(ulong raw)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double w = double.NaN;
        if (_lastTicks != 0)
        {
            ulong delta = raw >= _lastEnergy ? raw - _lastEnergy : raw + 0x100000000UL - _lastEnergy;
            double sec = (now - _lastTicks) / (double)System.Diagnostics.Stopwatch.Frequency;
            // nach einer Pause (niemand hat zugeschaut) wäre der Wert ein Mittel über die ganze Pause
            if (sec is > 0.05 and <= 5) w = delta * _energyUnit / sec;
            if (w is < 0 or > 1500) w = double.NaN;
        }
        _lastEnergy = raw;
        _lastTicks = now;
        return w;
    }

    /// <summary>SVI2-Telemetrie: VID in Bit 23..16, Spannung = 1,55 V − VID · 6,25 mV.</summary>
    internal static double Svi(uint reg)
    {
        double v = 1.55 - ((reg >> 16) & 0xFF) * 0.00625;
        return v is > 0.2 and < 2.0 ? v : double.NaN;
    }

    /// <summary>Manche frühen Ryzen melden Tctl absichtlich höher als die echte Temperatur (für die Lüftersteuerung).</summary>
    internal static double TctlOffset(string name)
    {
        string[] plus20 = ["1600X", "1700X", "1800X"];
        string[] plus27 = ["1900X", "1920X", "1950X", "2920X", "2950X", "2970WX", "2990WX"];
        if (plus27.Any(name.Contains)) return 27;
        if (plus20.Any(name.Contains)) return 20;
        if (name.Contains("2700X")) return 10;
        return 0;
    }

    /// <summary>
    /// Lage der CCD-Temperaturen je Familie und Modell (je CCD 4 Byte), wie der Linux-Treiber k10temp. Chips ohne CCD
    /// (Strix Point, Krackan, Strix Halo) fehlen; dort gibt es nur Tctl. Ob ein CCD bestückt ist, sagt Bit 11.
    /// </summary>
    internal static (uint Base, int Count) CcdLayout(int family, int model) => (family, model) switch
    {
        (0x17, 0x01 or 0x08 or 0x11 or 0x18) => (0x59954, 4),
        (0x17, 0x31 or 0x47 or 0x60 or 0x68 or 0x71) => (0x59954, 8),
        (0x17, >= 0xA0 and <= 0xAF) => (0x59B00, 8),
        (0x19, 0x00 or 0x01 or 0x08 or 0x21) or (0x19, >= 0x50 and <= 0x5F) => (0x59954, 8),
        (0x19, >= 0x40 and <= 0x4F) => (0x59B00, 8),
        (0x19, >= 0x60 and <= 0x7F) => (0x59B08, 8),
        (0x19, >= 0x10 and <= 0x1F) or (0x19, >= 0xA0 and <= 0xAF) => (0x59B00, 12),
        (0x1A, <= 0x1F) => (0x599F0, 16),
        (0x1A, >= 0x40 and <= 0x4F) => (0x59B08, 8),
        _ => (0, 0),
    };

    /// <summary>SVI2-Ebenen (Kern, SoC) für Zen 2 und 3 am Desktop; Zen 4 und 5 nutzen SVI3 ohne diese Telemetrie.</summary>
    internal static (uint Core, uint Soc) SviPlanes(int family, int model) => (family, model) switch
    {
        (0x17, 0x71) or (0x19, 0x21) => (0x5A010, 0x5A00C),
        (0x17, 0x01 or 0x08) => (0x5A00C, 0x5A010),
        _ => (0, 0),
    };
}
