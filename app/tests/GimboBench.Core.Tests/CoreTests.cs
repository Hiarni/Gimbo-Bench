using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Cpu;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Settings;

namespace GimboBench.Core.Tests;

public class LzTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4096)]
    [InlineData(256 * 1024)]
    public void RoundTrip(int size)
    {
        var src = TestData.MakeText(Math.Max(size, 1))[..size];
        var dst = new byte[size + size / 8 + 64];
        var head = new int[1 << 16];
        var prev = new int[256 * 1024];
        int n = LzWorker.Compress(src, dst, head, prev);
        var back = new byte[size];
        int m = LzWorker.Decompress(dst.AsSpan(0, n), back);
        Assert.Equal(size, m);
        Assert.True(src.AsSpan().SequenceEqual(back));
    }

    [Fact]
    public void TextCompresses()
    {
        var src = TestData.MakeText(256 * 1024);
        var dst = new byte[src.Length + src.Length / 8 + 64];
        int n = LzWorker.Compress(src, dst, new int[1 << 16], new int[256 * 1024]);
        Assert.InRange(n, 1, src.Length * 3 / 4);
    }
}

public class ScoringTests
{
    [Fact]
    public void ReferenceGivesBase() => Assert.Equal(Scoring.Base, Scoring.Points("cpu.lz.n", Scoring.Reference["cpu.lz.n"]), 6);

    [Fact]
    public void LowerIsBetterInverts() => Assert.Equal(Scoring.Base * 2, Scoring.Points("mem.latency", Scoring.Reference["mem.latency"] / 2, false), 6);

    [Fact]
    public void UnknownOrInvalidGivesZero()
    {
        Assert.Equal(0, Scoring.Points("nope", 5));
        Assert.Equal(0, Scoring.Points("cpu.lz.n", double.NaN));
        Assert.Equal(0, Scoring.Points("cpu.lz.n", -1));
    }

    [Fact]
    public void GeoMeanIgnoresZeros() => Assert.Equal(20, Scoring.GeoMean([10, 40, 0]), 6);

    [Fact]
    public void DemoSettingsNeverOverwriteTheRealFile()
    {
        var keep = AppSettings.Folder;
        AppSettings.Folder = Path.Combine(Path.GetTempPath(), "gimbo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(new AppSettings { ReadOnly = true }.Save());
            Assert.False(File.Exists(AppSettings.FilePath));
            Assert.True(new AppSettings().Save()); // Gegenprobe: normal wird gespeichert
        }
        finally
        {
            try { Directory.Delete(AppSettings.Folder, true); } catch { }
            AppSettings.Folder = keep;
        }
    }

