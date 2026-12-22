using System.Collections.ObjectModel;
using System.Windows.Media;
using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Worlds;
using static GimboBench.Core.Bench.Worlds.TourReport;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

public sealed record TourSegment(int Start, int End, Brush Color, string Label);

public sealed class TourChartData
{
    public required double[] Ms { get; init; }
    public List<TourSegment> Segments { get; init; } = [];
    public List<int> Spikes { get; init; } = [];

    /// <summary>Der ganze Lauf: Zeit, Zone und Szene je Bild für die Detailkarte unter der Maus (fehlt im Beispiel ohne Bericht).</summary>
    public TourReport? Report { get; init; }

    /// <summary>Erstes Bild dieser Reihe in <see cref="TourReport.All"/> (bei einer einzelnen Zone deren Beginn).</summary>
    public int Offset { get; init; }

    /// <summary>Alle Zonen hintereinander, je Zone ihre Farbe und ihre Ruckler (Übersicht und Bericht).</summary>
    public static TourChartData Whole(TourReport r, IReadOnlyList<Brush> brushes) => new()
    {
        Ms = r.All,
        Segments = [.. r.Zones.Select((z, i) => new TourSegment(r.ZoneStart[i], r.ZoneStart[i + 1], brushes[i], z.Name))],
        Spikes = [.. r.Zones.SelectMany((z, i) => TourReport.StutterIndices(z.Ms).Select(k => k + r.ZoneStart[i]))],
        Report = r,
    };
}

/// <summary>Auffällige Stelle: wann, wo (Szene) und was passiert ist.</summary>
public sealed class TourMoment
{
    public string Time { get; init; } = "";
    public string Scene { get; init; } = "";
    public string Value { get; init; } = "";
    public string Note { get; init; } = "";

    public string Tip { get; init; } = "";

    /// <summary>Ruckler (rot) statt einfacher Tiefpunkt (gelb).</summary>
    public bool Stutter { get; init; }
}

public sealed class TourPart
{
    public string Number { get; init; } = "";
    public string Name { get; init; } = "";
    public Brush Color { get; init; } = Brushes.SteelBlue;
    public Brush Art { get; init; } = Brushes.Transparent;
    public Wpf.Ui.Controls.SymbolRegular Symbol { get; init; }
    public string Scenes { get; init; } = "";
    public double Score { get; init; }
    public string ScoreText => Fmt.Score(Score);
    public string AvgText { get; init; } = "";
    public string Low1Text { get; init; } = "";
    public string Low01Text { get; init; } = "";
    public string P99Text { get; init; } = "";
    public string StutterText { get; init; } = "";
    public string DurationText { get; init; } = "";
    public TourChartData Chart { get; init; } = new() { Ms = [] };
    public List<TourMoment> Moments { get; init; } = [];
}

public sealed class TourResult
{
    public double Total { get; init; }
    public string TotalText => Fmt.Score(Total);
    public string AvgText { get; init; } = "";
    public string Low1Text { get; init; } = "";
    public string Low01Text { get; init; } = "";
    public string StutterText { get; init; } = "";
    public string DurationText { get; init; } = "";
    public string SettingsText { get; init; } = "";
    public string WhenText { get; init; } = "";
    public bool IsExample { get; init; }
    public TourChartData Chart { get; init; } = new() { Ms = [] };
    public List<TourPart> Parts { get; init; } = [];

    /// <summary>Alles für den genauen Bericht und den Export.</summary>
    public TourReport? Report { get; init; }
}

/// <summary>Eingabe je Welt: Punkte (0 = ohne Punkte), Bildzeiten in ms und die Szenen mit ihrer Startzeit in Sekunden.</summary>
public sealed record TourInput(WorldCard World, double Score, double[] Ms, (double Start, string Name)[] Scenes);

public static class TourMath
{

