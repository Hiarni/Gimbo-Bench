using System.Management;
using System.Text;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>
/// SPD der Speichermodule über den SMBus (PawnIO SmbusPIIX4 auf AMD, SmbusI801 auf Intel).
/// Gelesen wird nur; geschrieben wird ausschließlich die Seitenwahl (DDR4: Adressen 0x36/0x37, DDR5: Register MR11 des SPD-Hubs),
/// danach immer zurück auf Seite 0. Nie in den Speicher des Moduls selbst.
/// </summary>
public static class Spd
{
    private const int ByteData = 2, RdBit = 1, WrBit = 0;

    public static List<InfoGroup> Read()
    {
        using var bus = PawnIo.Open(CpuDetails.IsAmd ? "SmbusPIIX4" : "SmbusI801");
        return PawnIo.Locked(PawnIo.SmbusMutex, () => ReadAll(bus));
    }

    private static int? Get(PawnIo bus, int addr, int reg)
    {
        try
        {
            return (int)(bus.Execute("ioctl_smbus_xfer", [(ulong)addr, RdBit, (ulong)reg, ByteData], 1)[0] & 0xFF);
        }
        catch
        {
            return null;
        }
    }

    private static void Put(PawnIo bus, int addr, int reg, int value)
    {
        try
        {
            bus.Execute("ioctl_smbus_xfer", [(ulong)addr, WrBit, (ulong)reg, ByteData, (ulong)value], 0);
        }
        catch
        {
            // DDR4-Seitenwahl wird oft nicht bestätigt; ob sie gewirkt hat, prüft der Aufrufer
        }
    }

    private static List<InfoGroup> ReadAll(PawnIo bus)
    {
        var raw = new List<(int Addr, byte[] Data)>();
        for (int addr = 0x50; addr <= 0x57; addr++)
        {
            if (Get(bus, addr, 0) is not int b0) continue;
            // DDR5: SPD-Hub SPD5118 meldet sich in MR0/MR1 mit 0x51 0x18
            if (b0 == 0x51 && Get(bus, addr, 1) == 0x18)
            {
                if (ReadDdr5(bus, addr) is { } d5) raw.Add((addr, d5));
            }
            else if (ReadDdr4(bus, addr) is { } d4)
            {
                raw.Add((addr, d4));
            }
        }
        var slots = Slots();
        var list = new List<InfoGroup>();
        int n = 0;
        foreach (var (addr, d) in raw)
        {
            n++;
            var g = d[2] == 0x12 ? Ddr5(d, n) : Ddr4(d, n);
            if (g == null) continue;
            var part = g.Rows.FirstOrDefault(r => r.De == "Teilenummer")?.Value;
            if (part != null && slots.FirstOrDefault(s => s.Part.Equals(part, StringComparison.OrdinalIgnoreCase) && !s.Used) is { } slot)
            {
                slot.Used = true;
                g.Rows.Insert(0, new InfoRow("Steckplatz", "Slot", slot.Name));
            }
            list.Add(g);
        }
        return list;
    }

    private sealed class Slot(string name, string part)
    {
        public string Name { get; } = name;
        public string Part { get; } = part;
        public bool Used { get; set; }
    }

    private static List<Slot> Slots()
    {
        var list = new List<Slot>();
        try
        {
            using var s = new ManagementObjectSearcher("SELECT BankLabel, DeviceLocator, PartNumber FROM Win32_PhysicalMemory");
            foreach (var o in s.Get())
                list.Add(new Slot($"{o["BankLabel"]} {o["DeviceLocator"]}".Replace("P0 ", "").Replace("CHANNEL", L.T("Kanal", "Channel")).Trim(), (o["PartNumber"]?.ToString() ?? "").Trim()));
        }
        catch
        {
            // ohne Steckplatz-Namen
        }
        return list;
    }

    // ------------------------------------------------------------------ Lesen

    /// <summary>DDR4 (EE1004): zwei Seiten zu 256 Byte; Seitenwahl für alle Module über 0x36 (Seite 0) bzw. 0x37 (Seite 1).</summary>
    private static byte[]? ReadDdr4(PawnIo bus, int addr)
    {
        var d = new byte[512];
        try
        {
            Put(bus, 0x36, 0, 0);
            for (int i = 0; i < 256; i++) d[i] = (byte)(Get(bus, addr, i) ?? 0);
            if (d[2] is not (0x0C or 0x0E)) return null;
            Put(bus, 0x37, 0, 0);
            // gewirkt? Seite 1 sieht anders aus als Seite 0
            int same = 0;
            for (int i = 0; i < 256; i++)
            {
                d[256 + i] = (byte)(Get(bus, addr, i) ?? 0);
                if (d[256 + i] == d[i]) same++;
            }
            if (same == 256) Array.Clear(d, 256, 256);
            return d;
        }
        finally
        {
            Put(bus, 0x36, 0, 0);
        }
    }

