using System.Runtime.InteropServices;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;
using Microsoft.Win32.SafeHandles;

namespace GimboBench.Core.LowLevel;

/// <summary>Zustand eines Laufwerks laut SMART (SATA) bzw. Health-Log (NVMe). NaN/-1 = nicht gemeldet.</summary>
public sealed record DiskHealthInfo(string Model, string Bus)
{
    public double Temp { get; init; } = double.NaN;
    /// <summary>Verbleibende Lebensdauer in % (NVMe: 100 − „Percentage Used“; SATA: normierter Verschleißwert, falls bekannt).</summary>
    public int LifeLeft { get; init; } = -1;
    public int Spare { get; init; } = -1;
    public long PowerOnHours { get; init; } = -1;
    public long PowerCycles { get; init; } = -1;
    public long UnsafeShutdowns { get; init; } = -1;
    public long MediaErrors { get; init; } = -1;
    public long Reallocated { get; init; } = -1;
    public long Pending { get; init; } = -1;
    /// <summary>Datenträger-Nummer in Windows.</summary>
    public int Number { get; init; }
    public double WrittenBytes { get; init; } = double.NaN;
    public double ReadBytes { get; init; } = double.NaN;
    public int CriticalWarning { get; init; } = -1;
    /// <summary>Durchschnittliche Lösch-/Schreibzyklen je Block (SATA-Attribut 173), sonst -1.</summary>
    public long EraseCycles { get; init; } = -1;
    /// <summary>Nur SATA, zur Entwicklung (--pmdump): alle Attribute mit normiertem und rohem Wert.</summary>
    public Dictionary<int, (int Current, long Raw)>? RawAttributes { get; init; }
}

/// <summary>
/// Liest den Zustand der Laufwerke direkt vom Gerät: NVMe über die Protokoll-Abfrage von Windows (Health-Log 02h),
/// SATA über SMART READ ATTRIBUTES. Braucht Administratorrechte (läuft im Hilfsprozess), nur lesend.
/// </summary>
public static class DiskHealth
{
    public static List<DiskHealthInfo> ReadAll()
    {
        var list = new List<DiskHealthInfo>();
        for (int n = 0; n < 32; n++)
        {
            using var h = CreateFile($@"\\.\PhysicalDrive{n}", 0xC0000000, 3, 0, 3, 0, 0);
            if (h.IsInvalid)
            {
                continue;
            }
            try
            {
                var (model, bus) = Describe(h);
                if (model.Length == 0) continue;
                var info = bus == 17 ? Nvme(h, model) : bus is 11 or 3 or 1 ? Sata(h, model) : null;
                if (info != null) list.Add(info with { Number = n });
            }
            catch
            {
                // dieses Laufwerk ohne Zustand
            }
        }
        return list;
    }