    private static string Hex(Brush b)
    {
        var c = Controls.Paint.ColorOf(b);
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    public static TourResult Build(IReadOnlyList<TourInput> inputs, string settings, DateTime when, bool example, string system = "", string version = "")
    {
        double geo = Scoring.GeoMean(inputs.Select(x => x.Score));
        var report = new TourReport([.. inputs.Select(x => new TourZone(x.World.Name, Hex(x.World.Accent), x.Score, x.Ms, x.Scenes))], settings, when, geo, system, version);
        var parts = new List<TourPart>();
        foreach (var (inp, idx) in inputs.Select((x, i) => (x, i)))
        {
            var ms = inp.Ms;
            // Kennzahlen nur aus dem Bericht: so zeigen Übersicht, Bericht und Export immer dieselben Werte
            var stats = report.Stats(idx);
            double seconds = stats.Seconds;
            double avg = stats.AvgFps;
            var st = TourReport.StutterIndices(ms);
            double score = inp.Score;

            // Zeitstempel je Frame für „wann“ und „wo“
            var t = new double[ms.Length];
            double acc = 0;
            for (int i = 0; i < ms.Length; i++)
            {
                t[i] = acc / 1000;
                acc += ms[i];
            }
            string SceneAt(double sec) => TourReport.SceneAt(inp.Scenes, sec);

            var moments = new List<TourMoment>();
            foreach (var w in TourReport.Dips(ms, seconds, avg))
            {
                double drop = w.Drop;
                moments.Add(new TourMoment
                {
                    Time = TourReport.Clock(w.Start),
                    Scene = SceneAt(w.Start + 1),
                    Value = $"{Fmt.N0(w.Fps)} FPS",
                    Note = L.T($"Einbruch · −{Fmt.N0(drop)} %", $"Dip · −{Fmt.N0(drop)} %"),
                    Tip = L.T($"Die 2 Sekunden mit der niedrigsten Bildrate in dieser Welt: {Fmt.N0(drop)} % unter ihrem Schnitt.", $"The 2 seconds with the lowest frame rate in this world: {Fmt.N0(drop)} % below its average."),
                });
            }
            foreach (var i in st.OrderByDescending(i => ms[i]).Take(2).OrderBy(i => i))
                moments.Add(new TourMoment
                {
                    Time = TourReport.Clock(t[i]),
                    Scene = SceneAt(t[i]),
                    Value = $"{Fmt.N0(ms[i])} ms",
                    Note = L.T("Ruckler", "Stutter"),
                    Tip = L.T($"Ein einzelnes Bild brauchte {Fmt.N0(ms[i])} ms, sonst sind es hier etwa {Fmt.N0(report.Median[idx])} ms. So etwas spürt man als kurzes Hängen.", $"A single frame took {Fmt.N0(ms[i])} ms, usually it is about {Fmt.N0(report.Median[idx])} ms here. You feel this as a short hitch."),
                    Stutter = true,
                });
            moments = moments.OrderBy(m => m.Time.PadLeft(5, '0'), StringComparer.Ordinal).ToList();

            int offset = report.ZoneStart[idx];

            parts.Add(new TourPart
            {
                Number = inp.World.Number,
                Name = inp.World.Name,
                Color = inp.World.Accent,
                Art = inp.World.Art,
                Symbol = inp.World.Symbol,
                Scenes = string.Join(" · ", inp.Scenes.Select(s => s.Name)),
                Score = score,
                AvgText = Fps(avg),
                Low1Text = Fps(stats.Low1Fps),
                Low01Text = Fps(stats.Low01Fps),
                P99Text = $"{Fmt.N1(stats.P99Ms)} ms",
                StutterText = Fmt.N0(stats.Stutters),
                DurationText = TourReport.Clock(seconds),
                Chart = new TourChartData { Ms = ms, Segments = [new TourSegment(0, ms.Length, inp.World.Accent, inp.World.Name)], Spikes = st, Report = report, Offset = offset },
                Moments = moments,
            });
        }

        var whole = report.Stats(-1);
        return new TourResult
        {
            Total = report.Total,
            AvgText = Fps(whole.AvgFps),
            Low1Text = Fps(whole.Low1Fps),
            Low01Text = Fps(whole.Low01Fps),
            StutterText = Fmt.N0(whole.Stutters),
            DurationText = TourReport.Clock(whole.Seconds),
            SettingsText = settings,
            WhenText = Fmt.DayTime(when),
            IsExample = example,
            Chart = TourChartData.Whole(report, [.. inputs.Select(x => x.World.Accent)]),
            Parts = parts,
            Report = report,
        };
    }
}

public partial class MainViewModel
{
    /// <summary>Die Zonen der Weltenreise in ihrer Reihenfolge (für das Banner): aus der installierten Reise, sonst die geplanten.</summary>
    public ObservableCollection<WorldCard> TourChapters { get; } = new(WorldCard.PlannedWorlds().Select((w, i) => new WorldCard(w) { Number = (i + 1).ToString("00") }));

    /// <summary>Die installierte Weltenreise (eine Welt mit Kapiteln), sonst null.</summary>
    public WorldCard? TourWorld => Worlds.FirstOrDefault(w => w.Info.Chapters.Count > 0 && w.Info.Installed);

    public bool HasTourWorld => TourWorld != null;