    /// <summary>DDR5 (SPD5118): 1024 Byte in 8 Seiten zu 128 Byte; Seite über MR11, Daten ab Register 0x80.</summary>
    private static byte[]? ReadDdr5(PawnIo bus, int addr)
    {
        if (Get(bus, addr, 0x0B) is not int mr11) return null;
        // 2-Byte-Adressierung (Bit 3) lässt sich so nicht lesen: nicht anfassen
        if ((mr11 & 0x08) != 0) return null;
        var d = new byte[1024];
        try
        {
            for (int page = 0; page < 8; page++)
            {
                Put(bus, addr, 0x0B, page);
                // Seitenwahl gesperrt (z. B. SPD-Schreibschutz im BIOS): sonst wären alle Seiten Kopien von Seite 0
                if (Get(bus, addr, 0x0B) is not int now || (now & 0x07) != page) return null;
                for (int i = 0; i < 128; i++) d[page * 128 + i] = (byte)(Get(bus, addr, 0x80 + i) ?? 0);
            }
            return d[2] == 0x12 ? d : null;
        }
        finally
        {
            Put(bus, addr, 0x0B, mr11 & 0x07);
        }
    }

    // ------------------------------------------------------------------ Auswerten

    private static string Ascii(byte[] d, int from, int len) =>
        Encoding.ASCII.GetString(d, from, len).Trim('\0', ' ', '\xFF');

    private static string? Maker(byte bank, byte code) => Smbios.Jedec((ushort)((code << 8) | (bank & 0x7F)));

    private static string Date(byte year, byte week) =>
        year is 0 or 0xFF || week is 0 or 0xFF ? "" : L.T($"KW {week:X} / 20{year:X2}", $"week {week:X} / 20{year:X2}");

    /// <summary>Übliche Geschwindigkeitsstufen (JEDEC und XMP/EXPO): tCK steht im SPD auf ganze Pikosekunden gekürzt, daher zur nächsten Stufe.</summary>
    private static readonly int[] Grades =
    [
        1600, 1866, 2133, 2400, 2666, 2800, 2933, 3000, 3200, 3333, 3400, 3466, 3600, 3733, 3800, 3866, 4000, 4133, 4266, 4400, 4600, 4700, 4800, 5000, 5066, 5133, 5333,
        .. Enumerable.Range(0, 41).Select(i => 4000 + i * 200),
    ];

    internal static string Mts(double tckPs)
    {
        if (tckPs <= 0) return "?";
        double raw = 2_000_000 / tckPs;
        int best = Grades.MinBy(g => Math.Abs(g - raw));
        return Math.Abs(best - raw) / raw < 0.015 ? best.ToString() : $"{Math.Round(raw / 100) * 100:0}";
    }

    private static string Volt(double v) => v.ToString("0.000", L.Culture) + " V";

    /// <summary>
    /// Zeit in Takte umrechnen wie JEDEC: tCK ist im SPD gekürzt, deshalb mit Schutzabstand aufrunden
    /// (DDR4 2,5 %: „+ 974“, DDR5 0,3 %: „* 997 … + 1000“), sonst würde aus CL30 bei 6000 MT/s CL31.
    /// </summary>
    internal static int Cyc(double ps, double tck, bool ddr5) =>
        tck <= 0 || ps <= 0 ? 0
        : ddr5 ? (int)Math.Floor((ps * 997 / tck + 1000) / 1000)
        : (int)Math.Floor((ps * 1000 / tck + 974) / 1000);

