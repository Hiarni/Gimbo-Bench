using GimboBench.Core.LowLevel;
using GimboBench.Core.SystemInfo;

namespace GimboBench.Core.Tests;

public class HardwareTests
{
    [Fact]
    public void OldFirmwareDdr3ClockAndGroupHints()
    {
        Assert.Equal(1600, Machine.MtPerSec(800, 1600, 24));  // DDR3, Firmware meldet MHz
        Assert.Equal(1600, Machine.MtPerSec(1600, 1600, 24));
        Assert.Equal(2133, Machine.MtPerSec(1066, 2133, 24)); // krummer Nenntakt: nicht 2132 (sonst „läuft langsamer“)
        Assert.Equal(667, Machine.MtPerSec(333, 667, 21));
        Assert.Equal(1600, Machine.MtPerSec(1600, 3200, 26)); // DDR4 auf halber Nenngeschwindigkeit bleibt, wie es ist
        // gleich heißende Zeile: Grafik bekommt ihren eigenen Text, Arbeitsspeicher den alten
        Assert.NotSame(InfoHints.For("Speichertakt", "gpu"), InfoHints.For("Speichertakt", "ram"));
        Assert.Contains("Grafik", InfoHints.For("Speichertakt", "gpu")!.WhatDe);
    }

    [Fact]
    public void JedecCodes()
    {
        // SPD/SMBIOS: unteres Byte = Fortsetzungscodes (mit Paritätsbit), oberes = Code
        Assert.Equal("Samsung", Smbios.Jedec(0xCE80));
        Assert.Equal("SK hynix", Smbios.Jedec(0xAD80));
        Assert.Equal("Micron", Smbios.Jedec(0x2C80));
        Assert.Equal("G.Skill", Smbios.Jedec(0xCD04));
        Assert.Equal("Crucial", Smbios.Jedec(0x9B85));
        Assert.Equal("Nanya", Smbios.Jedec(0x0B83));
        Assert.Null(Smbios.Jedec(0));
    }

    [Theory]
    [InlineData("CT32G4DFD832A.C16FF", "Crucial")]
    [InlineData("F5-6000J3038F16G", "G.Skill")]
    [InlineData("CMK32GX4M2E3200C16", "Corsair")]
    [InlineData("LD4AU032G-3200ST", "Lexar")]
    [InlineData("XYZ123", null)]
    public void MakerFromPart(string part, string? maker) => Assert.Equal(maker, Smbios.MakerFromPart(part));

    [Fact]
    public void SmbiosMemoryAndClock()
    {
        // Typ 4 (Prozessor) mit 100 MHz Referenztakt, Typ 17 (Speicher) mit 64/72 Bit (ECC) und Dual Rank, Ende (127)
        var t = new List<byte>();
        var cpu = new byte[0x1A];
        cpu[0] = 4;
        cpu[1] = (byte)cpu.Length;
        BitConverter.GetBytes((ushort)100).CopyTo(cpu, 0x12);
        t.AddRange(cpu);
        t.AddRange(new byte[] { 0, 0 });
        var mem = new byte[0x28];
        mem[0] = 17;
        mem[1] = (byte)mem.Length;
        BitConverter.GetBytes((ushort)72).CopyTo(mem, 0x08);
        BitConverter.GetBytes((ushort)64).CopyTo(mem, 0x0A);
        BitConverter.GetBytes((ushort)16384).CopyTo(mem, 0x0C);
        mem[0x10] = 1;
        mem[0x11] = 2;
        mem[0x12] = 26;
        mem[0x1B] = 2;
        t.AddRange(mem);
        t.AddRange("DIMM 0\0P0 CHANNEL A\0\0"u8.ToArray());
        t.AddRange(new byte[] { 127, 4, 0, 0, 0, 0 });
        var d = Smbios.Parse(t.ToArray());
        Assert.Equal(100, d.ExternalClockMhz);
        var m = Assert.Single(d.Modules);
        Assert.Equal("DIMM 0", m.Locator);
        Assert.Equal("P0 CHANNEL A", m.Bank);
        Assert.Equal(2, m.Rank);
        Assert.Equal(26, m.MemoryType);
        Assert.True(m.TotalWidth > m.DataWidth);
    }

    [Theory]
    [InlineData(0x380905u, 0xC0, true)]
    [InlineData(0x240903u, 0xC0, true)]
    [InlineData(0x240802u, 0xBC, true)]
    [InlineData(0x540105u, 0x118, true)]
    [InlineData(0x620205u, 0x11C, true)]
    [InlineData(0x999999u, -1, false)]
    public void PmTableOffsets(uint version, int fclk, bool known)
    {
        var o = PmOffsets.For(version);
        Assert.Equal(known, o.Known);
        Assert.Equal(fclk, o.Fclk);
    }

