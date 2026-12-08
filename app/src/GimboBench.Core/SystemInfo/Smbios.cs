using System.Runtime.InteropServices;

namespace GimboBench.Core.SystemInfo;

/// <summary>
/// Liest die SMBIOS-Tabelle der Firmware direkt (ohne Treiber, ohne Adminrechte): Referenztakt des Prozessors,
/// ECC, Rang, Datenbreite und Hersteller-Kennung (JEDEC) der Speichermodule.
/// </summary>
public static class Smbios
{
    public sealed record Memory(string Locator, string Bank, int TotalWidth, int DataWidth, int Rank, int TypeDetail, ushort MakerId, int ConfiguredMts, int VoltageMv, int MemoryType);

    public sealed record Data(int ExternalClockMhz, int MaxSpeedMhz, int EccType, List<Memory> Modules);

    public static Data? Read()
    {
        try
        {
            const uint rsmb = 0x52534D42; // 'RSMB'
            uint size = GetSystemFirmwareTable(rsmb, 0, null, 0);
            if (size == 0) return null;
            var buf = new byte[size];
            if (GetSystemFirmwareTable(rsmb, 0, buf, size) != size) return null;
            int len = BitConverter.ToInt32(buf, 4);
            return Parse(buf.AsSpan(8, Math.Min(len, buf.Length - 8)).ToArray());
        }
        catch
        {
            return null;
        }
    }

    internal static Data Parse(byte[] t)
    {
        int ext = 0, max = 0, ecc = 0;
        var mods = new List<Memory>();
        for (int p = 0; p + 4 <= t.Length;)
        {
            int type = t[p], len = t[p + 1];
            if (len < 4 || p + len > t.Length) break;
            var strings = Strings(t, p + len, out int next);
            string S(int off) => off < len && t[p + off] is > 0 and var i && i <= strings.Count ? strings[i - 1].Trim() : "";
            int W(int off) => off + 1 < len ? BitConverter.ToUInt16(t, p + off) : 0;
            switch (type)
            {
                case 4 when ext == 0:
                    ext = W(0x12);
                    max = W(0x14);
                    break;
                case 16:
                    if (len > 6 && t[p + 6] > ecc) ecc = t[p + 6];
                    break;
                case 17 when W(0x0C) is var sz && sz != 0 && sz != 0xFFFF:
                    mods.Add(new Memory(
                        S(0x10), S(0x11), W(0x08), W(0x0A),
                        len > 0x1B ? t[p + 0x1B] & 0x0F : 0,
                        W(0x13),
                        (ushort)W(0x2C),
                        W(0x20),
                        W(0x26),
                        len > 0x12 ? t[p + 0x12] : 0));
                    break;
                case 127:
                    return new Data(ext, max, ecc, mods);
            }
            p = next;
        }
        return new Data(ext, max, ecc, mods);
    }

    private static List<string> Strings(byte[] t, int start, out int next)
    {
        var list = new List<string>();
        int p = start;
        if (p + 1 < t.Length && t[p] == 0 && t[p + 1] == 0)
        {
            next = p + 2;
            return list;
        }
        while (p < t.Length)
        {
            int s = p;
            while (p < t.Length && t[p] != 0) p++;
            list.Add(System.Text.Encoding.ASCII.GetString(t, s, p - s));
            p++;
            if (p >= t.Length || t[p] == 0)
            {
                p++;
                break;
            }
        }
        next = p;
        return list;
    }

    /// <summary>
    /// Hersteller aus der JEDEC-Kennung (JEP106): unteres Byte = Anzahl Fortsetzungscodes (Bank − 1), oberes = Code mit Paritätsbit.
    /// Nur Hersteller, die bei Speichermodulen und -chips häufig sind.
    /// </summary>
    public static string? Jedec(ushort id)
    {
        if (id == 0 || id == 0xFFFF) return null;
        int bank = (id & 0x7F) + 1, code = id >> 8;
        return (bank, code) switch
        {
            (1, 0xCE) => "Samsung",
            (1, 0xAD) => "SK hynix",
            (1, 0x2C) => "Micron",
            (2, 0x98) => "Kingston",
            (3, 0x9E) => "Corsair",
            (5, 0xCD) => "G.Skill",
            (5, 0xCB) => "ADATA",
            (5, 0xEF) => "TeamGroup",
            (6, 0x9B) => "Crucial",
            (4, 0x0B) => "Nanya",
            (11, 0x91) => "CXMT",
            _ => null,
        };
    }

    /// <summary>Hersteller aus dem Anfang der Teilenummer, wenn die Firmware keinen nennt (häufig bei AMD-Boards).</summary>
    public static string? MakerFromPart(string part)
    {
        part = part.Trim().ToUpperInvariant();
        (string Prefix, string Maker)[] known =
        [
            ("F3-", "G.Skill"), ("F4-", "G.Skill"), ("F5-", "G.Skill"),
            ("CMK", "Corsair"), ("CMW", "Corsair"), ("CMH", "Corsair"), ("CMT", "Corsair"), ("CMR", "Corsair"), ("CMN", "Corsair"), ("CMSX", "Corsair"),
            ("KF", "Kingston"), ("KHX", "Kingston"), ("KVR", "Kingston"), ("KCP", "Kingston"),
            ("CT", "Crucial"), ("BL", "Crucial"),
            ("LD4", "Lexar"), ("LD5", "Lexar"),
            ("TF", "TeamGroup"), ("TLZ", "TeamGroup"), ("FF", "TeamGroup"), ("TED", "TeamGroup"), ("TPD", "TeamGroup"),
            ("AX4", "ADATA"), ("AX5", "ADATA"), ("AD4", "ADATA"), ("AD5", "ADATA"),
            ("M378", "Samsung"), ("M471", "Samsung"), ("M321", "Samsung"), ("M323", "Samsung"), ("M425", "Samsung"),
            ("HMA", "SK hynix"), ("HMC", "SK hynix"),
            ("MTA", "Micron"), ("MTC", "Micron"),
            ("PVS", "Patriot"), ("PSD", "Patriot"), ("PVB", "Patriot"),
        ];
        foreach (var (pre, maker) in known)
            if (part.StartsWith(pre, StringComparison.Ordinal)) return maker;
        return null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[]? buffer, uint size);
}