    [Fact]
    public void BrieflyLockedSettingsStillLoad()
    {
        var keep = AppSettings.Folder;
        AppSettings.Folder = Path.Combine(Path.GetTempPath(), "gimbo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            File.WriteAllText(AppSettings.FilePath, "{ \"CpuSeconds\": 42 }");
            var lockFile = new FileStream(AppSettings.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
            _ = Task.Delay(400).ContinueWith(_ => lockFile.Dispose());
            var s = AppSettings.Load();
            Assert.False(s.LoadFailed);
            Assert.Equal(42, s.CpuSeconds);
        }
        finally
        {
            try { Directory.Delete(AppSettings.Folder, true); } catch { }
            AppSettings.Folder = keep;
        }
    }

    [Fact]
    public void BrokenSettingsKeepKeyAndRemovalQueue()
    {
        var keep = AppSettings.Folder;
        AppSettings.Folder = Path.Combine(Path.GetTempPath(), "gimbo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            var id = Guid.NewGuid().ToString("D");
            var other = Guid.NewGuid().ToString("D");
            File.WriteAllText(AppSettings.FilePath, $"{{ \"OnlineKey\": \"{new string('k', 40)}\", \"OnlineRemove\": [ \"{id}\" ], \"OnlinePending\": [ \"{id}|2026-12-15T10:00:00Z\" ], \"OnlineShared\": [ \"{other}\" ], \"OnlineMine\": [ \"{id}\" ], \"CpuSeconds\": kaputt");
            var s = AppSettings.Load();
            Assert.True(s.RecoveredFromBadFile);
            Assert.Equal(new string('k', 40), s.OnlineKey);
            Assert.Equal([id], s.OnlineRemove);
            Assert.Equal([id + "|2026-12-15T10:00:00Z"], s.OnlinePending);
            // „other“ war mit anderem Schlüssel geteilt und darum nicht in OnlineMine: bleibt draußen
            Assert.Equal([id], s.OnlineMine);

            // Datei endet mitten in der Liste: nicht als leere Liste übernehmen, sonst gälte nichts Geteiltes mehr als von hier
            File.WriteAllText(AppSettings.FilePath, $"{{ \"OnlineKey\": \"{new string('k', 40)}\", \"OnlineShared\": [ \"{other}\" ], \"OnlineMine\": [ \"{id}\", ");
            var cut = AppSettings.Load();
            Assert.Contains(other, cut.OnlineMine!);
        }
        finally
        {
            try { Directory.Delete(AppSettings.Folder, true); } catch { }
            AppSettings.Folder = keep;
        }
    }

    [Fact]
    public void ShortSettingsOnlyBlockTheTestsTheyChange()
    {
        // ohne Aufwärmen und mit kleinem Speichertest: Laufwerk bleibt teilbar, Prozessor und Speicher nicht
        var s = new GimboBench.Core.Settings.AppSettings { WarmupSeconds = 0, MemSizeMb = 512 };
        Assert.True(s.StandardMeasuring("disk"));
        Assert.False(s.StandardMeasuring("cpu"));
        Assert.False(s.StandardMeasuring("mem"));
        Assert.False(s.StandardMeasuring("all"));
        Assert.True(new GimboBench.Core.Settings.AppSettings().StandardMeasuring("all"));
    }

    [Fact]
    public void IncompleteFullRunHasNoTotal()
    {
        // Komplett-Test mit nur einem Bereich: kein Gesamtwert, sonst stünde in Liste und Übersicht je ein anderer
        var run = OnlineTests.FullRun();
        Assert.True(run.Total > 0);
        run.Tests.RemoveAll(t => t.Category == BenchCategory.Disk);
        Assert.Equal(0, run.Total);
    }

    [Fact]
    public void FailedTestsDoNotCount()
    {
        var run = new BenchRun();
        run.Tests.Add(new TestResult { Category = BenchCategory.Cpu, Score = 10000 });
        run.Tests.Add(new TestResult { Category = BenchCategory.Cpu, Score = 1, Error = "x" });
        Assert.Equal(10000, run.CategoryScore(BenchCategory.Cpu), 6);
        Assert.Equal(10000, run.Total, 6);
    }

    [Fact]
    public void RenderTilesComeOncePerPass()
    {
        var pt = new GimboBench.Core.Bench.Cpu.PathTracer(GimboBench.Core.Bench.Cpu.CpuBench.RenderWidth, GimboBench.Core.Bench.Cpu.CpuBench.RenderHeight);
        Assert.Equal(Enumerable.Range(0, pt.TileCount), pt.Order.Order());
    }

    [Fact]
    public void WorldsDoNotChangeTheGraphicsScore()
    {
        // geteilt wird der Grafikwert ohne Welten: lokal muss er gleich sein
        var run = new BenchRun();
        run.Tests.Add(new TestResult { Id = "gpu.flops", Category = BenchCategory.Gpu, Score = 10000 });
        run.Tests.Add(new TestResult { Id = "gpu.world.forest", Category = BenchCategory.Gpu, Score = 5000 });
        Assert.Equal(10000, run.CategoryScore(BenchCategory.Gpu), 6);
    }
}

public class WorldTests
{
    [Fact]
    public void LiveSensorsAreFlatJsonWithMissingAsMinusOne()
    {
        var s = new GimboBench.Core.Sensors.SensorSnapshot(DateTime.Now, 42.04, 4200, 25.3, 64, 97, 66, 2700, 10500, 220, double.NaN, 9.5, 12);
        var d = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double>>(WorldRunner.LiveJson(s))!;
        Assert.Equal(42.0, d["cpuLoad"]);
        Assert.Equal(-1, d["gpuFan"]);
        Assert.Equal(-1, d["cpuTemp"]); // ohne Sensor-Helfer
        Assert.Equal(9.5, d["vramUsed"]);
    }

