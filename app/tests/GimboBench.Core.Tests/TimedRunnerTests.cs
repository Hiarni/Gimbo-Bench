using GimboBench.Core.Bench;
using Xunit;

namespace GimboBench.Core.Tests;

public class TimedRunnerTests
{
    [Fact]
    public void OnlyTheMeasuredTimeCounts()
    {
        // 1,5 s aufwärmen, 0,5 s messen: gezählt werden darf nur etwa ein Viertel aller Arbeitspakete.
        // Zählte das Aufwärmen mit (alle CPU- und RAM-Punkte stiegen dann still), wäre es fast alles.
        long calls = 0;
        double rate = TimedRunner.Run(2, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(0.5),
            _ => new FuncWorker(() => { Thread.Sleep(5); Interlocked.Increment(ref calls); return 1; }),
            new BenchContext(default));
        double counted = rate * 0.5;
        double share = counted / Interlocked.Read(ref calls);
        Assert.InRange(share, 0.12, 0.40);
    }

    [Fact]
    public void FailingWorkerStopsTheRunWithItsError()
    {
        var e = Assert.Throws<InvalidOperationException>(() => TimedRunner.Run(2, TimeSpan.FromSeconds(0.2), TimeSpan.FromSeconds(0.2),
            id => new FuncWorker(() => id == 1 ? throw new IOException("kaputt") : 1), new BenchContext(default)));
        Assert.Equal("kaputt", e.Message);
    }
}
