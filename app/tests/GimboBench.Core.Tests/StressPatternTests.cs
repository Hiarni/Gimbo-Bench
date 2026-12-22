using System.Numerics;
using GimboBench.Core.Bench.Stress;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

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
        // auch die zweite Gruppe kommt dran, mit der Nummer innerhalb ihrer Gruppe
        Assert.Equal(Enumerable.Range(0, 48).Select(c => ((ushort)(c / 24), c % 24 * 2)), targets);
    }

    [Fact]
    public void SmallestCalculationErrorChangesTheDigest()
    {
        var chains = new Vector<float>[8];
        Array.Fill(chains, new Vector<float>(1.05f));
        ulong good = CpuStress.Digest(chains);
        for (int c = 0; c < 8; c++)
            for (int lane = 0; lane < Vector<float>.Count; lane++)
            {
                var bad = (Vector<float>[])chains.Clone();
                bad[c] = bad[c].WithElement(lane, MathF.BitIncrement(1.05f));
                Assert.NotEqual(good, CpuStress.Digest(bad));
            }
    }

    [Fact]
    public void SelectedPartWithoutACheckIsNamed()
    {
        L.Set(UiLanguage.German);
        var s = new StressState();
        s.CpuRound();
        // langsames Laufwerk: noch beim Schreiben, nichts zurückgelesen
        Assert.Equal("Laufwerk", s.NotChecked(cpu: true, mem: false, gpu: false, vram: false, disk: true));
        s.DiskChecked(1);
        Assert.Equal("", s.NotChecked(cpu: true, mem: false, gpu: false, vram: false, disk: true));
    }

    [Fact]
    public void CoreByCoreIsOnlyCompleteAfterEveryCore()
    {
        var s = new StressState();
        Assert.True(s.AllCoresTested); // andere Testarten
        s.CoresTotal = 16;
        // zwei Runden, in denen sich Kern 15 nicht binden ließ
        for (int round = 0; round < 2; round++)
            for (int c = 0; c < 15; c++) s.CoreDone(c);
        Assert.Equal(15, s.CoresTested);
        Assert.False(s.AllCoresTested);
        s.CoreDone(15);
        Assert.True(s.AllCoresTested);
    }

    [Fact]
    public void PcIsKeptAwakeAndSleepIsNotCounted()
    {
        // Zustand gilt je Thread: der nächste Aufruf liefert den vorigen
        uint before = 0, during = 0;
        var t = new Thread(() =>
        {
            KeepAwake.Set(true);
            during = KeepAwake.Set(false);
            before = KeepAwake.Set(false);
        });
        t.Start();
        t.Join();
        Assert.Equal(0x80000001u, during);
        Assert.Equal(0x80000000u, before);

        var clock = new AwakeClock();
        Thread.Sleep(60);
        var slept = clock.Elapsed;
        Assert.True(slept.TotalMilliseconds >= 40);
        Assert.InRange(clock.Slept.TotalSeconds, -1, 1); // wach gewartet ist nicht geschlafen
        clock.Restart();
        Assert.True(clock.Elapsed < slept);
    }
}
