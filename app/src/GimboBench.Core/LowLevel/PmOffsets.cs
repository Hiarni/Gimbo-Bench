namespace GimboBench.Core.LowLevel;

/// <summary>
/// Wo in der PM-Tabelle der SMU welche Werte stehen (Byte-Offsets, je ein float32). Hängt von der Tabellenversion ab;
/// unbekannte Versionen zeigen nichts statt falscher Werte. −1 = gibt es in dieser Version nicht.
/// Grenzen (Ppt, Tdc, Edc, Thm): Grenzwert am Offset, aktueller Wert 4 Byte dahinter.
/// </summary>
public sealed record PmOffsets(bool Known, int Fclk = -1, int Uclk = -1, int Mclk = -1, int Vsoc = -1, int Vddp = -1, int VddgIod = -1, int VddgCcd = -1,
                               int Vmisc = -1, int Ppt = -1, int Tdc = -1, int Edc = -1, int Thm = -1, int Fmax = -1)
{
    public static PmOffsets For(int family, uint version)
    {
        return (version >> 16) switch
        {
            // Zen 2 Matisse (Ryzen 3000): je nach Unterversion verschoben; nur ein VDDG
            0x24 => (version & 0xFF) switch
            {
                0x03 when (version & 0xFF00) == 0 => new PmOffsets(true, Fclk: 0xB0, Uclk: 0xB8, Mclk: 0xBC, Vsoc: 0xA4, Vddp: 0x1E4, VddgIod: 0x1E8),
                0x02 => new PmOffsets(true, Fclk: 0xBC, Uclk: 0xC4, Mclk: 0xC8, Vsoc: 0xB0, Vddp: 0x1F0, VddgIod: 0x1F4),
                0x03 => new PmOffsets(true, Fclk: 0xC0, Uclk: 0xC8, Mclk: 0xCC, Vsoc: 0xB4, Vddp: 0x1F4, VddgIod: 0x1F8, Ppt: 0x00, Tdc: 0x08, Edc: 0x20, Thm: 0x10),
                _ => new PmOffsets(false),
            },
            // Zen 3 Vermeer (Ryzen 5000)
            // (0x238 sieht nach Fmax aus, schwankt aber mit der Last: bewusst nicht genutzt)
            0x38 => new PmOffsets(true, Fclk: 0xC0, Uclk: 0xC8, Mclk: 0xCC, Vsoc: 0xB4, Vddp: 0x224, VddgIod: 0x228, VddgCcd: 0x22C,
                                  Ppt: 0x00, Tdc: 0x08, Edc: 0x20, Thm: 0x10),
            // Zen 4 Raphael (Ryzen 7000); 0x540208 ist um 4 Byte verschoben
            0x54 when version == 0x540208 => new PmOffsets(true, Fclk: 0x11C, Uclk: 0x12C, Mclk: 0x13C, Vsoc: 0xD4, Vddp: 0x434, Vmisc: 0xE8),
            0x54 => new PmOffsets(true, Fclk: 0x118, Uclk: 0x128, Mclk: 0x138, Vsoc: 0xD0, Vddp: 0x430, Vmisc: 0xE4),
            // Zen 5 Granite Ridge (Ryzen 9000)
            0x62 => new PmOffsets(true, Fclk: 0x11C, Uclk: 0x12C, Mclk: 0x13C, Vsoc: 0xD8, Vddp: 0x434, VddgIod: 0x40C, VddgCcd: 0x414, Vmisc: 0xEC),
            _ => new PmOffsets(false),
        };
    }
}