    /// <summary>Überschrift im Banner nach der Zahl der Zonen, etwa „Ein Lauf. Sechs Welten.“</summary>
    public string TourHeadline
    {
        get
        {
            int n = TourChapters.Count;
            string[] de = ["Null", "Eine", "Zwei", "Drei", "Vier", "Fünf", "Sechs", "Sieben", "Acht", "Neun", "Zehn"], en = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];
            return n < de.Length ? L.T($"Ein Lauf. {de[n]} Welt{(n == 1 ? "" : "en")}.", $"One run. {en[n]} world{(n == 1 ? "" : "s")}.") : L.T($"Ein Lauf. {n} Welten.", $"One run. {n} worlds.");
        }
    }

    /// <summary>Gesamtdauer der Weltenreise, etwa „≈ 5 min“.</summary>
    public string TourDuration => $"≈ {Math.Round(TourChapters.Sum(c => c.Info.Seconds) / 60.0)} min";

    /// <summary>Ergebnis der Weltenreise: der letzte eigene Lauf, in der Vorführung ein Beispiel.</summary>
    public TourResult? Tour { get; private set; }

    public bool HasTour => Tour != null;

    private void LoadTourChapters()
    {
        TourChapters.Clear();
        var chapters = TourWorld?.Info.Chapters ?? [.. WorldCard.PlannedWorlds()];
        foreach (var (w, i) in chapters.Select((w, i) => (w, i)))
            TourChapters.Add(new WorldCard(w) { Number = (i + 1).ToString("00") });
        LoadWorldToggles();
        OnPropertyChanged(nameof(TourWorld));
        OnPropertyChanged(nameof(HasTourWorld));
        OnPropertyChanged(nameof(ShowCustomHint));
        OnPropertyChanged(nameof(IsReferencePreset));
        OnPropertyChanged(nameof(PresetHint));
        OnPropertyChanged(nameof(TourDuration));
        OnPropertyChanged(nameof(TourHeadline));
    }

    public void LoadTour()
    {
        Tour = Demo ? DemoData.Tour(TourChapters) : LastTour();
        OnPropertyChanged(nameof(Tour));
        OnPropertyChanged(nameof(HasTour));
    }

    /// <summary>Der letzte vollständige Lauf der Weltenreise mit der aktuellen Testversion (Bildzeiten je Zone stehen in den Kapitel-Tests).</summary>
    private TourResult? LastTour()
    {
        // auch ohne installierte Welt (entfernt, um Platz zu schaffen): die Ergebnisse stehen im Verlauf, nur die Kennungen kommen aus dem Paket
        var tour = TourWorld?.Info ?? new WorldInfo { Id = WorldInstaller.Wildwerk.Id, Version = WorldInstaller.Wildwerk.Version };
        foreach (var run in Store.Own.Where(r => r.TestVersion == Scoring.TestVersion).OrderByDescending(r => r.When))
        {
            var main = run.Tests.FirstOrDefault(t => t.Id == tour.TestId);
            if (main is null) continue;
            if (main.Error is not null) return null; // der letzte Versuch scheiterte: kein älteres Ergebnis als aktuell zeigen
            var inputs = new List<TourInput>();
            foreach (var c in TourChapters)
            {
                var t = run.Tests.FirstOrDefault(x => x.Id == WorldRunner.PartId(tour, c.Info));
                if (t?.Series is not { Count: > 0 } ms) continue; // Einzeltest mit abgewählten Zonen
                // gespeicherte Punkte (eigene Einstellung: 0), nicht aus der gekürzten Reihe neu gerechnet
                inputs.Add(new TourInput(c, t.Score, [.. ms], [.. c.Info.Scenes.Select(x => (x.T, L.T(x.De, x.En)))]));
            }
            if (inputs.Count == 0) return null;
            string settings = main.Score > 0
                ? L.T("Referenzeinstellung · 2560 × 1440 · Ultra · nativ · Raytracing an", "Reference settings · 2560 × 1440 · Ultra · native · ray tracing on")
                // ohne Punkte heißt nur: nicht in der Referenz gerechnet; das kann auch Vollbild auf einem kleineren Bildschirm sein, keine eigene Einstellung
                : L.T("Ohne Punkte · nicht in der Referenzeinstellung gerechnet", "No points · not rendered at reference settings");
            string system = string.Join(" · ", new[] { run.Gpu, run.Cpu, run.Ram, run.Os }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return TourMath.Build(inputs, settings, run.When, false, system, run.AppVersion);
        }
        return null;
    }
}