    /// <summary>Als Gruppe für die Systemseite: je Laufwerk ein Abschnitt.</summary>
    public static InfoGroup? ToGroup(List<DiskHealthInfo> disks)
    {
        if (disks.Count == 0) return null;
        var g = new InfoGroup { Key = "smart", De = "Laufwerkszustand (SMART)", En = "Drive health (SMART)", Advanced = false };
        foreach (var d in disks)
        {
            string sec = $"{d.Model} · {(d.Bus == "NVMe" ? "NVMe" : "SATA")}";
            // zwei gleiche Laufwerke: ohne Nummer landeten beide in einem Abschnitt
            if (disks.Count(o => o.Model == d.Model) > 1) sec += L.T($" · Datenträger {d.Number}", $" · disk {d.Number}");
            void A(string de, string en, string? v, bool adv = false)
            {
                if (!string.IsNullOrEmpty(v)) g.Add(de, en, v, adv, sec);
            }
            A("Zustand", "Condition", Condition(d));
            A("Temperatur", "Temperature", double.IsNaN(d.Temp) ? null : $"{d.Temp:0} °C");
            A("Lebensdauer übrig", "Life left", d.LifeLeft >= 0 ? L.T($"{d.LifeLeft} % (laut Laufwerk)", $"{d.LifeLeft} % (as reported by the drive)") : null);
            A("Reserve", "Spare", d.Spare >= 0 ? $"{d.Spare} %" : null, true);
            A("Betriebsstunden", "Power-on hours", d.PowerOnHours >= 0 ? L.T($"{Fmt.N0(d.PowerOnHours)} h ({Days(d.PowerOnHours)})", $"{Fmt.N0(d.PowerOnHours)} h ({Days(d.PowerOnHours)})") : null);
            A("Einschaltvorgänge", "Power cycles", d.PowerCycles >= 0 ? Fmt.N0(d.PowerCycles) : null, true);
            A("Geschrieben", "Written", double.IsNaN(d.WrittenBytes) ? null : Tb(d.WrittenBytes));
            A("Gelesen", "Read", double.IsNaN(d.ReadBytes) ? null : Tb(d.ReadBytes), true);
            A("Löschzyklen je Block (Schnitt)", "Erase cycles per block (average)", d.EraseCycles >= 0 ? Fmt.N0(d.EraseCycles) : null, true);
            A("Unsauber ausgeschaltet", "Unsafe shutdowns", d.UnsafeShutdowns >= 0 ? Fmt.N0(d.UnsafeShutdowns) : null, true);
            A("Medienfehler", "Media errors", d.MediaErrors >= 0 ? Fmt.N0(d.MediaErrors) : null, true);
            A("Ersetzte Sektoren", "Reallocated sectors", d.Reallocated >= 0 ? Fmt.N0(d.Reallocated) : null, true);
            A("Wartende Sektoren", "Pending sectors", d.Pending >= 0 ? Fmt.N0(d.Pending) : null, true);
        }
        int warn = disks.Count(d => Condition(d) != L.T("gut", "good"));
        g.Headline = warn == 0 ? L.T($"{disks.Count} Laufwerke in Ordnung", $"{disks.Count} drives fine") : L.T($"{warn} mit Auffälligkeiten", $"{warn} with issues");
        if (disks.Count == 1 && warn == 0) g.Headline = L.T("in Ordnung", "fine");
        return g;
    }

    private static string Days(long h) => h < 48 ? L.T($"{h} Stunden", $"{h} hours") : h < 24 * 400 ? L.T($"{h / 24} Tage", $"{h / 24} days") : L.T($"{h / 24.0 / 365:0.0} Jahre", $"{h / 24.0 / 365:0.0} years");

    private static string Tb(double bytes) => bytes >= 1e12 ? $"{(bytes / 1e12).ToString("0.0", L.Culture)} TB" : $"{Fmt.N0(bytes / 1e9)} GB";

    /// <summary>Kurzurteil: kritische Warnung, Fehler oder wenig Lebensdauer fallen auf.</summary>
    internal static string Condition(DiskHealthInfo d)
    {
        var issues = new List<string>();
        if (d.CriticalWarning > 0) issues.Add(L.T("Laufwerk meldet eine Warnung", "drive reports a warning"));
        if (d.MediaErrors > 0) issues.Add(L.T("Medienfehler", "media errors"));
        if (d.Reallocated > 0) issues.Add(L.T("ersetzte Sektoren", "reallocated sectors"));
        if (d.Pending > 0) issues.Add(L.T("wartende Sektoren", "pending sectors"));
        if (d.LifeLeft is >= 0 and < 10) issues.Add(L.T("kaum noch Lebensdauer", "almost worn out"));
        if (d.Temp >= 70) issues.Add(L.T("sehr warm", "very hot"));
        return issues.Count == 0 ? L.T("gut", "good") : string.Join(", ", issues);
    }

    private const uint IoctlStorageQueryProperty = 0x2D1400;
    private const uint SmartRcvDriveData = 0x7C088;

    private static (string Model, int Bus) Describe(SafeFileHandle h)
    {
        var q = new byte[12];
        var o = new byte[1024];
        if (!DeviceIoControl(h, IoctlStorageQueryProperty, q, q.Length, o, o.Length, out int got, 0) || got < 36) return ("", 0);
        int vendorOff = BitConverter.ToInt32(o, 12), productOff = BitConverter.ToInt32(o, 16), bus = BitConverter.ToInt32(o, 28);
        string Str(int off) => off > 0 && off < got
            ? System.Text.Encoding.ASCII.GetString(o, off, (Array.IndexOf(o, (byte)0, off, got - off) is var end and >= 0 ? end : got) - off).Trim() : "";
        var vendor = Str(vendorOff);
        var product = Str(productOff);
        var model = vendor.Length > 0 && !product.StartsWith(vendor, StringComparison.OrdinalIgnoreCase) && vendor != "NVMe" ? $"{vendor} {product}" : product;
        return (model.Trim(), bus);
    }

