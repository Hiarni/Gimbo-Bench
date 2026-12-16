using GimboBench.Core.Util;

namespace GimboBench.Core.Tests;

public class ChangelogTests
{
    [Fact]
    public void ParsesVersionsPointsAndFixes()
    {
        const string md = """
            # Änderungen
            - kein Punkt, steht vor der ersten Version
            ## 2.0.0

            - **Neu:** Weltenreise mit [Bericht](docs/x.md)
            - `Export` als HTML

            | Bereich | Was jetzt besser ist |
            |---|---|
            | <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Werte auch ohne Helfer |

            ## 1.9.1

            - Signierte Updates
            """;
        var e = Changelog.Parse(md.Replace("\n", "\r\n"));
        Assert.Equal(["2.0.0", "1.9.1"], e.Select(x => x.Version));
        Assert.Equal(["Neu: Weltenreise mit Bericht", "Export als HTML"], e[0].Points);
        Assert.Equal(new ChangelogFix("Sensoren", "Werte auch ohne Helfer"), Assert.Single(e[0].Fixes));
        Assert.Empty(e[1].Fixes);
    }

    [Fact]
    public void ReleasePointsTakeOnlyTheLanguageSection()
    {
        const string body = """
            ### <img alt="DE"> Deutsch

            * Signierte Updates
            **Setup** (empfohlen): …

            ### <img alt="GB"> English

            * Signed updates

            | Datei / File | SHA-256 |
            <!-- gimbo-signature
            Gimbo-Bench-v1.9.1.zip abc=
            -->
            """;
        Assert.Equal(["Signierte Updates"], Changelog.ReleasePoints(body, german: true));
        Assert.Equal(["Signed updates"], Changelog.ReleasePoints(body, german: false));
        Assert.Empty(Changelog.ReleasePoints(null, true));
    }
}