    private static InfoGroup? Ddr4(byte[] d, int n)
    {
        static double T(byte mtb, byte fine) => mtb * 125 + (sbyte)fine;
        var g = new InfoGroup { Key = $"spd{n}", De = $"Speichermodul {n} (SPD)", En = $"Memory module {n} (SPD)", Advanced = true };
        var part = Ascii(d, 329, 20);
        var maker = Maker(d[320], d[321]) ?? Smbios.MakerFromPart(part);
        g.Headline = $"{maker} {part}".Trim();
        g.Add("Modulhersteller", "Module maker", maker);
        g.Add("Teilenummer", "Part number", part);
        g.Add("Hergestellt", "Manufactured", Date(d[323], d[324]));
        int density = (d[4] & 0x0F) switch { 4 => 4, 5 => 8, 6 => 16, 7 => 32, 8 => 12, 9 => 24, _ => 0 };
        int width = 4 << (d[12] & 7), ranks = ((d[12] >> 3) & 7) + 1;
        int bus = 8 << (d[13] & 7);
        // gestapelte Chips (3DS, Byte 6 Bits 1–0 = 10b): jede Lage ist ein eigener logischer Rank
        int dies = (d[6] & 3) == 2 ? ((d[6] >> 4) & 7) + 1 : 1;
        long sizeGb = density > 0 ? (long)density * bus / width * ranks * dies / 8 : 0;
        var dram = Maker(d[350], d[351]);
        g.Add("Speicherchips", "DRAM chips", string.Join(" · ", new[] { dram ?? "", density > 0 ? $"{density} Gbit" : "", $"x{width}" }.Where(x => x.Length > 0)));
        g.Add("Aufbau", "Organization", $"{(ranks == 1 ? "Single" : ranks == 2 ? "Dual" : ranks + "×")} Rank" + (sizeGb > 0 ? $" · {sizeGb} GB" : "") + ((d[13] >> 3 & 3) == 1 ? " · ECC" : ""));
        g.Add("Bauart", "Type", (d[3] & 0x0F) switch { 1 => "RDIMM", 2 => "UDIMM", 3 => "SO-DIMM", 4 => "LRDIMM", _ => "" });
        double tck = T(d[18], d[125]);
        double taa = T(d[24], d[123]), trcd = T(d[25], d[122]), trp = T(d[26], d[121]);
        g.Add("JEDEC-Grundwerte", "JEDEC base", $"DDR4-{Mts(tck)} · {Cyc(taa, tck, false)}-{Cyc(trcd, tck, false)}-{Cyc(trp, tck, false)} · {Volt(1.2)}");
        // XMP 2.0 auf Seite 1: Kopf bei 384 (0x0C 0x4A), Profile bei 393 und 440
        if (d[384] == 0x0C && d[385] == 0x4A)
        {
            for (int p = 0; p < 2; p++)
            {
                if ((d[386] & (1 << p)) == 0) continue;
                int b = p == 0 ? 393 : 440;
                double v = (d[b] >> 7) + (d[b] & 0x7F) / 100.0;
                double xtck = T(d[b + 3], d[b + 38]);
                double xaa = T(d[b + 8], d[b + 37]), xrcd = T(d[b + 9], d[b + 36]), xrp = T(d[b + 10], d[b + 35]);
                double xras = (((d[b + 11] & 0x0F) << 8) | d[b + 12]) * 125.0;
                g.Add($"XMP-Profil {p + 1}", $"XMP profile {p + 1}",
                    $"DDR4-{Mts(xtck)} · {Cyc(xaa, xtck, false)}-{Cyc(xrcd, xtck, false)}-{Cyc(xrp, xtck, false)}-{Cyc(xras, xtck, false)} · {Volt(v)}");
            }
        }
        return g;
    }

    private static InfoGroup? Ddr5(byte[] d, int n)
    {
        static int W(byte[] d, int i) => d[i] | (d[i + 1] << 8);
        static double V5(byte b) => ((b >> 5) & 7) + (b & 0x1F) * 0.05;
        var g = new InfoGroup { Key = $"spd{n}", De = $"Speichermodul {n} (SPD)", En = $"Memory module {n} (SPD)", Advanced = true };
        var part = Ascii(d, 521, 30);
        var maker = Maker(d[512], d[513]) ?? Smbios.MakerFromPart(part);
        g.Headline = $"{maker} {part}".Trim();
        g.Add("Modulhersteller", "Module maker", maker);
        g.Add("Teilenummer", "Part number", part);
        g.Add("Hergestellt", "Manufactured", Date(d[515], d[516]));
        g.Add("Speicherchips", "DRAM chips", Maker(d[552], d[553]));
        double tck = W(d, 20);
        g.Add("JEDEC-Grundwerte", "JEDEC base", $"DDR5-{Mts(tck)} · {Cyc(W(d, 30), tck, true)}-{Cyc(W(d, 32), tck, true)}-{Cyc(W(d, 34), tck, true)}-{Cyc(W(d, 36), tck, true)}");
        // XMP 3.0: Kopf bei 640, Profile ab 704 zu je 64 Byte
        if (d[640] == 0x0C && d[641] == 0x4A)
        {
            for (int p = 0; p < 3; p++)
            {
                if ((d[643] & (1 << p)) == 0) continue;
                int b = 704 + p * 64;
                double xtck = W(d, b + 5);
                if (xtck <= 0) continue;
                g.Add($"XMP-Profil {p + 1}", $"XMP profile {p + 1}", $"DDR5-{Mts(xtck)} · CL{Cyc(W(d, b + 13), xtck, true)} · {Volt(V5(d[b + 1]))}");
            }
        }
        // EXPO: „EXPO“ bei 832, Profile bei 842 und 882 zu je 40 Byte
        if (Encoding.ASCII.GetString(d, 832, 4) == "EXPO")
        {
            for (int p = 0; p < 2; p++)
            {
                if ((d[837] & (1 << p)) == 0) continue;
                int b = p == 0 ? 842 : 882;
                double xtck = W(d, b + 4);
                if (xtck <= 0) continue;
                g.Add($"EXPO-Profil {p + 1}", $"EXPO profile {p + 1}", $"DDR5-{Mts(xtck)} · {Volt(V5(d[b]))}");
            }
        }
        return g;
    }
}
