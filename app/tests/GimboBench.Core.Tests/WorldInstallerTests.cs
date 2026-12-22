using System.IO.Compression;
using System.Security.Cryptography;
using GimboBench.Core.Bench.Worlds;
using Xunit;

namespace GimboBench.Core.Tests;

[Collection("WorldRoot")]
public class WorldInstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "gb-welt-" + Guid.NewGuid().ToString("N"));

    public WorldInstallerTests()
    {
        Directory.CreateDirectory(_root);
        WorldCatalog.TestRoot = Path.Combine(_root, "worlds");
        Directory.CreateDirectory(WorldInstaller.TempDir);
    }

    public void Dispose()
    {
        WorldCatalog.TestRoot = null;
        try { Directory.Delete(_root, true); } catch { }
    }

    private (string Zip, WorldPackage Pkg) MakeZip(string id = "probe", string? evilEntry = null, string folder = "Probe")
    {
        var zip = Path.Combine(_root, "probe.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            void Add(string name, string text)
            {
                using var w = new StreamWriter(z.CreateEntry(name, CompressionLevel.NoCompression).Open());
                w.Write(text);
            }
            Add($"{folder}/world.json", $$"""{ "id": "{{id}}", "de": "Probe", "en": "Probe", "exe": "Probe.exe", "version": "1.0.0" }""");
            Add($"{folder}/Probe.exe", "MZ");
            if (evilEntry != null) Add(evilEntry, "x");
        }
        var sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip))).ToLowerInvariant();
        var len = new FileInfo(zip).Length;
        return (zip, new WorldPackage(id, "1.0.0", "https://example.invalid/Probe.zip", len, len, sha, folder));
    }

    [Fact]
    public async Task InstallsCheckedZipIntoUserFolder()
    {
        var (zip, pkg) = MakeZip();
        await WorldInstaller.InstallZipAsync(pkg, zip, null, default);
        var w = Assert.Single(WorldCatalog.Load());
        Assert.Equal("probe", w.Id);
        Assert.True(w.Installed);
        Assert.True(WorldInstaller.IsUserWorld(w));
        // erneut installieren ersetzt die Welt, statt daneben eine zweite anzulegen
        await WorldInstaller.InstallZipAsync(pkg, zip, null, default);
        Assert.Single(WorldCatalog.Load());
        WorldInstaller.Remove(w);
        Assert.Empty(WorldCatalog.Load());
        // nur beiseitegeschoben: gelöscht wird danach im Hintergrund
        Assert.NotEmpty(Directory.GetDirectories(WorldInstaller.TempDir, "alt-*"));
        WorldInstaller.DeleteOld();
        Assert.Empty(Directory.GetDirectories(WorldInstaller.TempDir, "alt-*"));
    }

    [Fact]
    public async Task WrongChecksumIsRejectedAndNothingInstalled()
    {
        var (zip, pkg) = MakeZip();
        var bad = pkg with { Sha256 = new string('0', 64) };
        await Assert.ThrowsAsync<InvalidDataException>(() => WorldInstaller.InstallZipAsync(bad, zip, null, default));
        Assert.Empty(WorldCatalog.Load());
    }

    [Fact]
    public async Task EntryOutsideTheFolderIsRejected()
    {
        var (zip, pkg) = MakeZip(evilEntry: "../../boese.exe");
        await Assert.ThrowsAsync<InvalidDataException>(() => WorldInstaller.InstallZipAsync(pkg, zip, null, default));
        Assert.False(File.Exists(Path.Combine(_root, "boese.exe")));
        Assert.Empty(WorldCatalog.Load());
    }

    [Fact]
    public async Task PackageWithOtherWorldIdIsRejected()
    {
        var (zip, pkg) = MakeZip(id: "andere");
        await Assert.ThrowsAsync<InvalidDataException>(() => WorldInstaller.InstallZipAsync(pkg with { Id = "probe" }, zip, null, default));
        Assert.Empty(WorldCatalog.Load());
        // auch nach einem Fehler bleibt nichts Entpacktes liegen
        Assert.Empty(Directory.GetDirectories(WorldInstaller.TempDir, "entpacken-*"));
    }

    /// <summary>Liefert die ZIP in Teilbereichen wie der Webserver; mit fail scheitert, mit hang schweigt eine Anfrage.</summary>
    private sealed class RangeServer(byte[] data, Func<HttpRequestMessage, Exception?>? fail = null, Func<HttpRequestMessage, bool>? hang = null, string etag = "\"a\"") : HttpMessageHandler
    {
        public int Requests;
        public readonly System.Collections.Concurrent.ConcurrentBag<(long From, long To)> Ranges = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            Interlocked.Increment(ref Requests);
            if (req.Headers.Range is { } asked) Ranges.Add((asked.Ranges.Single().From!.Value, asked.Ranges.Single().To!.Value));
            if (hang?.Invoke(req) == true) await Task.Delay(Timeout.Infinite, ct);
            if (fail?.Invoke(req) is { } e) throw e;
            // ohne Bereich die ganze Datei (App-Update)
            if (req.Headers.Range is null) return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(data) };
            var r = req.Headers.Range.Ranges.Single();
            long from = r.From!.Value, to = Math.Min(r.To!.Value, data.Length - 1);
            var body = new ByteArrayContent(data, (int)from, (int)(to - from + 1));
            body.Headers.ContentRange = new System.Net.Http.Headers.ContentRangeHeaderValue(from, to, data.Length);
            var resp = new HttpResponseMessage(System.Net.HttpStatusCode.PartialContent) { Content = body };
            resp.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
            return resp;
        }
    }

    /// <summary>Hält beim Prüfen an, ohne Umweg über den Fenster-Thread (Progress<T> meldete zu spät).</summary>
    private sealed class StopAtCheck(CancellationTokenSource cts) : IProgress<WorldInstallStatus>
    {
        public void Report(WorldInstallStatus s) { if (s.Step == WorldInstallStep.Check) cts.Cancel(); }
    }

    /// <summary>Hält nach dem Entpacken eine Datei der neuen Welt offen: das Verschieben an ihren Platz scheitert dann.</summary>
    private sealed class HoldAfterUnpack(string file) : IProgress<WorldInstallStatus>
    {
        public FileStream? Held;
        public void Report(WorldInstallStatus s)
        {
            if (s.Step == WorldInstallStep.Unpack && s.Done == s.Total && Held == null) Held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
    }

    [Fact]
    public async Task FailedSwapBringsTheOldWorldBack()
    {
        var (zip, pkg) = MakeZip();
        await WorldInstaller.InstallZipAsync(pkg, zip, null, default);
        var hold = new HoldAfterUnpack(Path.Combine(WorldInstaller.TempDir, "entpacken-" + pkg.Id, pkg.Folder, "Probe.exe"));
        try
        {
            await Assert.ThrowsAnyAsync<IOException>(() => WorldInstaller.InstallZipAsync(pkg, zip, hold, default));
        }
        finally
        {
            hold.Held?.Dispose();
        }
        Assert.NotNull(hold.Held);
        var w = Assert.Single(WorldCatalog.Load());
        Assert.True(w.Installed);
        Assert.Empty(Directory.GetDirectories(WorldInstaller.TempDir, "alt-*"));
    }

    [Fact]
    public void PartsOfOlderVersionsAreDeleted()
    {
        var (_, pkg) = MakeZip();
        Directory.CreateDirectory(WorldInstaller.TempDir);
        var current = WorldInstaller.PartFile(pkg);
        var old = Path.Combine(WorldInstaller.TempDir, "Probe-0.9.0.zip.part");
        foreach (var f in new[] { current, current + ".json", old, old + ".json" }) File.WriteAllText(f, "x");
        WorldInstaller.ClearLeftovers(pkg);
        Assert.True(File.Exists(current));
        Assert.True(File.Exists(current + ".json"));
        Assert.False(File.Exists(old));
        Assert.False(File.Exists(old + ".json"));
    }

    [Fact]
    public async Task FullyLoadedZipInstallsWithoutServer()
    {
        var (zip, pkg) = MakeZip();
        var data = File.ReadAllBytes(zip);
        using (var cts = new CancellationTokenSource())
        using (var http = new HttpClient(new RangeServer(data)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => WorldInstaller.InstallAsync(http, pkg, new StopAtCheck(cts), cts.Token));
        Assert.Equal(pkg.Size, WorldInstaller.Resumable(pkg));
        // offline (oder neues ETag nach erneutem Hochladen): die fertige Datei wird geprüft statt verworfen
        var offline = new RangeServer(data, _ => new HttpRequestException("offline"));
        using (var http = new HttpClient(offline))
            await WorldInstaller.InstallAsync(http, pkg, null, default);
        Assert.Equal(0, offline.Requests);
        Assert.Single(WorldCatalog.Load());
    }

    [Fact]
    public async Task LeftoversFromUnpackingAreClearedBeforeTheSpaceCheck()
    {
        var (_, pkg) = MakeZip();
        var staging = Path.Combine(WorldInstaller.TempDir, "entpacken-" + pkg.Id);
        var old = Path.Combine(WorldInstaller.TempDir, "alt-" + pkg.Id + "-1");
        Directory.CreateDirectory(staging);
        Directory.CreateDirectory(old);
        File.WriteAllText(Path.Combine(staging, "gross.pak"), "x");
        using var http = new HttpClient(new RangeServer([], _ => new HttpRequestException("offline")));
        await Assert.ThrowsAsync<HttpRequestException>(() => WorldInstaller.InstallAsync(http, pkg, null, default));
        // weg, obwohl der Versuch gescheitert ist: sonst zählten sie beim nächsten Versuch wieder als belegter Platz
        Assert.False(Directory.Exists(staging));
        Assert.False(Directory.Exists(old));
    }

    [Fact]
    public async Task ConnectTimeoutIsAnErrorAndPartsRetryIt()
    {
        var (zip, pkg) = MakeZip();
        var data = File.ReadAllBytes(zip);
        var pause = WorldInstaller.RetryPause;
        WorldInstaller.RetryPause = TimeSpan.Zero;
        try
        {
            // Zeitgrenze schon bei der ersten Anfrage: Fehler, keine stille „Pause“
            using (var http = new HttpClient(new RangeServer(data, _ => new TaskCanceledException("connect timeout", new TimeoutException()))))
                await Assert.ThrowsAsync<IOException>(() => WorldInstaller.InstallAsync(http, pkg, null, default));
            // einmalige Zeitgrenze bei einem Teil: neuer Versuch, Download wird fertig
            int n = 0;
            using (var http = new HttpClient(new RangeServer(data, r => r.Headers.Range!.Ranges.Single().From > 0 && Interlocked.Increment(ref n) == 1
                ? new TaskCanceledException("connect timeout", new TimeoutException()) : null)))
                await WorldInstaller.InstallAsync(http, pkg, null, default);
            Assert.Single(WorldCatalog.Load());
        }
        finally { WorldInstaller.RetryPause = pause; }
    }

    [Fact]
    public async Task InterruptedDownloadResumesWithTheMissingPartOnly()
    {
        var (zip, pkg) = MakeZip();
        var data = File.ReadAllBytes(zip);
        long lastFrom = (pkg.Size + WorldInstaller.Parts - 1) / WorldInstaller.Parts * (WorldInstaller.Parts - 1);
        var pause = WorldInstaller.RetryPause;
        WorldInstaller.RetryPause = TimeSpan.Zero;
        try
        {
            // der letzte Teil scheitert (spät, damit die anderen fertig sind), die übrigen bleiben geladen
            using (var http = new HttpClient(new RangeServer(data, r => r.Headers.Range!.Ranges.Single().From == lastFrom
                ? Sleep(new HttpRequestException("weg")) : null)))
                await Assert.ThrowsAsync<HttpRequestException>(() => WorldInstaller.InstallAsync(http, pkg, null, default));
            Assert.Equal(lastFrom, WorldInstaller.Resumable(pkg));
            // anderes ETag beim zweiten Mal (Datei erneut hochgeladen): weiter statt von vorn, nur noch der fehlende Teil kommt
            var server = new RangeServer(data, etag: "\"b\"");
            using (var http = new HttpClient(server))
                await WorldInstaller.InstallAsync(http, pkg, null, default);
            Assert.All(server.Ranges, r => Assert.True(r == (0, 0) || r.From == lastFrom, $"unnötig geladen: {r}"));
            Assert.Single(WorldCatalog.Load());
        }
        finally { WorldInstaller.RetryPause = pause; }

        static Exception Sleep(Exception e)
        {
            Thread.Sleep(300);
            return e;
        }
    }

    [Fact]
    public async Task ServerThatNeverAnswersIsRetried()
    {
        var (zip, pkg) = MakeZip();
        var data = File.ReadAllBytes(zip);
        var (pause, idle) = (WorldInstaller.RetryPause, Util.Download.IdleTimeout);
        WorldInstaller.RetryPause = TimeSpan.Zero;
        Util.Download.IdleTimeout = TimeSpan.FromMilliseconds(300);
        try
        {
            // ein Teil bekommt beim ersten Mal keine Antwort: Zeitgrenze, neuer Versuch, fertig statt ewig zu warten
            int n = 0;
            using var http = new HttpClient(new RangeServer(data, hang: r => r.Headers.Range!.Ranges.Single().From > 0 && Interlocked.Increment(ref n) == 1));
            await WorldInstaller.InstallAsync(http, pkg, null, default).WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Single(WorldCatalog.Load());
        }
        finally { (WorldInstaller.RetryPause, Util.Download.IdleTimeout) = (pause, idle); }
    }

    [Fact]
    public async Task AppUpdateDownloadRetriesASilentServer()
    {
        // gleiche Sammlung wie die Welt-Tests: IdleTimeout ist global
        var data = new byte[64 * 1024];
        new Random(7).NextBytes(data);
        var file = Path.Combine(_root, "update.bin");
        var idle = Util.Download.IdleTimeout;
        Util.Download.IdleTimeout = TimeSpan.FromMilliseconds(300);
        try
        {
            int n = 0;
            using var http = new HttpClient(new RangeServer(data, hang: _ => Interlocked.Increment(ref n) == 1));
            await Util.Download.DownloadAsync(http, new Uri("https://example.invalid/u.zip"), file).WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Equal(data, File.ReadAllBytes(file));
        }
        finally { Util.Download.IdleTimeout = idle; }
    }

    [Fact]
    public void NewerPackageIsOfferedOnlyWhenNewer()
    {
        var installed = new WorldInfo { Id = "weltenreise", Exe = "x.exe", Version = "1.0.0", Folder = _root };
        File.WriteAllText(Path.Combine(_root, "x.exe"), "MZ");
        Assert.False(WorldInstaller.IsNewer(WorldInstaller.Wildwerk, installed));
        Assert.True(WorldInstaller.IsNewer(WorldInstaller.Wildwerk with { Version = "1.1.0" }, installed));
        Assert.True(WorldInstaller.IsNewer(WorldInstaller.Wildwerk, null));
    }

    [Fact]
    public void WorldsBesideTheExeAreNotRemovable()
    {
        Assert.False(WorldInstaller.IsUserWorld(new WorldInfo { Folder = Path.Combine(AppContext.BaseDirectory, "worlds", "x") }));
        Assert.False(WorldInstaller.IsUserWorld(new WorldInfo { Folder = WorldCatalog.UserRoot }));
        // eine Regel für Programm, Entpacken und Entfernen: nur echt darunter, kein Nachbarordner mit gleichem Anfang
        Assert.True(WorldCatalog.IsInside(@"C:\w\a", @"C:\w\a\b.exe"));
        Assert.False(WorldCatalog.IsInside(@"C:\w\a", @"C:\w\ab\b.exe"));
        Assert.False(WorldCatalog.IsInside(@"C:\w\a", @"C:\w\a\..\b.exe"));
        Assert.False(WorldCatalog.IsInside(@"C:\w\a", @"C:\w\a"));
    }

    [Fact]
    public void SingleZoneRunIsCompleteButWithoutPoints()
    {
        var tour = new WorldInfo { Id = "weltenreise", De = "Wildwerk", En = "Wildwerk", ReferenceFps = 30,
            Chapters = [new WorldInfo { Id = "bergwald", ReferenceFps = 25 }, new WorldInfo { Id = "halle", ReferenceFps = 21 }] };
        var o = new WorldRunOptions { Zones = ["halle"] };
        var r = new WorldRunResult { ResX = 2560, ResY = 1440, Seconds = 60, FrameMs = [.. Enumerable.Repeat(20.0, 100)],
            Worlds = [new WorldPart { Id = "halle", Seconds = 60, FrameMs = [.. Enumerable.Repeat(20.0, 100)] }] };
        var list = WorldRunner.ToResults(tour, r, o);
        Assert.Null(list[0].Error);                    // nur die gewählte Zone erwartet
        Assert.Equal(2, list.Count);
        Assert.Equal(0, list[0].Score);                // Einzeltest gibt keine Punkte
        Assert.False(WorldRunner.IsReference(o));
        Assert.False(WorldRunner.IsReference(new WorldRunOptions { Off = ["fell"] }));
    }

    [Theory]
    [InlineData(1, false, "DLSS", 1, null)]
    [InlineData(1, false, "DLAA", 1, null)]
    [InlineData(1, false, "TSR", 1, "DLSS")]
    [InlineData(3, true, "TSR", 1, "XeSS")]
    [InlineData(2, true, "FSR", 2, "2")]
    [InlineData(2, true, "FSR", 1, "FSR")]
    [InlineData(0, false, "TSR", 1, null)]
    public void SettingsNoteSaysWhatRanInstead(int upscaler, bool frameGen, string ran, int factor, string? contains)
    {
        var note = WorldRunner.SettingsNote(new WorldRunResult { Upscaler = ran, FrameGen = factor }, new WorldRunOptions { Upscaler = upscaler, FrameGen = frameGen });
        if (contains is null) Assert.Null(note);
        else Assert.Contains(contains, note);
    }
}
