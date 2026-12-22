using GimboBench.Core.Bench;
using GimboBench.Core.Online;
using GimboBench.Core.Settings;

namespace GimboBench.Core.Tests;

public class OnlineTests
{
    /// <summary>Vollständiger Komplett-Test der aktuellen Testversion, jeder Test factor-mal so schnell wie der Referenz-PC.</summary>
    internal static BenchRun FullRun(int threads = 16, double factor = 1.2)
    {
        var run = new BenchRun
        {
            Kind = "all",
            StandardSettings = true,
            AppVersion = "1.1.0",
            Cpu = "AMD Ryzen 7 7800X3D 8-Core Processor",
            Gpu = "NVIDIA GeForce RTX 4080 SUPER",
            Ram = "32 GB DDR5-6000 · 2 Module",
            Os = "Windows 11 Pro 26H2",
            Note = "mein PC im Büro",
            TestVersion = Scoring.TestVersion,
            Setup =
            [
                new SetupGroup { Key = "cpu", De = "Prozessor", En = "Processor", Headline = "AMD Ryzen 7 7800X3D", Rows = [new SetupRow { De = "Kerne / Threads", En = "Cores / threads", Value = $"8 / {threads}" }] },
                new SetupGroup { Key = "net", De = "Netzwerk", En = "Network", Rows = [new SetupRow { De = "Adapter", En = "Adapter", Value = "Realtek 2.5GbE" }] },
            ],
        };
        foreach (var (id, reference) in Scoring.Reference)
        {
            bool lower = Scoring.LowerIsBetter(id);
            double value = lower ? reference / factor : reference * factor;
            var cat = id[..id.IndexOf('.')] switch { "cpu" => BenchCategory.Cpu, "gpu" => BenchCategory.Gpu, "mem" => BenchCategory.Memory, _ => BenchCategory.Disk };
            var t = new TestResult { Id = id, Category = cat, De = id, En = id, Score = Scoring.Points(id, value, !lower), Series = [1, 2, 3] };
            t.Metrics.Add(Metric.Of("rate", "Wert", "Value", value, "x", !lower));
            if (id.StartsWith("cpu.") && id.EndsWith(".n")) t.Metrics.Add(Metric.Of("threads", "Threads", "Threads", threads, ""));
            run.Tests.Add(t);
        }
        return run;
    }

    [Fact]
    public void SharedRunLeavesOutPrivateParts()
    {
        var run = FullRun();
        run.Tests.Add(new TestResult { Id = "disk.extra", Category = BenchCategory.Disk, Error = @"Zugriff verweigert: C:\Users\max\AppData" });
        run.Setup.Add(new SetupGroup { Key = "perf", Rows = [new SetupRow { De = "Energiesparplan", Value = "Mein Gaming-Plan" }, new SetupRow { De = "Ladestand", Value = "57 %" },
                                                             new SetupRow { De = "Spielmodus", Value = "an" }] });
        run.Setup.Add(new SetupGroup { Key = "smart", Rows = [new SetupRow { De = "Zustand", Value = "gut" }] });
        var shared = OnlineResults.ForSharing(run);
        var perf = shared.Setup.Single(g => g.Key == "perf").Rows;
        Assert.DoesNotContain(perf, r => r.Value == "Mein Gaming-Plan" || r.De == "Ladestand");
        Assert.Contains(perf, r => r.De == "Spielmodus");
        Assert.DoesNotContain(shared.Setup, g => g.Key == "smart");
        Assert.Equal("", shared.Note);
        Assert.DoesNotContain(shared.Setup, g => g.Key == "net");
        Assert.All(shared.Tests, t => Assert.Null(t.Series));
        Assert.DoesNotContain(shared.Tests, t => t.Error != null);
        Assert.Equal(Scoring.Reference.Count, shared.Tests.Count);
        // das Original bleibt unverändert
        Assert.Equal("mein PC im Büro", run.Note);
        Assert.NotNull(run.Tests[0].Series);
    }

