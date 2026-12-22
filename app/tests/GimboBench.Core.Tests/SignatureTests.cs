using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GimboBench.Core.Util;

namespace GimboBench.Core.Tests;

public class SignatureTests
{
    private const string Sha = "ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12ab12";

    private static string Sign(ECDsa key, string name, string sha) =>
        Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes($"{name}\n{sha}"), HashAlgorithmName.SHA256));

    private static string Release(string tag, string asset, string digest, string body) => JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["tag_name"] = tag,
        ["body"] = body,
        ["assets"] = new[] { new Dictionary<string, string> { ["name"] = asset, ["browser_download_url"] = $"https://github.com/Hiarni/Gimbo-Bench/releases/download/{tag}/{asset}", ["digest"] = "sha256:" + digest } },
    });

    private static string Block(params string[] lines) => "Notizen\n\n<!-- gimbo-signature\n" + string.Join("\n", lines) + "\n-->\n";

    [Fact]
    public void AcceptsOnlyMatchingSignatureForThisVersion()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        const string zip = "Gimbo-Bench-v2.0.0.zip";

        var good = AppUpdate.ParseGitHub(Release("v2.0.0", zip, Sha, Block($"{zip} {Sign(key, zip, Sha)}")), publicKey: pub)!;
        Assert.EndsWith("/releases/tag/v2.0.0", good.Page); // genau dieses Release, nicht /latest
        Assert.False(good.Unsigned);
        Assert.Equal(Sha, good.Sha256);

        // fehlender Block, fremder Schlüssel, andere Prüfsumme, Signatur eines alten Pakets
        string[] bad =
        [
            Release("v2.0.0", zip, Sha, "Notizen ohne Signatur"),
            Release("v2.0.0", zip, Sha, Block($"{zip} {Sign(other, zip, Sha)}")),
            Release("v2.0.0", zip, Sha.Replace('a', 'c'), Block($"{zip} {Sign(key, zip, Sha)}")),
            Release("v2.0.0", "Gimbo-Bench-v1.9.0.zip", Sha, Block($"Gimbo-Bench-v1.9.0.zip {Sign(key, "Gimbo-Bench-v1.9.0.zip", Sha)}")),
            Release("v2.0.0", zip, Sha, Block($"{zip} kaputt!")),
            // echt signierte Beta unter dem Tag der fertigen Version
            Release("v2.0.0", "Gimbo-Bench-v2.0.0-beta.1.zip", Sha, Block($"Gimbo-Bench-v2.0.0-beta.1.zip {Sign(key, "Gimbo-Bench-v2.0.0-beta.1.zip", Sha)}")),
        ];
        foreach (var json in bad)
        {
            var r = AppUpdate.ParseGitHub(json, publicKey: pub)!;
            Assert.True(r.Unsigned);
            Assert.Null(r.Sha256);
        }

        // der eingebaute Schlüssel lässt sich lesen und lehnt eine fremde Signatur ab, ohne Ausnahme
        Assert.False(AppUpdate.IsSigned(Block($"{zip} {Sign(key, zip, Sha)}"), zip, Sha));
    }

    [Fact]
    public void BetasOnlyWithPrereleaseSwitch()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        string Signed(string tag) { var zip = $"Gimbo-Bench-{tag}.zip"; return Release(tag, zip, Sha, Block($"{zip} {Sign(key, zip, Sha)}")); }
        // eine Beta trägt keine GitHub-Markierung „prerelease“: entscheidend ist der Zusatz im Tag
        var list = "[" + Signed("v2.0.0-beta") + "," + Signed("v1.9.4") + "]";
        Assert.Equal("1.9.4", AppUpdate.Pick(list, includePrerelease: false, pub)!.VersionText);
        Assert.Equal("2.0.0-beta", AppUpdate.Pick(list, includePrerelease: true, pub)!.VersionText);
        // ein neueres ohne Signatur versteckt das signierte nicht
        var unsigned = Release("v1.9.5", "Gimbo-Bench-v1.9.5.zip", Sha, "");
        Assert.Equal("1.9.4", AppUpdate.Pick("[" + unsigned + "," + Signed("v1.9.4") + "]", includePrerelease: false, pub)!.VersionText);
        // ein unbekannter Zusatz ist keine fertige Version
        Assert.Equal(AppUpdate.Alpha, AppUpdate.ParseStage("v2.0.0-test1"));
        Assert.Equal(AppUpdate.Final, AppUpdate.ParseStage("v2.0.0"));
        Assert.Equal(AppUpdate.Rc, AppUpdate.ParseStage("v2.0.0-rc1"));
        Assert.Equal(AppUpdate.Beta, AppUpdate.ParseStage("v2.0.0-beta.2"));
        Assert.Equal(AppUpdate.Alpha, AppUpdate.ParseStage("v2.0.0-1"));
        Assert.Null(AppUpdate.Pick("[" + Signed("v2.0.0-dev") + "]", includePrerelease: false, pub));
    }

    [Fact]
    public async Task UnsignedUpdateIsNotDownloaded()
    {
        var r = new AppRelease(new Version(2, 0, 0), ZipUrl: new Uri("https://github.com/x.zip"), Unsigned: true);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => AppUpdate.PrepareAsync(new HttpClient(), r, Path.Combine(Path.GetTempPath(), "gimbo-sig-test.exe")));
        Assert.Contains(L.T("Signatur", "signature"), ex.Message);
    }

    [Fact]
    public void RollBackOnlyForThisVersionWithTheOldOneThere()
    {
        Assert.True(AppUpdate.ShouldRollBack("1.9.8\r\n", "1.9.8", oldExists: true));
        // Markierung einer anderen Version (danach von Hand ersetzt) oder alte EXE schon weg: nichts zurücknehmen
        Assert.False(AppUpdate.ShouldRollBack("1.9.7", "1.9.8", oldExists: true));
        Assert.False(AppUpdate.ShouldRollBack("1.9.8", "1.9.8", oldExists: false));
        Assert.False(AppUpdate.ShouldRollBack(null, "1.9.8", oldExists: true));
    }
}