    private static DiskHealthInfo? Nvme(SafeFileHandle h, string model)
    {
        foreach (int property in new[] { 50, 49 })
        {
            var q = new byte[8 + 40 + 512];
            BitConverter.TryWriteBytes(q.AsSpan(0), property);
            BitConverter.TryWriteBytes(q.AsSpan(8), 3); // NVMe
            BitConverter.TryWriteBytes(q.AsSpan(12), 2); // Log-Seite
            BitConverter.TryWriteBytes(q.AsSpan(16), 2); // Health-Log 02h
            BitConverter.TryWriteBytes(q.AsSpan(24), 40); // ProtocolDataOffset: Daten direkt hinter der Beschreibung
            BitConverter.TryWriteBytes(q.AsSpan(28), 512); // ProtocolDataLength
            var o = new byte[q.Length];
            if (!DeviceIoControl(h, IoctlStorageQueryProperty, q, q.Length, o, o.Length, out int got, 0) || got < 48 + 192) continue;
            int off = 8 + BitConverter.ToInt32(o, 8 + 16);
            if (off < 48 || off + 192 > got) off = 48;
            var d = new byte[512];
            Array.Copy(o, off, d, 0, Math.Min(512, o.Length - off));
            long U64(int i) => (long)Math.Min(BitConverter.ToUInt64(d, i), long.MaxValue);
            int kelvin = BitConverter.ToUInt16(d, 1);
            return new DiskHealthInfo(model, "NVMe")
            {
                CriticalWarning = d[0],
                Temp = kelvin is > 200 and < 400 ? kelvin - 273 : double.NaN,
                Spare = d[3] <= 100 ? d[3] : -1,
                LifeLeft = Math.Max(0, 100 - d[5]),
                ReadBytes = U64(32) * 512000.0,
                WrittenBytes = U64(48) * 512000.0,
                PowerCycles = U64(112),
                PowerOnHours = U64(128),
                UnsafeShutdowns = U64(144),
                MediaErrors = U64(160),
            };
        }
        return null;
    }

    private static DiskHealthInfo? Sata(SafeFileHandle h, string model)
    {
        // SENDCMDINPARAMS (gepackt): Puffergröße, IDE-Register (READ ATTRIBUTES), Laufwerk, Reserve
        var q = new byte[33];
        BitConverter.TryWriteBytes(q.AsSpan(0), 512);
        q[4] = 0xD0; q[5] = 1; q[6] = 1; q[7] = 0x4F; q[8] = 0xC2; q[9] = 0xA0; q[10] = 0xB0;
        var o = new byte[16 + 512];
        if (!DeviceIoControl(h, SmartRcvDriveData, q, q.Length, o, o.Length, out int got, 0) || got < 16 + 362) return null;
        var attrs = new Dictionary<int, (int Current, long Raw)>();
        for (int i = 0; i < 30; i++)
        {
            int b = 16 + 2 + i * 12;
            int id = o[b];
            if (id == 0) continue;
            long raw = 0;
            for (int k = 5; k >= 0; k--) raw = (raw << 8) | o[b + 5 + k];
            attrs[id] = (o[b + 3], raw);
        }
        if (attrs.Count == 0) return null;
        long Raw(int id) => attrs.TryGetValue(id, out var a) ? a.Raw : -1;
        double temp = double.NaN;
        foreach (int id in new[] { 194, 190 })
            if (attrs.TryGetValue(id, out var t) && (t.Raw & 0xFF) is > 0 and < 100)
            {
                temp = t.Raw & 0xFF;
                break;
            }
        bool hdd = IsHdd(h);
        long hours = Raw(9) is >= 0 and var hr ? hr & 0xFFFFFFFF : -1;
        return new DiskHealthInfo(model, "SATA")
        {
            Temp = temp,
            LifeLeft = hdd ? -1 : Life(model, attrs),
            PowerOnHours = hours,
            PowerCycles = Raw(12) is >= 0 and var pc ? pc & 0xFFFFFFFF : -1,
            UnsafeShutdowns = Raw(192) is >= 0 and var us ? us & 0xFFFFFFFF : Raw(174) is >= 0 and var us2 ? us2 & 0xFFFFFFFF : -1,
            Reallocated = Raw(5) is >= 0 and var re ? re & 0xFFFFFFFF : -1,
            Pending = Raw(197) is >= 0 and var pe ? pe & 0xFFFFFFFF : -1,
            WrittenBytes = Written(model, Raw(241), Raw(246), hdd),
            EraseCycles = Raw(173) is > 0 and < 1000000 and var ec ? ec : -1,
            RawAttributes = attrs,
        };
    }

