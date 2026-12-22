using GimboBench.Core.Bench.Stress;
using GimboBench.Core.SystemInfo;

namespace GimboBench.Core.Tests;

/// <summary>Die Fehlerprüfung des Stabilitätstests: ein Muster, das nicht von der Adresse abhängt, ließe vertauschte Blöcke durch.</summary>
public unsafe class StressPatternTests
{
    private const int Block = 4096;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MemoryCheckFindsAFlippedBit(int kind)
    {
        var buf = new ulong[2 * Block];
        fixed (ulong* p = buf)
        {
            MemStress.Fill(p, buf.Length, 0, 0x1234, kind);
            Assert.Equal(0, MemStress.Check(p, buf.Length, 0, 0x1234, kind));
            buf[777] ^= 1UL << 17;
            Assert.Equal(1, MemStress.Check(p, buf.Length, 0, 0x1234, kind));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void MemoryCheckFindsSwappedBlocks(int kind)
    {
        // Muster 2 (wanderndes Bit) wiederholt sich alle 64 Werte: dort fallen vertauschte Blöcke nicht auf, die anderen Muster decken das ab
        var buf = new ulong[2 * Block];
        fixed (ulong* p = buf)
        {
            MemStress.Fill(p, buf.Length, 0, 0x1234, kind);
            var first = buf.AsSpan(0, Block).ToArray();
            buf.AsSpan(Block, Block).CopyTo(buf);
            first.CopyTo(buf.AsSpan(Block));
            Assert.True(MemStress.Check(p, buf.Length, 0, 0x1234, kind) > 0);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DiskCheckFindsSwappedBlocksAndFlippedBits(int kind)
    {
        var expected = new byte[2 * Block * 8];
        DiskStress.Fill(expected, 0, 0x99, kind);
        var read = (byte[])expected.Clone();
        Assert.Equal(0, DiskStress.Compare(read, expected));
        read[123] ^= 0x10;
        Assert.Equal(1, DiskStress.Compare(read, expected));
        // Block, der an der falschen Stelle landet (Wackelkontakt, Controller): sein Inhalt gehört zu einer anderen Position
        var other = new byte[Block * 8];
        DiskStress.Fill(other, Block * 8, 0x99, kind);
        Assert.True(DiskStress.Compare(other, expected.AsSpan(0, Block * 8)) > 0);
    }

    [Fact]
    public void SingleCoreStaysInTheFirstProcessorGroup()
    {
        // zwei Gruppen mit je 24 Kernen und 48 Threads: Nummern 48–63 gehören schon zur zweiten Gruppe
        var topo = Enumerable.Range(0, 96).Select(i => new CpuDetails.LogicalCpu(i, (i / 48) << 8 | (i % 48) / 2, 0, 0, 0)).ToList();
        var targets = CpuStress.SingleCoreTargets(topo);
        Assert.Equal(24, targets.Count);
        Assert.All(targets, t => Assert.True(t < 48));
        Assert.Equal(Enumerable.Range(0, 24).Select(c => c * 2), targets);
    }
}
