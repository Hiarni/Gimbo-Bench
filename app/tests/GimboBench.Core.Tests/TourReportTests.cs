using GimboBench.Core.Bench.Worlds;

namespace GimboBench.Core.Tests;

public class TourReportTests
{
    // Zone A: 100 Bilder à 10 ms, Bild 50 mit 40 ms (Ruckler); Zone B: 100 Bilder à 20 ms, ohne Ruckler
    private static TourReport Sample(string nameA = "Bergwald")
    {
        var a = Enumerable.Repeat(10.0, 100).ToArray();
        a[50] = 40;
        var b = Enumerable.Repeat(20.0, 100).ToArray();
        return new TourReport([new TourZone(nameA, "#22C55E", 12000, a, [(0, "Bach"), (0.5, "Lichtung")]), new TourZone("Küste", "#38BDF8", 9000, b, [])], "Referenz", new DateTime(2026, 12, 16, 20, 0, 0), 10392);
    }

    [Fact]
    public void StatsScenesAndStuttersFollowTheZones()
    {
        var r = Sample();
        Assert.Equal(200, r.Stats(-1).Frames);
        Assert.Equal(1, r.Stats(-1).Stutters);
        Assert.Equal(0, r.Stats(1).Stutters);
        Assert.Equal(1, r.ZoneOf(150));
        Assert.Equal(0, r.ZoneTime(100), 6);
        Assert.Equal(1.0 + 0.03, r.Time[100], 6); // 99 × 10 ms + 40 ms

        var s = Assert.Single(r.Stutters());
        Assert.Equal((50, 0, "Lichtung"), (s.Frame, s.Zone, s.Scene));
        Assert.Equal(4, s.Factor, 6);
        Assert.Empty(r.Stutters(1));

        var scenes = r.Scenes(0);
        Assert.Equal(["Bach", "Lichtung"], scenes.Select(x => x.Scene));
        Assert.Equal([50, 50], scenes.Select(x => x.Stats.Frames));
        Assert.Equal(1, scenes[1].Stats.Stutters);
        Assert.Single(r.Scenes(1)); // Zone ohne Szenen: eine Zeile für die ganze Zone
        Assert.Equal(200, r.Histogram(-1, 2, 30).Sum());
        Assert.Equal(1, r.Histogram(0, 2, 10)[9]); // 40 ms landet im letzten Fach
    }

    [Fact]
    public void ScenesUseTimeFromZoneStartAndAnyOrder()
    {
        // Zone B: Szene S2 ab genau 0,3 s, Bild 30 beginnt dort; Szenen absichtlich unsortiert
        var a = Enumerable.Repeat(7.3, 41).ToArray();
        var b = Enumerable.Repeat(10.0, 60).ToArray();
        var r = new TourReport([new TourZone("A", "#FFFFFF", 0, a, []), new TourZone("B", "#FFFFFF", 0, b, [(0.3, "S2"), (0, "S1")])], "x", DateTime.Now, 0);
        Assert.Equal("S1", r.SceneOf(41));
        Assert.Equal("S2", r.SceneOf(41 + 30));
        Assert.Equal([30, 30], r.Scenes(1).Select(s => s.Stats.Frames));
    }

    [Fact]
    public void CsvFollowsWindowsRegionNotAppLanguage()
    {
        var de = Sample().ToCsv(System.Globalization.CultureInfo.GetCultureInfo("de-AT")).Split(Environment.NewLine)[1];
        var us = Sample().ToCsv(System.Globalization.CultureInfo.GetCultureInfo("en-US")).Split(Environment.NewLine)[1];
        Assert.Equal("1;0,000;Bergwald;0,000;Bach;10,000;100,0;0", de);
        Assert.Equal("1,0.000,Bergwald,0.000,Bach,10.000,100.0,0", us);
    }

    [Fact]
    public void CsvHasOneRowPerFrameAndMarksStutters()
    {
        var lines = Sample().ToCsv().TrimEnd().Split(Environment.NewLine);
        char sep = lines[0].Contains(';') ? ';' : ',';
        Assert.Equal(201, lines.Length);
        Assert.All(lines, l => Assert.Equal(8, l.Split(sep).Length));
        Assert.EndsWith(sep + "1", lines[51]);
        Assert.Equal(1, lines.Count(l => l.EndsWith(sep + "1")));
        Assert.Contains("Küste", lines[^1]);
    }

    [Fact]
    public void HtmlEscapesNamesAndSurvivesEmptyZones()
    {
        var html = Sample("<b>x</b>\"").ToHtml();
        Assert.DoesNotContain("<b>x</b>", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);

        var gap = new TourReport([new TourZone("A", "#FFFFFF", 0, [10, 10, 10], []), new TourZone("B", "#FFFFFF", 0, [], []), new TourZone("C", "#FFFFFF", 0, [10, 10, 10, 10], [])], "x", DateTime.Now, 0);
        Assert.Contains("</html>", gap.ToHtml()); // leere Zone mitten in der Reise
        Assert.Equal(2, gap.ZoneOf(3));

        var empty = new TourReport([new TourZone("Leer", "#FFFFFF", 0, [], [])], "x", DateTime.Now, 0);
        Assert.Contains("</html>", empty.ToHtml());
        Assert.Single(empty.ToCsv().TrimEnd().Split(Environment.NewLine));
        Assert.Equal(0, empty.Stats(-1).Frames);
        Assert.Empty(empty.Stutters());
    }

    [Fact]
    public void DipsCheckTheEndOfTheZoneAndOnlyRealDrops()
    {
        // 60,7 s: bis 58,7 s 100 Bilder/s, danach 2 s mit 20 Bildern/s; Fenster nur ab ganzen Sekunden sähen den Einbruch kaum
        var ms = Enumerable.Repeat(10.0, 5870).Concat(Enumerable.Repeat(50.0, 40)).ToArray();
        double seconds = ms.Sum() / 1000, avg = ms.Length / seconds;
        var dips = GimboBench.Core.Bench.Worlds.TourReport.Dips(ms, seconds, avg);
        Assert.Equal(58.7, dips[0].Start, 1);
        Assert.Equal(20, dips[0].Fps, 0);
        Assert.True(dips[0].Drop > 70);
        // gleichmäßig: kein Einbruch, also auch kein „−-1 %“
        Assert.Empty(GimboBench.Core.Bench.Worlds.TourReport.Dips(Enumerable.Repeat(10.0, 3000).ToArray(), 30, 100));
    }

    [Fact]
    public void HistogramBinsFollowTheFrameRate()
    {
        // 12 Bilder/s (P99 um 90 ms) und 250 Bilder/s (P99 um 5 ms): beide über die Fächer verteilt, nicht in einem einzigen
        Assert.Equal(4.5, GimboBench.Core.Bench.Worlds.TourReport.BinFor(90, 30));
        Assert.Equal(0.25, GimboBench.Core.Bench.Worlds.TourReport.BinFor(5, 30));
    }
}
