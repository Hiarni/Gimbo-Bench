using System.Collections.ObjectModel;
using System.Windows.Media;
using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Abschnitt im Frametime-Verlauf: eine Welt der Weltenreise.</summary>
public sealed record TourSegment(int Start, int End, Brush Color, string Label);

/// <summary>Bildzeiten für <see cref="Controls.TourChart"/>: alle Frames, Abschnitte je Welt, markierte Ruckler.</summary>
public sealed class TourChartData
{
    public required double[] Ms { get; init; }
    public List<TourSegment> Segments { get; init; } = [];
    public List<int> Spikes { get; init; } = [];

    /// <summary>Der ganze Lauf: Zeit, Zone und Szene je Bild für die Detailkarte unter der Maus (fehlt im Beispiel ohne Bericht).</summary>
    public TourReport? Report { get; init; }

    /// <summary>Erstes Bild dieser Reihe in <see cref="TourReport.All"/> (bei einer einzelnen Zone deren Beginn).</summary>
    public int Offset { get; init; }
}

/// <summary>Auffällige Stelle: wann, wo (Szene) und was passiert ist.</summary>
public sealed class TourMoment
{
    public string Time { get; init; } = "";
    public string Scene { get; init; } = "";
    public string Value { get; init; } = "";
    public string Note { get; init; } = "";

    /// <summary>Erklärung beim Darüberfahren.</summary>
    public string Tip { get; init; } = "";

    /// <summary>Ruckler (rot) statt einfacher Tiefpunkt (gelb).</summary>
    public bool Stutter { get; init; }
}

/// <summary>Eine Welt der Weltenreise mit allen Kennzahlen und den auffälligen Stellen.</summary>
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

/// <summary>Ergebnis eines ganzen Durchlaufs: Gesamtwert, Kennzahlen über alle Welten, Verlauf und jede Welt einzeln.</summary>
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

/// <summary>Rechnet aus den Bildzeiten aller Welten das Ergebnis der Weltenreise.</summary>
public static class TourMath
{
    /// <summary>Ruckler: ein Frame, der mehr als 2,5-mal so lang dauert wie der Median seiner Welt und über 20 ms liegt.</summary>
    public static List<int> Stutters(double[] ms) => TourReport.StutterIndices(ms);

    private static double Percentile(double[] ms, double p) => WorldRunResult.PercentileMs(ms, p);

    /// <summary>Tiefstwert wie bei den einzelnen Welten: Schnitt der langsamsten Bilder (1 % bzw. 0,1 %), als Bilder/s.</summary>
    private static double Low(double[] ms, double share) => WorldRunResult.LowFps(ms, share);

    private static string Fps(double v) => v <= 0 ? "–" : Fmt.N0(v);