    [Fact]
    public void PointsOnlyAtReference()
    {
        var w = new WorldInfo { Id = "x", ReferenceFps = 60 };
        var frames = Enumerable.Repeat(1000.0 / 60, 600).ToList();
        var r = new WorldRunResult { Seconds = 10, FrameMs = frames, ResX = 2560, ResY = 1440, Upscaler = "TSR" };
        var at = WorldRunner.ToResult(w, r, new WorldRunOptions());
        Assert.Equal(Scoring.Base, at.Score, 0);
        var other = WorldRunner.ToResult(w, r, new WorldRunOptions { Width = 1920, Height = 1080 });
        Assert.Equal(0, other.Score);
        Assert.Equal(60, other.Metrics[0].Value, 3);
        // angefordert war die Referenz, gerechnet wurde kleiner (Fenster größer als der Bildschirm) oder hochskaliert: keine Punkte
        Assert.Equal(0, WorldRunner.ToResult(w, new WorldRunResult { Seconds = 10, FrameMs = frames, ResX = 1920, ResY = 1080, Upscaler = "TSR" }, new WorldRunOptions()).Score);
        Assert.Equal(0, WorldRunner.ToResult(w, new WorldRunResult { Seconds = 10, FrameMs = frames, ResX = 2560, ResY = 1440, Upscaler = "DLSS" }, new WorldRunOptions()).Score);
        Assert.Equal(0, WorldRunner.ToResult(w, new WorldRunResult { Seconds = 10, FrameMs = frames }, new WorldRunOptions()).Score);
        // dann sagt die App, warum
        Assert.Contains("3840", WorldRunner.NoPointsReason(new WorldRunResult { ResX = 3840, ResY = 2160 }, new WorldRunOptions()));
        Assert.NotNull(WorldRunner.NoPointsReason(new WorldRunResult(), new WorldRunOptions()));
        Assert.Null(WorldRunner.NoPointsReason(r, new WorldRunOptions()));
        Assert.Null(WorldRunner.NoPointsReason(new WorldRunResult { ResX = 1920, ResY = 1080 }, new WorldRunOptions { Width = 1920, Height = 1080 }));
        Assert.Null(WorldRunner.NoPointsReason(new WorldRunResult { Aborted = true }, new WorldRunOptions()));
        // jede Abweichung von der Referenzeinstellung kostet die Punkte
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Quality = 3 }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Scaling = 67 }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { RayTracing = false }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Upscaler = 1 }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Upscaler = 1, FrameGen = true }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Zones = ["halle"] }));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Off = ["fell"] }));
        // Bildgenerierung ohne Hochskalierer läuft gar nicht: bleibt die Referenz
        Assert.True(WorldRunner.IsReference(new WorldRunOptions { FrameGen = true }));
        // nur einfache Kennungen gehen auf die Befehlszeile
        Assert.True(WorldCatalog.SafeId("halle"));
        Assert.False(WorldCatalog.SafeId("halle -ExecCmds=quit"));
        Assert.False(WorldCatalog.SafeId("a\"b"));
        // neue Hauptversion der Welt (andere Last): eigener Test, alte Läufe werden nicht verglichen
        Assert.Equal("gpu.world.x", new WorldInfo { Id = "x", Version = "1.4.0" }.TestId);
        Assert.Equal("gpu.world.x-v2", new WorldInfo { Id = "x", Version = "2.0.0" }.TestId);
        Assert.Equal("gpu.world.x", new WorldInfo { Id = "x", Version = "kaputt" }.TestId);
        Assert.False(WorldRunner.IsPart("gpu.world.x-v2"));
    }

    [Fact]
    public void Low1UsesSlowestFrames()
    {
        var frames = Enumerable.Repeat(10.0, 990).Concat(Enumerable.Repeat(50.0, 10)).ToList();
        var r = new WorldRunResult { Seconds = 10.4, FrameMs = frames };
        Assert.Equal(20, r.Low1Fps, 6);
    }

    [Fact]
    public void TourScoresEachZoneAndTheirMean()
    {
        var tour = new WorldInfo { Id = "weltenreise", Chapters = [new() { Id = "a", ReferenceFps = 60 }, new() { Id = "b", ReferenceFps = 30 }] };
        Assert.True(WorldCatalog.Valid(tour, "C:\\w"));
        WorldPart Part(string id, double fps) => new() { Id = id, Seconds = 10, FrameMs = Enumerable.Repeat(1000.0 / fps, (int)(fps * 10)).ToList() };
        // a läuft wie die Referenz (10 000), b doppelt so schnell (20 000): Gesamtwert ist das geometrische Mittel
        var r = new WorldRunResult { Worlds = [Part("a", 60), Part("b", 60)], ResX = 2560, ResY = 1440 };
        var list = WorldRunner.ToResults(tour, r, new WorldRunOptions());
        Assert.Equal(["gpu.world.weltenreise", "gpu.world.weltenreise.a", "gpu.world.weltenreise.b"], list.Select(t => t.Id));
        Assert.True(WorldRunner.IsPart(list[1].Id));
        Assert.False(WorldRunner.IsPart(list[0].Id));
        Assert.Equal(Scoring.Base, list[1].Score, 0);
        Assert.Equal(2 * Scoring.Base, list[2].Score, 0);
        Assert.Equal(Math.Sqrt(2) * Scoring.Base, list[0].Score, 0);
        Assert.Null(list[0].Series);
        // fehlt eine Zone, gibt es keinen Gesamtwert
        var part = WorldRunner.ToResults(tour, new WorldRunResult { Worlds = [Part("a", 60)] }, new WorldRunOptions());
        Assert.False(part[0].Ok);
        Assert.False(WorldCatalog.Valid(new WorldInfo { Id = "x", Chapters = [new() { Id = "../bad" }] }, "C:\\w"));
        // eine Zone ohne Bilder zählt als nicht gemessen
        var empty = WorldRunner.ToResults(tour, new WorldRunResult { Worlds = [Part("a", 60), new() { Id = "b" }] }, new WorldRunOptions());
        Assert.False(empty[0].Ok);
        // doppelte Zonen, Zone wie die Reise, Zone ohne Referenzwert
        Assert.False(WorldCatalog.Valid(new WorldInfo { Id = "x", Chapters = [new() { Id = "a", ReferenceFps = 60 }, new() { Id = "a", ReferenceFps = 60 }] }, "C:\\w"));
        Assert.False(WorldCatalog.Valid(new WorldInfo { Id = "x", Chapters = [new() { Id = "x", ReferenceFps = 60 }] }, "C:\\w"));
        Assert.False(WorldCatalog.Valid(new WorldInfo { Id = "x", Chapters = [new() { Id = "a", ReferenceFps = 0 }] }, "C:\\w"));
    }

    [Fact]
    public void ReadToleratesMissingListsAndBadFrames()
    {
        var f = Path.GetTempFileName();
        try
        {
            File.WriteAllText(f, """{ "frameMs": null, "worlds": [ { "id": "a", "frameMs": [10, -1, 20, 0, 50000] }, null, { "id": "b", "frameMs": null } ] }""");
            var r = WorldRunner.Read(f)!;
            Assert.Equal([10.0, 20.0], r.FrameMs);
            Assert.Equal(0.03, r.Seconds, 6);
            Assert.Equal(2, r.Worlds.Count);
            Assert.Empty(r.Worlds[1].FrameMs);
            // Durchschnitt aus der Summe der Bildzeiten, auch wenn die Welt eine andere Dauer meldet
            File.WriteAllText(f, """{ "frameMs": [10, 10, 10, 10], "seconds": 1 }""");
            Assert.Equal(100, WorldRunner.Read(f)!.AvgFps, 6);
            File.WriteAllText(f, """{ "frameMs": [1, 2""");
            Assert.NotNull(WorldRunner.Read(f)!.Error);
            File.WriteAllText(f, """{ "frameMs": [] }""");
            Assert.True(WorldRunner.Read(f)!.Aborted);
        }
        finally
        {
            File.Delete(f);
        }
        Assert.Null(WorldRunner.Read(f));
    }

    [Fact]
    public void AbortedGivesNoScore()
    {
        var t = WorldRunner.ToResult(new WorldInfo { Id = "x" }, new WorldRunResult { Aborted = true }, new WorldRunOptions());
        Assert.False(t.Ok);
    }
}

public class SettingsTests
{
    [Fact]
    public void ClampFixesOutOfRange()
    {
        var s = new AppSettings { CpuSeconds = 0, GpuScaling = 500, StressMinutes = -3, StressGpuTempLimit = 200, StressCpuMode = 7 };
        s.Clamp();
        Assert.Equal(3, s.CpuSeconds);
        Assert.Equal(100, s.GpuScaling);
        Assert.Equal(0, s.StressMinutes); // 0 = endlos
        Assert.Equal(2, s.StressCpuMode);
        Assert.Equal(105, s.StressGpuTempLimit);
    }

    [Fact]
    public void OldCpuLimitIsRaisedOnce()
    {
        var s = new AppSettings { StressCpuTempLimit = 95 }; // wie eine ältere Datei
        s.Clamp();
        Assert.Equal(100, s.StressCpuTempLimit);
        s.StressCpuTempLimit = 95; // danach bewusst gewählt
        s.Clamp();
        Assert.Equal(95, s.StressCpuTempLimit);
    }
}
