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
        return (zip, new WorldPackage(id, "Probe", "1.0.0", "https://example.invalid/Probe.zip", len, len, sha, folder));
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