    [Fact]
    public void BrokenSettingsKeepTheOnlineKey()
    {
        var key = OnlineResults.NewKey();
        Assert.Equal(key, AppSettings.RescueKey($"{{ \"Language\": \"de\", \"OnlineKey\": \"{key}\", \"GpuWidth\": 25"));
        Assert.Equal("", AppSettings.RescueKey("{ \"OnlineKey\": \"\" , kaputt"));
        Assert.Equal("", AppSettings.RescueKey("Müll"));
    }

    [Fact]
    public void EncodedRunRoundTrips()
    {
        var shared = OnlineResults.ForSharing(FullRun());
        var data = OnlineResults.Encode(shared);
        Assert.StartsWith(OnlineResults.Prefix, data);
        Assert.Matches("^GB1\\.[A-Za-z0-9_-]+$", data);
        // so entpackt auch der Server (tools/accept.py)
        var b64 = data[OnlineResults.Prefix.Length..].Replace('-', '+').Replace('_', '/');
        b64 += new string('=', (4 - b64.Length % 4) % 4);
        using var gz = new System.IO.Compression.GZipStream(new MemoryStream(Convert.FromBase64String(b64)), System.IO.Compression.CompressionMode.Decompress);
        var back = System.Text.Json.JsonSerializer.Deserialize<BenchRun>(gz, new System.Text.Json.JsonSerializerOptions { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals })!;
        Assert.Equal(shared.Id, back.Id);
        Assert.Equal(shared.Tests.Count, back.Tests.Count);
        Assert.Equal(shared.Total, back.Total, 6);
        Assert.True(back.StandardSettings); // der Server lehnt ab Testversion 3 ohne ab
        var file = Environment.GetEnvironmentVariable("GIMBO_BLOB_OUT");
        if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, "### System\n\n" + OnlineResults.Summary(shared) + "\n\n### Daten · Data\n\n" + data + "\n");
    }

    [Fact]
    public void OwnerHashMatchesTheAction()
    {
        // gleiche Rechnung wie owner_of() in tools/accept.py des Ergebnis-Repos
        var id = Guid.Parse("31da1015-28a8-4e56-9a7d-ebb70613a809");
        // Wert aus Python: hashlib.sha256(b'geheim:31da1015-28a8-4e56-9a7d-ebb70613a809').hexdigest()
        Assert.Equal("9512327aec755986ca0a9fef171650b0a3c80a8ae1ff208c59f5bb22945c012b", OnlineResults.Owner("geheim", id));
        Assert.NotEqual(OnlineResults.Owner("geheim", id), OnlineResults.Owner("geheim", Guid.NewGuid()));
        var key = OnlineResults.NewKey();
        Assert.Matches("^[A-Za-z0-9_-]{43}$", key);
        Assert.NotEqual(key, OnlineResults.NewKey());
    }

    [Fact]
    public async Task SubmitAndRemoveReachTheWorker()
    {
        // nur mit laufendem Worker (npx wrangler dev im Ordner worker/ des Ergebnis-Repos): GIMBO_WORKER_URL=http://localhost:8799
        var api = Environment.GetEnvironmentVariable("GIMBO_WORKER_URL");
        if (string.IsNullOrEmpty(api)) return;
        using var http = OnlineResults.CreateClient();
        var shared = OnlineResults.ForSharing(FullRun());
        await OnlineResults.SubmitAsync(http, api, shared, "e2e-schluessel-e2e-schluessel-e2e-schluessel");
        await OnlineResults.RemoveAsync(http, api, shared.Id, "e2e-schluessel-e2e-schluessel-e2e-schluessel");
        var bad = await Assert.ThrowsAsync<ShareException>(() => OnlineResults.RemoveAsync(http, api, shared.Id, "kurz"));
        Assert.Contains("400", bad.Message);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "gimbo-e2e-id.txt"), shared.Id.ToString("D"));
    }

    [Fact]
    public void IndexKeepsOnlyHttpsApi()
    {
        Assert.Equal("https://gimbo-bench.hiarni.workers.dev", OnlineResults.ParseIndex("""{"v":1,"api":"https://gimbo-bench.hiarni.workers.dev/","results":[]}""").Api);
        Assert.Equal("", OnlineResults.ParseIndex("""{"v":1,"api":"https://gimbo-bench.evil.workers.dev","results":[]}""").Api);
        Assert.Equal("", OnlineResults.ParseIndex("""{"v":1,"api":"https://evilhiarni.workers.dev","results":[]}""").Api);
        Assert.Equal("", OnlineResults.ParseIndex("""{"v":1,"api":"http://evil.example","results":[]}""").Api);
        Assert.Equal("", OnlineResults.ParseIndex("""{"v":1,"results":[]}""").Api);
    }

    [Fact]
    public void OnlyCompleteOwnRunsAreShareable()
    {
        Assert.Null(OnlineResults.WhyNotShareable(FullRun(), 16));
        var imported = FullRun();
        imported.Imported = true;
        Assert.NotNull(OnlineResults.WhyNotShareable(imported, 16));
        var old = FullRun();
        old.TestVersion = 1;
        Assert.NotNull(OnlineResults.WhyNotShareable(old, 16));
        var noWrite = FullRun();
        noWrite.Tests.RemoveAll(t => t.Id.EndsWith(".write") && t.Id.StartsWith("disk."));
        Assert.NotNull(OnlineResults.WhyNotShareable(noWrite, 16));
        // maßgeblich sind die Threads laut Lauf: nach einem Umbau auf einen größeren Prozessor bleibt ein alter Lauf teilbar
        var before = FullRun(threads: 12);
        before.Setup[0].Rows[0].Value = "6 / 12";
        Assert.Null(OnlineResults.WhyNotShareable(before, 32));
        // ohne die Zeile gilt die Zahl dieses PCs
        var noRow = FullRun(threads: 8);
        noRow.Setup.RemoveAll(g => g.Key == "cpu");
        Assert.NotNull(OnlineResults.WhyNotShareable(noRow, 16));
        // das Datum muss so plausibel sein wie bei der Prüfung online
        var clock = FullRun();
        clock.When = new DateTime(2024, 1, 1);
        Assert.NotNull(OnlineResults.WhyNotShareable(clock, 16));
        // auf 8 Threads begrenzt gestartet: Windows meldet der App 8, der Lauf selbst 16 (so prüft auch der Server)
        var limited = FullRun(threads: 8);
        limited.Setup[0].Rows[0].Value = "8 / 16";
        Assert.NotNull(OnlineResults.WhyNotShareable(limited, 8));
        var shortened = FullRun();
        shortened.StandardSettings = false;
        Assert.NotNull(OnlineResults.WhyNotShareable(shortened, 16));
        var weak = FullRun();
        weak.Tests[0].Score = 150; // schwache Grafik im Prozessor, Festplatte: geht online durch
        Assert.Null(OnlineResults.WhyNotShareable(weak, 16));
        weak.Tests[0].Score = 5;
        Assert.NotNull(OnlineResults.WhyNotShareable(weak, 16));
        var cpuOnly = FullRun();
        cpuOnly.Kind = "cpu";
        cpuOnly.Tests.RemoveAll(t => t.Category != BenchCategory.Cpu);
        Assert.Null(OnlineResults.WhyNotShareable(cpuOnly, 16));
    }

    [Fact]
    public void IndexDropsBrokenEntries()
    {
        var json = """
            {"v":1,"updated":"2026-12-08T10:00:00Z","count":3,"results":[
              {"id":"6f1c2d0e-1111-4222-8333-944455556666","kind":"all","tv":2,"cpu":"AMD Ryzen 7 7800X3D","gpu":"RTX","ram":"32 GB DDR5-6000","total":15000,"cat":{"Cpu":12000},"user":"a","issue":1,"added":"2026-12-08T10:00:00Z"},
              {"id":"kaputt","total":1},
              null
            ]}
            """;
        var index = OnlineResults.ParseIndex(json);
        var e = Assert.Single(index.Results);
        Assert.Equal(12000, e.ScoreFor("cpu"));
        Assert.Equal(15000, e.ScoreFor("all"));
        Assert.Equal(0, e.ScoreFor("gpu"));
        Assert.Throws<InvalidDataException>(() => OnlineResults.ParseIndex("""{"v":7,"results":[]}"""));
    }

    [Fact]
    public void ReadsResultFileWrittenByTheAction()
    {
        // so schreibt tools/accept.py im Ergebnis-Repo eine Datei (gekürzt auf zwei Tests)
        var json = """
            {"meta": {"user": "test", "issue": 0, "added": "2026-12-08T07:03:05Z"}, "run": {"Id": "36776910-03a6-4bdc-a719-487262b0a575", "When": "2026-12-08T08:02:46", "Kind": "all", "AppVersion": "1.1.0", "Cpu": "AMD Ryzen 7 7800X3D 8-Core Processor", "Gpu": "NVIDIA GeForce RTX 4080 SUPER", "Ram": "32 GB DDR5-6000 · 2 Module", "Os": "Windows 11 Pro 26H2", "Note": "", "TestVersion": 2, "Setup": [{"Key": "cpu", "De": "Prozessor", "En": "Processor", "Headline": "AMD Ryzen 7 7800X3D", "Rows": [{"De": "Kerne / Threads", "En": "Cores / threads", "Value": "8 / 16", "Advanced": false}]}], "Imported": true, "Tests": [{"Id": "cpu.render.1", "Category": "Cpu", "De": "cpu.render.1", "En": "cpu.render.1", "Score": 12000.0, "Metrics": [{"Key": "rate", "De": "Wert", "En": "Value", "Value": 1.05, "Unit": "x", "HigherIsBetter": true}], "Seconds": 0}, {"Id": "mem.latency", "Category": "Memory", "De": "mem.latency", "En": "mem.latency", "Score": 12000.0, "Metrics": [{"Key": "rate", "De": "Wert", "En": "Value", "Value": 72.33333333333333, "Unit": "x", "HigherIsBetter": false}], "Seconds": 0}]}}
            """;
        var run = OnlineResults.ParseRun(json);
        Assert.True(run.Imported);
        Assert.Equal(2, run.Tests.Count);
        Assert.Equal(BenchCategory.Memory, run.Tests[1].Category);
        Assert.False(run.Tests[1].Metrics[0].HigherIsBetter);
        Assert.Equal(new DateTime(2026, 12, 8, 8, 2, 46), run.When);
        Assert.Equal("8 / 16", run.Setup[0].Rows[0].Value);
    }

    [Theory]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor", "ryzen 7 7800x3d")]
    [InlineData("13th Gen Intel(R) Core(TM) i7-13700K", "13th gen i7-13700k")]
    [InlineData("NVIDIA GeForce RTX 4080 SUPER", "rtx 4080 super")]
    [InlineData("AMD Radeon RX 7900 XTX", "rx 7900 xtx")]
    public void ModelNamesAreNormalized(string name, string model) => Assert.Equal(model, OnlineResults.Model(name));

    [Fact]
    public void SimilarSystemsPreferSameHardware()
    {
        var run = FullRun();
        OnlineEntry E(string id, string cpu, string gpu, string ram, double total) =>
            new() { Id = id, Kind = "all", TestVersion = Scoring.TestVersion, Cpu = cpu, Gpu = gpu, Ram = ram, Total = total, Cat = new() { ["Cpu"] = total } };
        var entries = new[]
        {
            E("00000000-0000-4000-8000-000000000001", "Intel Core i5-12400", "NVIDIA GeForce RTX 3060", "16 GB DDR4-3200", run.Total),
            E("00000000-0000-4000-8000-000000000002", "AMD Ryzen 7 7800X3D 8-Core Processor", "NVIDIA GeForce RTX 4080 SUPER", "32 GB DDR5-6000 · 2 modules", run.Total * 0.7),
            E("00000000-0000-4000-8000-000000000003", "AMD Ryzen 7 7800X3D 8-Core Processor", "AMD Radeon RX 7900 XTX", "32 GB DDR5-6400", run.Total * 1.05),
            E("00000000-0000-4000-8000-000000000004", "Intel Core i3-10100", "Intel UHD Graphics 630", "8 GB DDR4-2666", run.Total * 0.2),
            E(run.Id.ToString(), run.Cpu, run.Gpu, run.Ram, run.Total),
        };
        var hits = OnlineResults.Similar(run, entries);
        Assert.Equal(["00000000-0000-4000-8000-000000000002", "00000000-0000-4000-8000-000000000003", "00000000-0000-4000-8000-000000000001"], hits.Select(h => h.Entry.Id));
        Assert.DoesNotContain(hits, h => h.Entry.Id == run.Id.ToString());

        // ein älteres, höheres Ergebnis desselben PCs (ältere Testversion) darf den aktuellen Treffer nicht verdrängen
        var old = E("00000000-0000-4000-8000-000000000005", "AMD Ryzen 7 7800X3D 8-Core Processor", "NVIDIA GeForce RTX 4080 SUPER", "32 GB DDR5-6000 · 2 Module", run.Total * 2);
        old.TestVersion = Scoring.TestVersion - 1;
        Assert.Contains(OnlineResults.Similar(run, [.. entries, old]), h => h.Entry.Id == "00000000-0000-4000-8000-000000000002");

        // eigene andere geteilte Läufe sind kein „anderer Nutzer“
        Assert.DoesNotContain(OnlineResults.Similar(run, entries, exclude: ["00000000-0000-4000-8000-000000000002"]),
                              h => h.Entry.Id == "00000000-0000-4000-8000-000000000002");
    }

    [Fact]
    public void OnlyRealRejectionsDropARemoval()
    {
        Assert.True(new ShareException("", 0).Retry);   // offline
        Assert.True(new ShareException("", 500).Retry); // Worker-Fehler „server“
        Assert.True(new ShareException("", 429).Retry);
        Assert.True(new ShareException("", 408).Retry);
        Assert.False(new ShareException("", 400).Retry);
        Assert.False(new ShareException("", 413).Retry);
    }

    private sealed class Answer(System.Net.HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    [Fact]
    public async Task AnOlderListFromTheMirrorDoesNotReplaceANewerOne()
    {
        var keep = AppSettings.Folder;
        AppSettings.Folder = Path.Combine(Path.GetTempPath(), "gimbo-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cache = Path.Combine(OnlineResults.CacheFolder, "index.json");
            Directory.CreateDirectory(OnlineResults.CacheFolder);
            File.WriteAllText(cache, "{\"v\":1,\"updated\":\"2026-12-20T10:00:00Z\",\"results\":[]}");
            File.SetLastWriteTimeUtc(cache, DateTime.UtcNow.AddDays(-1)); // abgelaufen: lädt neu
            using var http = new HttpClient(new Answer(System.Net.HttpStatusCode.OK, "{\"v\":1,\"updated\":\"2026-12-20T08:00:00Z\",\"results\":[]}"));
            var index = await OnlineResults.LoadIndexAsync(http, false);
            Assert.Equal("2026-12-20T10:00:00Z", index.Updated);
            Assert.Contains("10:00:00", File.ReadAllText(cache));
        }
        finally
        {
            try { Directory.Delete(AppSettings.Folder, true); } catch { }
            AppSettings.Folder = keep;
        }
    }

    [Fact]
    public async Task ABlockPageDoesNotCountAsAnswerOfTheService()
    {
        async Task<ShareException?> Post(System.Net.HttpStatusCode s, string body)
        {
            using var http = new HttpClient(new Answer(s, body));
            try { await OnlineResults.RemoveAsync(http, "https://x.test", Guid.NewGuid(), "k"); return null; }
            catch (ShareException e) { return e; }
        }
        // Sperrseite eines Firmennetzes: Entfernen bleibt vorgemerkt
        Assert.True((await Post(System.Net.HttpStatusCode.Forbidden, "<html>blocked</html>"))!.Retry);
        // 200 mit Anmeldeseite ist kein Erfolg
        Assert.NotNull(await Post(System.Net.HttpStatusCode.OK, "<html>login</html>"));
        // echte Ablehnung des Dienstes bleibt endgültig, 202 ist Erfolg
        Assert.False((await Post(System.Net.HttpStatusCode.Forbidden, "{\"error\":\"key\"}"))!.Retry);
        Assert.Null(await Post(System.Net.HttpStatusCode.Accepted, "{\"ok\":true}"));
    }

    [Fact]
    public void BestPerSystemKeepsOneEntryPerPc()
    {
        OnlineEntry E(string id, string kind, double total, double gpu, string cpu = "Ryzen 9 9900X") =>
            new() { Id = id, Kind = kind, Total = total, Cpu = cpu, Gpu = "RTX 5080", Ram = "64 GB DDR5-6000", Board = "X870E", Cat = new() { ["Gpu"] = gpu } };
        var list = new[] { E("a", "all", 17729, 14411), E("b", "gpu", 14211, 14211), E("c", "all", 9640, 9000, "Ryzen 7 5700X") };
        var gpu = OnlineResults.BestPerSystem(list, e => e.ScoreFor("gpu"));
        Assert.Equal(["a", "c"], gpu.Select(e => e.Id).OrderBy(x => x));
        // nur Komplett-Tests zählen für den Gesamtwert, der reine Grafik-Lauf fällt dort ohnehin heraus
        Assert.Equal(2, OnlineResults.BestPerSystem(list, e => e.ScoreFor("all")).Count);
        // dieselbe Maschine, einmal auf Englisch geteilt: zählt nicht doppelt
        var en = E("d", "gpu", 14000, 14000); en.Ram = "64 GB DDR5-6000 · 2 modules";
        var de = E("e", "all", 17000, 14100); de.Ram = "64 GB DDR5-6000 · 2 Module";
        Assert.Single(OnlineResults.BestPerSystem([en, de], e => e.ScoreFor("gpu")));
        // ein fremder PC mit gleicher Hardware und mehr Punkten verdrängt das eigene Ergebnis nicht
        var mine = new HashSet<string> { "a" };
        var other = E("f", "all", 18000, 15000);
        Assert.Equal(["a", "c", "f"], OnlineResults.BestPerSystem([.. list, other], e => e.ScoreFor("gpu"), mine).Select(e => e.Id).OrderBy(x => x));
    }

    [Fact]
    public void OldSetupRowsMatchTodaysNames()
    {
        Assert.Equal("Shader (CUDA-Kerne)", SetupRow.Canon("Recheneinheiten (CUDA-Kerne)"));
        Assert.Equal("Speichertakt", SetupRow.Canon("Höchsttakt Speicher"));
        Assert.Equal("4,02 / – GHz", SetupRow.CleanClock("4,02 / 10,40 GHz"));
        Assert.Equal("6,90 / 7,20 GHz", SetupRow.CleanClock("6,90 / 7,20 GHz")); // Übertakter mit Stickstoff
        Assert.Equal("4.02 / 4.65 GHz", SetupRow.CleanClock("4.02 / 4.65 GHz"));
        Assert.Equal("– / 5,63 GHz", SetupRow.CleanClock("– / 5,63 GHz"));
    }
}