    [Fact]
    public void CacheText()
    {
        var c = new CpuDetails.Cache(2, "", 512 * 1024, 8, 64, 8);
        Assert.Contains("8 × 512 KB", CpuDetails.Describe(c));
        Assert.Contains("64 B", CpuDetails.Describe(c));

        // Windows-Einträge wie auf Strix Point: zwei verschieden große L3 bleiben getrennt, gleiche werden gezählt
        static byte[] Entry(byte level, byte ways, uint bytes, int type)
        {
            var e = new byte[48];
            BitConverter.GetBytes(2).CopyTo(e, 0);
            BitConverter.GetBytes(48).CopyTo(e, 4);
            e[8] = level;
            e[9] = ways;
            BitConverter.GetBytes((ushort)64).CopyTo(e, 10);
            BitConverter.GetBytes(bytes).CopyTo(e, 12);
            BitConverter.GetBytes(type).CopyTo(e, 16);
            return e;
        }
        var buf = Entry(3, 16, 16u << 20, 0).Concat(Entry(3, 16, 8u << 20, 0)).Concat(Entry(2, 8, 1u << 20, 0)).Concat(Entry(2, 8, 1u << 20, 0))
            .Concat(Entry(1, 0xFF, 32768, 2)).ToArray();
        var list = CpuDetails.ParseCaches(buf);
        Assert.Equal(4, list.Count);
        Assert.Equal((1, "D", 0), (list[0].Level, list[0].Kind, list[0].Ways));
        Assert.Equal(2, list[1].Instances);
        Assert.Equal((3, 16L << 20, 1), (list[2].Level, list[2].Bytes, list[2].Instances));
        Assert.Equal(8L << 20, list[3].Bytes);
    }

    [Fact]
    public void PreferredCoresOnlyWhenDifferent()
    {
        var same = Enumerable.Range(0, 8).Select(i => new CpuDetails.LogicalCpu(i, i / 2, 0, 0, 5)).ToList();
        Assert.Empty(CpuDetails.PreferredCores(same));
        var best = Enumerable.Range(0, 8).Select(i => new CpuDetails.LogicalCpu(i, i / 2, 0, 0, i / 2 == 2 ? 9 : 5)).ToList();
        Assert.Equal([3], CpuDetails.PreferredCores(best));
    }

    [Fact]
    public void EdidParsesVrrHdrAndFreeSync()
    {
        var b = new byte[256];
        for (int i = 1; i <= 6; i++) b[i] = 0xFF;
        b[8] = 0x1E; b[9] = 0x6D; // „GSM“
        b[54] = 0x01; b[56] = 0x00; b[58] = 0xA0; b[59] = 0xA0; b[61] = 0x50; // 2560 × 1440
        b[75] = 0xFD; b[76] = 0x02; b[77] = 48; b[78] = 144; // Bildrate 48–(144+255)
        b[126] = 1;
        b[128] = 0x02; b[129] = 3; b[130] = 19;
        b[132] = 0xE5; b[133] = 6; b[134] = 0x0D; b[136] = 0x60; // HDR: SDR, PQ, HLG, 400 nits
        b[138] = 0x68; b[139] = 0x1A; b[144] = 48; b[145] = 240; // AMD FreeSync
        var e = DisplayDetails.Edid.Parse(b)!;
        Assert.Equal("GSM", e.Maker);
        Assert.Equal((2560, 1440), (e.NativeW, e.NativeH));
        Assert.Equal((48, 399), (e.VrrMin, e.VrrMax));
        Assert.Equal(["SDR", "HDR10 (PQ)", "HLG"], e.HdrFormats);
        Assert.Equal(400, e.MaxNits, 1);
        Assert.True(e.FreeSync);
        Assert.Null(DisplayDetails.Edid.Parse(new byte[127]));
    }

    [Fact]
    public void EdidReadsHdmiVrrFromByteNine()
    {
        var b = new byte[256];
        for (int i = 1; i <= 6; i++) b[i] = 0xFF;
        b[126] = 1;
        b[128] = 0x02; b[129] = 3; b[130] = 16;
        // HDMI-Forum-Block, 10 Byte Nutzlast: OUI D8 5D C4, VRRmin 40 in Byte 9, VRRmax 128 in Byte 10 (untere 6 Bits 0)
        byte[] hf = [0x6A, 0xD8, 0x5D, 0xC4, 1, 0x78, 0, 0, 0, 40, 128];
        hf.CopyTo(b, 132);
        Assert.True(DisplayDetails.Edid.Parse(b)!.HdmiVrr);
        b[132 + 9] = 0;
        Assert.False(DisplayDetails.Edid.Parse(b)!.HdmiVrr);
    }
}
