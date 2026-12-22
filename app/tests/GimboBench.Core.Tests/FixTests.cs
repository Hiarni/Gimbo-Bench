using System.IO.Compression;
using System.Text.Json;
using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Cpu;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.LowLevel;
using GimboBench.Core.Results;
using GimboBench.Core.Sensors;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.Core.Tests;

public class FixTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(271_183)] // ab hier läuft seed * 7919 in int über
    [InlineData(int.MaxValue)]
    [InlineData(-5)]
    public void LzWorkerAcceptsAnySeed(int seed)
    {
        using var w = new LzWorker(seed);
        Assert.True(w.Step() > 0);
    }

    [Theory]
    [InlineData(10000, 333, true, 30)]   // DDR5-6000 CL30: 30,03 Takte dürfen nicht zu CL31 werden
    [InlineData(16666, 416, true, 40)]   // JEDEC DDR5-4800B
    [InlineData(13750, 625, false, 22)]  // JEDEC DDR4-3200 CL22
    [InlineData(8888, 555, false, 16)]   // DDR4-3600 CL16 (XMP)
    [InlineData(15000, 625, false, 24)]  // echte 24 Takte bleiben 24
    [InlineData(15100, 625, false, 25)]  // echtes Aufrunden
    public void SpdCyclesRoundLikeJedec(double ps, double tck, bool ddr5, int expected) =>
        Assert.Equal(expected, Spd.Cyc(ps, tck, ddr5));

    [Theory]
    [InlineData(750, "2666")]
    [InlineData(938, "2133")]
    [InlineData(682, "2933")]
    [InlineData(577, "3466")]
    [InlineData(625, "3200")]
    [InlineData(333, "6000")]
    [InlineData(277, "7200")]
    [InlineData(416, "4800")]
    public void SpdSpeedGrades(double tck, string mts) => Assert.Equal(mts, Spd.Mts(tck));

    [Theory]
    [InlineData("Controller0-ChannelA", "DIMM1", "0:A")]
    [InlineData("Controller1-ChannelA", "DIMM1", "1:A")]
    [InlineData("P0 CHANNEL B", "DIMM 1", "B")]
    [InlineData("BANK 0", "DIMM_A1", "A")]
    public void MemoryChannelsCountControllers(string bank, string locator, string expected) =>
        Assert.Equal(expected, SystemDetails.Channel(bank, locator));

    [Theory]
    [InlineData(0x19, 0x21, 0x380905u, false)] // Vermeer
    [InlineData(0x19, 0x61, 0x540108u, true)]  // Raphael
    [InlineData(0x1A, 0x44, 0x620205u, true)]  // Granite Ridge
    [InlineData(0x19, 0x61, 0u, true)]         // ohne PM-Tabelle und ohne SMBIOS: Zen 4 Desktop
    [InlineData(0x19, 0x21, 0u, false)]
    public void Ddr5Detection(int family, int model, uint pm, bool ddr5) =>
        Assert.Equal(ddr5, LowLevelReader.IsDdr5(family, model, pm, []));

    [Fact]
    public void Ddr5DetectionUsesSmbiosWhenNoPmTable()
    {
        Assert.True(LowLevelReader.IsDdr5(0x19, 0x21, 0, [34]));
        Assert.False(LowLevelReader.IsDdr5(0x1A, 0x44, 0, [26]));
    }

    [Fact]
    public void FrameTimesSurviveReloadAndOnlyTheNewestRunsKeepThem()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            BenchRun Tour() => new() { Kind = "gpu", Tests = [new TestResult { Id = "gpu.world.wildwerk.wald", Score = 100, Series = [.. Enumerable.Repeat(2.5, 24_000)] }] };
            var runs = Enumerable.Range(0, ResultStore.FrameTimesKept + 2).Select(_ => Tour()).ToList();
            foreach (var r in runs) store.Add(r, 100);
            var loaded = new ResultStore(file);
            // nur die neuesten behalten ihre Bildzeiten, die Punkte bleiben
            Assert.Equal(ResultStore.FrameTimesKept, loaded.Runs.Count(r => r.Tests[0].Series != null));
            Assert.All(loaded.Runs, r => Assert.Equal(100, r.Tests[0].Score));
            Assert.Null(loaded.Runs[^1].Tests[0].Series);

            // exportiert und auf einem anderen PC eingelesen: die Bildzeiten einer Zone werden nicht auf 20 000 gekürzt
            var other = new ResultStore(file + ".b");
            other.Import(ResultStore.Export(runs[^1]));
            Assert.Equal(24_000, other.Runs[0].Tests[0].Series!.Count);
            // eingelesene Reisen nehmen der eigenen letzten Reise ihre Bildzeiten nicht weg
            var mine = Tour();
            other.Add(mine, 100);
            for (int i = 0; i < ResultStore.FrameTimesKept + 1; i++) { var r = Tour(); r.When = mine.When.AddMinutes(i + 1); other.Import(ResultStore.Export(r)); }
            other.Add(new BenchRun { Kind = "cpu" }, 100);
            Assert.NotNull(mine.Tests[0].Series);
        }
        finally
        {
            File.Delete(file);
            File.Delete(file + ".b");
        }
    }

    [Fact]
    public void AddTrimsOnlyOwnRunsAndPersists()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            var imported = new BenchRun { Kind = "cpu", Imported = true };
            BenchRun a = new() { Kind = "cpu" }, b = new() { Kind = "cpu" }, c = new() { Kind = "cpu" };
            store.Add(imported, 2);
            store.Add(a, 2);
            store.Add(b, 2);
            store.Add(c, 2);
            var ids = store.Runs.Select(r => r.Id).ToHashSet();
            Assert.DoesNotContain(a.Id, ids); // ältester eigener Lauf fällt weg
            Assert.Contains(imported.Id, ids); // eingelesene bleiben
            Assert.Equal(ids, new ResultStore(file).Runs.Select(r => r.Id).ToHashSet());
            Assert.False(File.Exists(file + ".tmp"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ComparisonIgnoresIncompleteAreas()
    {
        TestResult T(string id, double score) => new() { Id = id, Category = BenchCategory.Cpu, Score = score };
        var full = new BenchRun { Tests = [.. Scoring.Reference.Keys.Where(k => k.StartsWith("cpu.")).Select(k => T(k, k.EndsWith(".1") ? 9000 : 11000))] };
        var single = new BenchRun { Tests = [.. Scoring.Reference.Keys.Where(k => k.StartsWith("cpu.") && k.EndsWith(".1")).Select(k => T(k, 9000))] };
        // nur Ein-Kern-Tests gegen einen vollen Lauf: kein Minus, sondern „–“
        Assert.Equal(0, Scoring.ComparableScore(single, full, BenchCategory.Cpu));
        Assert.True(Scoring.ComparableScore(full, single, BenchCategory.Cpu) > 0);
        // dieselben Tests auf beiden Seiten (Referenz-PC spiegelt den Lauf): vergleichbar
        var mirror = new BenchRun { Tests = [.. single.Tests.Select(t => T(t.Id, 10000))] };
        Assert.Equal(single.CategoryScore(BenchCategory.Cpu), Scoring.ComparableScore(single, mirror, BenchCategory.Cpu));
        // eine Welt zählt in keinen Bereich: sie allein macht zwei Läufe nicht unvergleichbar
        var withWorld = new BenchRun { Tests = [.. single.Tests, new TestResult { Id = "gpu.world.x", Category = BenchCategory.Cpu, Score = 5000 }] };
        Assert.True(Scoring.ComparableScore(withWorld, single, BenchCategory.Cpu) > 0);
        // gegen den Referenz-PC immer, auch wenn ein Test des Laufs scheiterte
        var failed = new BenchRun { Tests = [.. single.Tests, new TestResult { Id = "cpu.lz.n", Category = BenchCategory.Cpu, Error = "x" }] };
        var refRun = new BenchRun { Kind = "ref", Tests = [.. failed.Tests.Select(t => T(t.Id, 10000))] };
        Assert.True(Scoring.ComparableScore(failed, refRun, BenchCategory.Cpu) > 0);
    }

    [Fact]
    public void ImportKeepsTheOrderOfOwnRuns()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            BenchRun Run(int year) => new() { Kind = "cpu", When = new DateTime(year, 1, 1), Tests = [new TestResult { Id = "cpu.lz.1", Category = BenchCategory.Cpu, Score = 1000 }] };
            var older = Run(2026);
            var newestWrongClock = Run(2001);
            store.Add(older, 50);
            store.Add(newestWrongClock, 50);
            store.Import("[" + ResultStore.Export(Run(2025)) + "]");
            // der zuletzt gemessene bleibt vorn, sonst gälte er beim Kürzen als ältester
            Assert.Equal(newestWrongClock.Id, store.Own.First().Id);
            Assert.Equal(older.Id, store.Own.Last().Id);
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    [Fact]
    public void ImportSkipsBrokenEntriesAndCountsDuplicates()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            var run = new BenchRun { Kind = "cpu", Tests = [new TestResult { Id = "cpu.lz.1", Category = BenchCategory.Cpu, Score = 1000 }] };
            var json = "[" + ResultStore.Export(run) + ",null]";
            var first = store.Import(json);
            Assert.Single(first.Added);
            Assert.Equal(0, first.AlreadyThere);
            var again = store.Import(json);
            Assert.Empty(again.Added);
            Assert.Equal(1, again.AlreadyThere);
            Assert.Null(store.SaveError);
            Assert.Single(new ResultStore(file).Runs);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void LongListIsImportedCompletely()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            var one = () => ResultStore.Export(new BenchRun { Kind = "cpu", Tests = [new TestResult { Id = "cpu.lz.1", Category = BenchCategory.Cpu, Score = 1000 }] });
            Assert.Equal(300, store.Import("[" + string.Join(",", Enumerable.Range(0, 300).Select(_ => one())) + "]").Added.Count);
            // „Alle löschen“: was erst nach der Rückfrage dazukam, bleibt
            var asked = store.Runs.ToList();
            var late = new BenchRun { Kind = "cpu" };
            store.Add(late, 100);
            store.Remove(asked);
            Assert.Same(late, Assert.Single(store.Runs));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void BrokenResultsFileIsSetAside()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, "{ kaputt");
            var store = new ResultStore(file);
            Assert.Empty(store.Runs);
            Assert.False(store.ReadOnly);
            Assert.False(File.Exists(file));
        }
        finally
        {
            foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(file) + "*")) File.Delete(f);
        }
    }

    [Fact]
    public void LockedResultsFileIsNotOverwritten()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, "[]");
            ResultStore store;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
                store = new ResultStore(file);
            Assert.True(store.ReadOnly);
            store.Add(new BenchRun { Kind = "cpu", Tests = [new TestResult { Id = "x", Score = 1 }] }, 10);
            Assert.NotNull(store.SaveError);
            Assert.Equal("[]", File.ReadAllText(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void WmiDateFollowsLanguage()
    {
        Assert.Equal("", Fmt.WmiDate("kaputt"));
        Assert.Contains("2026", Fmt.WmiDate("20261014000000.000000+000"));
    }

    [Fact]
    public void LowLevelReportRoundTripsLanguageAndFingerprint()
    {
        var rep = new LowLevelReport { Lang = "en", Fingerprint = "x" };
        var back = JsonSerializer.Deserialize<LowLevelReport>(JsonSerializer.Serialize(rep, LowLevelReport.Json))!;
        Assert.Equal("en", back.Lang);
        Assert.Equal("x", back.Fingerprint);
    }

    [Fact]
    public void BetaIsNotNewerThanTheFinalVersion()
    {
        var v = new Version(1, 6, 0);
        Assert.False(AppUpdate.IsNewer(v, AppUpdate.Beta, v, AppUpdate.Final));
        Assert.True(AppUpdate.IsNewer(v, AppUpdate.Final, v, AppUpdate.Beta));
        Assert.True(AppUpdate.IsNewer(new Version(1, 6, 1), AppUpdate.Beta, v, AppUpdate.Final));
    }

    [Fact]
    public void WorldDescriptionStaysInItsFolder()
    {
        var dir = @"C:\Gimbo\worlds\wald";
        Assert.True(Bench.Worlds.WorldCatalog.Valid(new Bench.Worlds.WorldInfo { Id = "wald", Exe = @"Binaries\Wald.exe", Preview = "preview.jpg" }, dir));
        Assert.False(Bench.Worlds.WorldCatalog.Valid(new Bench.Worlds.WorldInfo { Id = "wald", Exe = @"C:\Windows\System32\cmd.exe" }, dir));
        Assert.False(Bench.Worlds.WorldCatalog.Valid(new Bench.Worlds.WorldInfo { Id = "wald", Exe = @"..\..\evil.exe" }, dir));
        Assert.False(Bench.Worlds.WorldCatalog.Valid(new Bench.Worlds.WorldInfo { Id = "wald", Exe = "w.exe", Preview = @"\\server\share\p.jpg" }, dir));
        Assert.False(Bench.Worlds.WorldCatalog.Valid(new Bench.Worlds.WorldInfo { Id = "wald\" -x", Exe = "w.exe" }, dir));
    }

    [Fact]
    public async Task UpdateRejectsWrongChecksumAndOlderVersion()
    {
        var dir = Directory.CreateTempSubdirectory("gimbo-update-test").FullName;
        try
        {
            // ein echtes Windows-Programm (über 1 MB) mit bekannter Version: die Laufzeit-Bibliothek, Version 10.x
            var zip = Path.Combine(dir, "update.zip");
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                z.CreateEntryFromFile(typeof(object).Assembly.Location, AppUpdate.ExeName);
            var exe = Path.Combine(dir, AppUpdate.ExeName);
            var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(zip))).ToLowerInvariant();

            using var http = new HttpClient(new WholeFile(File.ReadAllBytes(zip)));
            var url = new Uri("https://example.invalid/Gimbo-Bench-v1.0.0.zip");
            var damaged = new AppRelease(new Version(1, 0, 0), ZipUrl: url, Sha256: new string('0', 64));
            await Assert.ThrowsAsync<InvalidOperationException>(() => AppUpdate.PrepareAsync(http, damaged, exe));
            Assert.False(File.Exists(exe + ".new"));

            var older = new AppRelease(new Version(99, 0, 0), ZipUrl: url, Sha256: sha);
            await Assert.ThrowsAsync<InvalidOperationException>(() => AppUpdate.PrepareAsync(http, older, exe));
            Assert.False(File.Exists(exe + ".new"));

            var fine = new AppRelease(new Version(1, 0, 0), ZipUrl: url, Sha256: sha);
            Assert.Equal(exe + ".new", await AppUpdate.PrepareAsync(http, fine, exe));
            Assert.Empty(Directory.GetFiles(dir, ".gimbo-update-*"));

            // Download ohne Prüfsumme: abgelehnt, bevor etwas geladen wird (die Adresse wird nie angefragt)
            var noDigest = new AppRelease(new Version(1, 0, 0), ZipUrl: new Uri("https://invalid.example/x.zip"));
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AppUpdate.PrepareAsync(null, noDigest, exe));
            Assert.Contains(L.T("Prüfsumme", "checksum"), ex.Message);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SwapNeverLeavesTheProgramMissing()
    {
        var dir = Directory.CreateTempSubdirectory("gimbo-swap-test").FullName;
        try
        {
            var exe = Path.Combine(dir, AppUpdate.ExeName);
            void Reset() { File.WriteAllText(exe, "alt"); File.WriteAllText(exe + ".new", "neu"); }
            string WriteNew() { File.WriteAllText(exe + ".new", "neu"); return exe + ".new"; }

            // a) eine liegen gebliebene .old eines früheren Updates stört nicht
            Reset();
            File.WriteAllText(exe + ".old", "uralt");
            AppUpdate.Swap(exe, exe + ".new");
            Assert.Equal("neu", File.ReadAllText(exe));
            Assert.Equal("alt", File.ReadAllText(exe + ".old"));

            // b) Rücknahme: wieder die alte EXE, die neue liegt nicht mehr herum
            AppUpdate.Unswap(exe);
            Assert.Equal("alt", File.ReadAllText(exe));
            Assert.False(File.Exists(exe + ".old"));
            Assert.False(File.Exists(exe + ".new"));

            // b2) Rücknahme, während die EXE kurz gesperrt ist (Virenscanner): wartet, statt aufzugeben
            AppUpdate.Swap(exe, WriteNew());
            var held = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.None);
            _ = Task.Delay(300).ContinueWith(_ => held.Dispose());
            AppUpdate.Unswap(exe);
            Assert.Equal("alt", File.ReadAllText(exe));

            // c) die neue lässt sich nicht an ihren Platz schieben: Ausnahme, die alte steht wieder da
            Reset();
            using (new FileStream(exe + ".new", FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.ThrowsAny<IOException>(() => AppUpdate.Swap(exe, exe + ".new"));
            Assert.Equal("alt", File.ReadAllText(exe));

            // d) Aufräumen beim nächsten Start: Reste weg, die EXE bleibt
            File.WriteAllText(Path.Combine(dir, ".gimbo-update-abc123.zip"), "x");
            AppUpdate.CleanupOld(exe);
            Assert.Equal([exe], Directory.GetFiles(dir));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void FrameTimesAreStoredRounded()
    {
        var ms = Enumerable.Repeat(1000.0 / 60, 10_000).ToList();
        var t = WorldRunner.ToResult(new WorldInfo { Id = "x" }, new WorldRunResult { FrameMs = ms, Seconds = 166 }, new WorldRunOptions());
        Assert.All(t.Series!, v => Assert.Equal(16.67, v));
        // auch ältere Dateien mit vollen Doubles werden beim Laden gekürzt
        var run = new BenchRun { Tests = [new TestResult { Id = "w", Category = BenchCategory.Gpu, Series = ms }] };
        Assert.True(ResultStore.Sanitize(run));
        Assert.Equal(16.67, run.Tests[0].Series![0]);
        Assert.True(JsonSerializer.Serialize(run.Tests[0].Series).Length < 70_000);
    }

    [Fact]
    public void DeltaWordsAndToneAgree()
    {
        L.Set(UiLanguage.German);
        Assert.Equal("12 % schneller", Fmt.DeltaWords(112, 100));
        Assert.Equal("gleich schnell", Fmt.DeltaWords(100.4, 100));
        Assert.Equal("", Fmt.DeltaWords(0, 100));
        Assert.Equal(1, Fmt.Tone(112, 100));
        Assert.Equal(0, Fmt.Tone(100.4, 100));
        Assert.Equal(-1, Fmt.Tone(80, 100));
    }

    [Fact]
    public void MainScoreOfAWorldOnlyRunIsItsPoints()
    {
        // eine 3D-Welt allein zählt in keinen Bereich: dann gelten ihre eigenen Punkte
        var run = new BenchRun { Kind = "gpu", Tests = [new TestResult { Id = "world.x", Category = BenchCategory.Gpu, Score = 5000 }] };
        Assert.True(run.MainScore > 0);
        Assert.Equal(0, new BenchRun { Kind = "gpu" }.MainScore);
    }

    [Fact]
    public void SkippedUpdateMatchesPrereleases()
    {
        var rc = new AppRelease(new Version(2, 0, 0), Stage: AppUpdate.Rc);
        Assert.True(AppUpdate.SameRelease("2.0.0-rc1", rc));                    // App schreibt „-rc1“, das Release heißt „2.0.0-rc“
        Assert.False(AppUpdate.SameRelease("2.0.0", rc));
        Assert.False(AppUpdate.SameRelease("", rc));
        Assert.True(AppUpdate.SameRelease("1.9.7", new AppRelease(new Version(1, 9, 7))));
        Assert.False(AppUpdate.SameRelease("1.9.6", new AppRelease(new Version(1, 9, 7))));
    }

    [Fact]
    public void DiskReadErrorCountsAsDriveErrorInsteadOfAbortingTheTest()
    {
        var state = new Bench.Stress.StressState();
        Assert.True(Bench.Stress.DiskStress.Io(() => { }, 0, 0, state));
        // defekter Block: zählt als Laufwerksfehler mit Stelle, statt als Ausnahme den ganzen Stabilitätstest zu beenden
        Assert.False(Bench.Stress.DiskStress.Io(() => throw new IOException("CRC"), 1L << 30, 2, state));
        Assert.Equal(1, state.DiskErrors);
        Assert.Contains("CRC", state.FirstError);
    }

    [Fact]
    public void NullListsInHandEditedSettingsDoNotBreakTheStart()
    {
        var s = System.Text.Json.JsonSerializer.Deserialize<Settings.AppSettings>("""{ "OnlineRemove": null, "OnlineKey": null, "OnlineGone": null, "GpuKey": null }""")!;
        s.Clamp();
        Assert.Empty(s.OnlineRemove);
        Assert.Empty(s.OnlineGone);
        Assert.Equal("", s.OnlineKey);
        Assert.Equal("", s.GpuKey);
    }

    [Fact]
    public void TrimmingKeepsTheNewestOwnRunsAndProtectedOnes()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            var runs = Enumerable.Range(0, 30).Select(i => new BenchRun { Kind = "cpu", When = DateTime.Now.AddMinutes(i) }).ToList();
            var shared = runs[2];
            foreach (var r in runs) store.Add(r, 1000);
            // von 30 auf 10: die 10 neuesten bleiben, der geteilte alte auch
            store.Add(new BenchRun { Kind = "cpu", When = DateTime.Now.AddHours(1) }, 10, r => r == shared);
            Assert.Equal(11, store.Runs.Count);
            Assert.Contains(shared, store.Runs);
            Assert.DoesNotContain(runs[19], store.Runs);
            Assert.Contains(runs[21], store.Runs);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("Intel(R) Xeon(R) CPU E5-2680 v4 @ 2.40GHz", "Intel Xeon CPU E5-2680 v4")]
    [InlineData("Intel(R) Core(TM)2 Quad CPU Q9550 @ 2.83GHz", "Intel Core2 Quad CPU Q9550")]
    [InlineData("Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz", "Intel Core i7-8700K")]
    [InlineData("AMD Ryzen 7 5700X 8-Core Processor", "AMD Ryzen 7 5700X")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
    public void ShortNamesKeepTheModelNumber(string raw, string expected) =>
        Assert.Equal(expected, Online.OnlineResults.Short(raw));

    [Fact]
    public void NullEntriesInOnlineListsAreDropped()
    {
        var s = System.Text.Json.JsonSerializer.Deserialize<Settings.AppSettings>("""{ "OnlinePending": [null, "a|2026-01-01T00:00:00Z"], "OnlineGone": [null] }""")!;
        s.Clamp();
        Assert.Equal(["a|2026-01-01T00:00:00Z"], s.OnlinePending);
        Assert.Empty(s.OnlineGone);
    }

    [Fact]
    public void OwnSharesAreTakenOverOnceAndOnlyWithAKey()
    {
        var key = new string('k', 40);
        // vor 1.9.8: alles Geteilte war mit diesem Schlüssel geteilt
        var old = System.Text.Json.JsonSerializer.Deserialize<Settings.AppSettings>(
            $$"""{ "OnlineKey": "{{key}}", "OnlineShared": ["a"], "OnlinePending": ["b|2026-01-01T00:00:00Z"], "OnlineGone": ["c|2026-01-01T00:00:00Z"] }""")!;
        old.Clamp();
        Assert.Equal(["a", "b", "c"], old.OnlineMine!.Order());
        // übernommener Verlauf ohne Schlüssel: nichts davon ist von hier entfernbar, auch nicht nach dem ersten neuen Schlüssel
        var moved = System.Text.Json.JsonSerializer.Deserialize<Settings.AppSettings>("""{ "OnlineShared": ["a"] }""")!;
        moved.Clamp();
        Assert.Empty(moved.OnlineMine!);
        moved.OnlineKey = key;
        moved.Clamp();
        Assert.Empty(moved.OnlineMine!);
    }

    [Fact]
    public void LeftoversOfACrashAreRemovedOnEveryDrive()
    {
        // nach einem Bluescreen: die Testdatei des Systemlaufwerks liegt noch da, getestet wird danach ein anderes Laufwerk oder gar keines
        var dir = Bench.Disk.DiskBench.TestFolder(Path.GetPathRoot(Environment.SystemDirectory)!);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"gimbo-bench-{Guid.NewGuid():N}.tmp");
        File.WriteAllBytes(file, new byte[4096]);
        Bench.Disk.DiskBench.RemoveAllLeftovers();
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void FirstStartCanRemoveWhatItShares()
    {
        var folder = Settings.AppSettings.Folder;
        Settings.AppSettings.Folder = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}");
        try
        {
            // ohne settings.json: die Liste muss es geben, sonst kommt das erste geteilte Ergebnis nie hinein
            Assert.NotNull(Settings.AppSettings.Load().OnlineMine);
        }
        finally
        {
            Settings.AppSettings.Folder = folder;
        }
    }

    [Fact]
    public void FailedDeleteKeepsTheRun()
    {
        var file = Path.Combine(Path.GetTempPath(), $"gimbo-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new ResultStore(file);
            store.Import("[" + ResultStore.Export(new BenchRun { Kind = "cpu", Tests = [new TestResult { Id = "cpu.lz.1", Category = BenchCategory.Cpu, Score = 1000 }] }) + "]");
            var run = Assert.Single(store.Runs);
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                store.Remove(run);
                Assert.NotNull(store.SaveError);
                store.Remove(store.Runs.ToList());
                Assert.NotNull(store.SaveError);
            }
            // nicht gespeichert heißt: nicht gelöscht, auch nicht beim nächsten gelungenen Speichern
            Assert.Same(run, Assert.Single(store.Runs));
        }
        finally
        {
            try { File.Delete(file); } catch { }
        }
    }

    [Fact]
    public void FailedReadKeepsTheLastCompleteGroup()
    {
        static InfoGroup G(string key, string value, bool incomplete = false)
        {
            var g = new InfoGroup { Key = key, Incomplete = incomplete };
            if (value.Length > 0) g.Rows.Add(new InfoRow("Name", "Name", value));
            return g;
        }
        List<InfoGroup> before = [G("cpu", "alt"), G("disk", "alt"), G("battery", "alt")];
        // Prozessor nur halb gelesen, Laufwerke neu, Akku wirklich weg
        var now = SystemDetails.KeepComplete([G("cpu", "halb", true), G("disk", "neu"), G("battery", "")], before);
        Assert.Equal(["cpu=alt", "disk=neu"], now.Select(g => g.Key + "=" + g.Rows[0].Value));
        // scheitert eine Abfrage immer, zählt der neue Stand: sonst fröre die Gruppe auf dem allerersten ein
        Assert.Equal("neu", Assert.Single(SystemDetails.KeepComplete([G("disk", "neu", true)], [G("disk", "alt", true)])).Rows[0].Value);
        // ohne früheren Stand bleibt das Halbe
        Assert.Equal("halb", Assert.Single(SystemDetails.KeepComplete([G("cpu", "halb", true)], null)).Rows[0].Value);
    }

    [Fact]
    public void TimingsGoIntoFreshlyReadGroupsOnlyOnce()
    {
        var rep = LowLevelStore.Demo();
        var ram = new InfoGroup { Key = "ram" };
        ram.Rows.Add(new InfoRow("Speichertakt", "Memory speed", "6000 MT/s"));
        for (int i = 0; i < 2; i++) LowLevelStore.MergeIntoRam([ram], rep);
        Assert.Single(ram.Rows, r => r.De == "Timings (eingestellt)");
        Assert.Single(ram.Rows, r => r.De == "Infinity Fabric (FCLK)");
        Assert.Equal(3, ram.Rows.Count);
    }

    [Fact]
    public void MainScoreIsOnlyComparedForTheSameMeasurement()
    {
        static BenchRun Run(string kind, params (string Id, double Score)[] tests) => new()
        {
            Kind = kind,
            Tests = [.. tests.Select(t => new TestResult { Id = t.Id, Category = t.Id.StartsWith("cpu.") ? BenchCategory.Cpu : BenchCategory.Gpu, Score = t.Score })],
        };
        var cpuIds = Scoring.Reference.Keys.Where(k => k.StartsWith("cpu.")).ToList();
        var full = Run("cpu", [.. cpuIds.Select(k => (k, 11000.0))]);
        var single = Run("cpu", [.. cpuIds.Where(k => k.EndsWith(".1")).Select(k => (k, 9000.0))]);
        Assert.Equal(0, Scoring.ComparableMain(single, full));
        Assert.True(Scoring.ComparableMain(full, full) > 0);
        Assert.True(Scoring.ShareTest(single, full));

        // Weltenreise gegen Rechentest: beide „Grafik“, aber nichts Gemeinsames
        var compute = Run("gpu", ("gpu.flops", 10000), ("gpu.bandwidth", 10000));
        var world = Run("gpu", ("gpu.world.tour", 8000));
        Assert.Equal(0, Scoring.ComparableMain(world, compute));
        Assert.False(Scoring.ShareTest(world, compute));
        Assert.Equal(8000, Scoring.ComparableMain(world, Run("gpu", ("gpu.world.tour", 9000))));
        Assert.Equal(0, Scoring.ComparableMain(world, Run("gpu", ("gpu.world.other", 9000))));
        Assert.Equal(0, Scoring.ComparableMain(full, compute));
    }

    [Fact]
    public void EfficiencyCoresHaveTheirOwnNominalClock()
    {
        Dictionary<string, double> nominal = [];
        // Leistungskern 3,2 GHz; Sparkern 2,4 GHz, gerade auf die Hälfte gedrosselt
        SensorHub.LearnNominal(nominal, new() { ["0,0"] = 3200, ["0,1"] = 1200 }, new() { ["0,0"] = 100, ["0,1"] = 50 });
        Assert.Equal(3200, nominal["0,0"]);
        Assert.Equal(2400, nominal["0,1"]);
        // später gedrosselt: der gemerkte Wert bleibt
        SensorHub.LearnNominal(nominal, new() { ["0,0"] = 1050 }, new() { ["0,0"] = 33 });
        Assert.Equal(3200, nominal["0,0"]);
    }

    /// <summary>Liefert eine feste Datei, wie GitHub das Update-Paket.</summary>
    private sealed class WholeFile(byte[] data) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
    }

    [Fact]
    public void CacheCurveNamesLevelsNotTransitions()
    {
        static string Names(bool complete, params double[] lat) => string.Join(" ", CacheLevels.Find(lat, complete).Select(l => $"{l.Name}:{l.From}-{l.To}"));
        Assert.Equal("L1:0-1 L2:2-3 L3:4-5 RAM:6-7", Names(true, 1, 1, 3, 3, 11, 12, 80, 85));
        // ein Punkt zwischen L3 und RAM: gehört zu keiner Stufe
        Assert.Equal("L1:0-1 L2:2-3 L3:4-5 RAM:7-8", Names(true, 1, 1, 3, 3, 11, 12, 35, 80, 85));
        // kleiner L3 aus einem Punkt, mit und ohne Übergang dahinter
        Assert.Equal("L1:0-1 L2:2-3 L3:4-4 RAM:5-6", Names(true, 1, 1, 3, 3, 12, 80, 85));
        Assert.Equal("L1:0-1 L2:2-3 L3:4-4 RAM:6-7", Names(true, 1, 1, 3, 3, 12, 35, 80, 85));
        Assert.Equal("L1:0-1 L2:2-3 RAM:4-4", Names(true, 1, 1, 3, 3, 80)); // ohne L3
        Assert.Equal("L1:0-1 L2:2-3 L3:4-4", Names(false, 1, 1, 3, 3, 11)); // misst noch
        Assert.Equal("L1:0-1", Names(true, 1, 1));
        Assert.Equal("", Names(false));
    }
}