    private static string Hex(Brush b)
    {
        var c = Controls.Paint.ColorOf(b);
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    private static string Clock(double seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

    public static TourResult Build(IReadOnlyList<TourInput> inputs, string settings, DateTime when, bool example, string system = "", string version = "")
    {
        double geo = inputs.Any(x => x.Score > 0) ? Math.Exp(inputs.Where(x => x.Score > 0).Average(x => Math.Log(x.Score))) : 0;
        var report = new TourReport([.. inputs.Select(x => new TourZone(x.World.Name, Hex(x.World.Accent), x.Score, x.Ms, x.Scenes))], settings, when, geo, system, version);
        var parts = new List<TourPart>();
        var all = new List<double>();
        var segments = new List<TourSegment>();
        var spikes = new List<int>();
        foreach (var (inp, idx) in inputs.Select((x, i) => (x, i)))
        {
            var ms = inp.Ms;
            double seconds = ms.Sum() / 1000;
            double avg = WorldRunResult.AvgFpsOf(ms);
            double p99 = Percentile(ms, 0.99);
            var st = Stutters(ms);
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

            // tiefste Stellen: Fenster von 2 Sekunden mit der niedrigsten Bildrate, nicht überlappend
            var moments = new List<TourMoment>();
            var windows = new List<(double Start, double Fps)>();
            for (int a = 0, b = 0, w = 0; w + 2 <= seconds; w++)
            {
                while (a < t.Length && t[a] < w) a++;
                while (b < t.Length && t[b] < w + 2) b++;
                if (b < t.Length && b > a) windows.Add((w, (b - a) / 2.0));
            }
            foreach (var w in windows.OrderBy(x => x.Fps))
            {
                if (moments.Any(m => Math.Abs(double.Parse(m.Note.Split('|')[0]) - w.Start) < 6)) continue;
                double drop = avg > 0 ? (1 - w.Fps / avg) * 100 : 0;
                moments.Add(new TourMoment
                {
                    Time = Clock(w.Start),
                    Scene = SceneAt(w.Start + 1),
                    Value = $"{Fmt.N0(w.Fps)} FPS",
                    Note = $"{w.Start}|" + L.T($"Einbruch · −{Fmt.N0(drop)} %", $"Dip · −{Fmt.N0(drop)} %"),
                    Tip = L.T($"Die 2 Sekunden mit der niedrigsten Bildrate in dieser Welt: {Fmt.N0(drop)} % unter ihrem Schnitt.", $"The 2 seconds with the lowest frame rate in this world: {Fmt.N0(drop)} % below its average."),
                });
                if (moments.Count == 2) break;
            }
            foreach (var m in moments.ToList())
            {
                int cut = m.Note.IndexOf('|');
                moments[moments.IndexOf(m)] = new TourMoment { Time = m.Time, Scene = m.Scene, Value = m.Value, Note = m.Note[(cut + 1)..], Tip = m.Tip };
            }
            // größte Ruckler
            foreach (var i in st.OrderByDescending(i => ms[i]).Take(2).OrderBy(i => i))
                moments.Add(new TourMoment
                {
                    Time = Clock(t[i]),
                    Scene = SceneAt(t[i]),
                    Value = $"{Fmt.N0(ms[i])} ms",
                    Note = L.T("Ruckler", "Stutter"),
                    Tip = L.T($"Ein einzelnes Bild brauchte {Fmt.N0(ms[i])} ms, sonst sind es hier etwa {Fmt.N0(1000 / avg)} ms. So etwas spürt man als kurzes Hängen.", $"A single frame took {Fmt.N0(ms[i])} ms, usually it is about {Fmt.N0(1000 / avg)} ms here. You feel this as a short hitch."),
                    Stutter = true,
                });
            moments = moments.OrderBy(m => m.Time.PadLeft(5, '0'), StringComparer.Ordinal).ToList();

            int offset = all.Count;
            var seg = new TourSegment(all.Count, all.Count + ms.Length, inp.World.Accent, inp.World.Name);
            segments.Add(seg);
            spikes.AddRange(st.Select(i => i + all.Count));
            all.AddRange(ms);

            parts.Add(new TourPart
            {
                Number = (idx + 1).ToString("00"),
                Name = inp.World.Name,
                Color = inp.World.Accent,
                Art = inp.World.Art,
                Symbol = inp.World.Symbol,
                Scenes = string.Join(" · ", inp.Scenes.Select(s => s.Name)),
                Score = score,
                AvgText = Fps(avg),
                Low1Text = Fps(Low(ms, 0.01)),
                Low01Text = Fps(Low(ms, 0.001)),
                P99Text = $"{Fmt.N1(p99)} ms",
                StutterText = Fmt.N0(st.Count),
                DurationText = Clock(seconds),
                Chart = new TourChartData { Ms = ms, Segments = [new TourSegment(0, ms.Length, inp.World.Accent, inp.World.Name)], Spikes = st, Report = report, Offset = offset },
                Moments = moments,
            });
        }

        var arr = all.ToArray();
        double total = arr.Sum() / 1000;
        return new TourResult
        {
            Total = report.Total,
            AvgText = Fps(WorldRunResult.AvgFpsOf(arr)),
            Low1Text = Fps(Low(arr, 0.01)),
            Low01Text = Fps(Low(arr, 0.001)),
            StutterText = Fmt.N0(spikes.Count),
            DurationText = Clock(total),
            SettingsText = settings,
            WhenText = when.ToString(L.T("dd.MM.yyyy · HH:mm", "dd MMM yyyy · HH:mm"), L.Culture),
            IsExample = example,
            Chart = new TourChartData { Ms = arr, Segments = segments, Spikes = spikes, Report = report },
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
    public WorldCard? TourWorld => Worlds.FirstOrDefault(w => w.Info.Chapters.Count > 0 && w.Installed);

    public bool HasTourWorld => TourWorld != null;

    /// <summary>Zweiter Satz im Ausblick: was „Grafik testen“ gerade misst.</summary>
    public string TourOutlook => HasTourWorld
        ? L.T("„Grafik testen“ misst die Weltenreise und danach die reine Rechenleistung deiner Karte.", "“Test graphics” runs the world tour and then measures the raw compute power of your card.")
        : L.T("Bis die Welten fertig sind, misst „Grafik testen“ die reine Rechenleistung deiner Karte, siehe unten.", "Until the worlds are ready, “Test graphics” measures the raw compute power of your card, see below.");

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
        OnPropertyChanged(nameof(TourWorld));
        OnPropertyChanged(nameof(HasTourWorld));
        OnPropertyChanged(nameof(TourOutlook));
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
        if (TourWorld is not { } tour) return null;
        foreach (var run in Store.Own.Where(r => r.TestVersion == Scoring.TestVersion).OrderByDescending(r => r.When))
        {
            var main = run.Tests.FirstOrDefault(t => t.Id == tour.Info.TestId);
            if (main is null) continue;
            if (main.Error is not null) return null; // der letzte Versuch scheiterte: kein älteres Ergebnis als aktuell zeigen
            var inputs = new List<TourInput>();
            foreach (var c in TourChapters)
            {
                var t = run.Tests.FirstOrDefault(x => x.Id == WorldRunner.PartId(tour.Info, c.Info));
                if (t?.Series is not { Count: > 0 } ms) return null;
                // gespeicherte Punkte (eigene Einstellung: 0), nicht aus der gekürzten Reihe neu gerechnet
                inputs.Add(new TourInput(c, t.Score, [.. ms], [.. c.Info.Scenes.Select(x => (x.T, L.T(x.De, x.En)))]));
            }
            string settings = main.Score > 0
                ? L.T("Referenzeinstellung · 2560 × 1440 · Ultra · nativ · Raytracing an", "Reference settings · 2560 × 1440 · Ultra · native · ray tracing on")
                : L.T("Eigene Einstellung · ohne Punkte", "Custom settings · no points");
            string system = string.Join(" · ", new[] { run.Gpu, run.Cpu, run.Ram, run.Os }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return TourMath.Build(inputs, settings, run.When, false, system, run.AppVersion);
        }
        return null;
    }
}