    /// <summary>Lebensdauer einer SSD in Prozent, -1 = unbekannt. Bei Festplatten heißen dieselben Nummern Temperatur und Lesefehler.</summary>
    internal static int Life(string model, Dictionary<int, (int Current, long Raw)> attrs)
    {
        // 233 ist nur bei Intel die Abnutzung; bei WD/SanDisk ein Schreibzähler, dessen Normalwert immer bei 100 steht
        bool intel = model.Contains("INTEL", StringComparison.OrdinalIgnoreCase) || model.StartsWith("SSDSC", StringComparison.OrdinalIgnoreCase);
        // 202 ist bei Samsung ein Ausnahmezustand, dessen Normalwert bei 100 steht (Server-SSDs wie PM863); die Abnutzung steht in 177
        bool samsung = model.Contains("SAMSUNG", StringComparison.OrdinalIgnoreCase) || model.StartsWith("MZ", StringComparison.Ordinal);
        foreach (int id in samsung ? new[] { 177 } : intel ? new[] { 231, 202, 177, 233 } : new[] { 231, 202, 177 })
            if (attrs.TryGetValue(id, out var w) && w.Current is > 0 and <= 100) return w.Current;
        return -1;
    }

    /// <summary>Festplatte mit drehenden Scheiben (laut Windows kostet der Zugriff Suchzeit); im Zweifel nein.</summary>
    internal static bool IsHdd(SafeFileHandle h)
    {
        var q = new byte[12];
        q[0] = 7; // StorageDeviceSeekPenaltyProperty
        var o = new byte[12];
        return DeviceIoControl(h, IoctlStorageQueryProperty, q, q.Length, o, o.Length, out int got, 0) && got >= 9 && o[8] != 0;
    }

    /// <summary>Geschriebene Datenmenge: Attribut 241 zählt je nach Hersteller Sektoren (512 Byte), GiB oder 32 MiB.</summary>
    // shortcut: nur Hersteller mit bekannter Einheit, sonst bleibt die Zeile leer statt um das Tausendfache daneben; neue Hersteller nachtragen, sobald belegt
    internal static double Written(string model, long a241, long a246, bool hdd = false)
    {
        if (hdd && !model.StartsWith("ST", StringComparison.Ordinal)) return double.NaN; // die Einheiten unten sind an SSDs belegt; WD-Festplatten zählen Sektoren
        bool Has(string s) => model.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("Crucial") || Has("Micron") || model.StartsWith("CT", StringComparison.Ordinal)) return a246 > 0 ? a246 * 512.0 : double.NaN;
        if (a241 <= 0) return double.NaN;
        if (Has("SanDisk") || model.StartsWith("WD", StringComparison.OrdinalIgnoreCase) || Has("Kingston")) return a241 * 1073741824.0;
        if (Has("INTEL") || model.StartsWith("SSDSC", StringComparison.OrdinalIgnoreCase)) return a241 * 33554432.0;
        if (Has("Samsung") || model.StartsWith("ST", StringComparison.Ordinal)) return a241 * 512.0;
        return double.NaN;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[]? inBuf, int inSize, byte[]? outBuf, int outSize, out int returned, nint overlapped);
}
