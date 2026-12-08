using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using GimboBench.Core.Bench;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

public enum RowState
{
    Waiting,
    Running,
    Done,
    Failed,
}

/// <summary>Eine Zeile in einer Testliste: Name, Messwert, Punkte, Balken.</summary>
public sealed partial class TestRow : ObservableObject
{
    public TestRow(string id, string name, string unit, Brush color)
    {
        Id = id;
        Name = name;
        Unit = unit;
        Color = color;
    }

    public string Id { get; }
    public string Name { get; }
    public string Unit { get; }
    public Brush Color { get; }

    [ObservableProperty] private string _detail = "";
    /// <summary>Alle Messwerte des letzten Laufs für den Hinweis (auch Threads und Befehlssatz).</summary>
    [ObservableProperty] private string _detailHelp = "";
    [ObservableProperty] private double _value;
    [ObservableProperty] private double _score;
    [ObservableProperty] private RowState _state;
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private double _previous;

    /// <summary>Für den Hinweis über der Zeile: was der Test misst, was die Einheit heißt, wie die Punkte entstehen.</summary>
    public string About => TestInfo.About(Id);
    public string UnitHelp => TestInfo.Unit(Unit);
    public string PointsHelp => TestInfo.Points(Id, Unit);

    public string ValueText => Value > 0 ? Fmt.Sig(Value) : "–";
    public string ScoreText => Fmt.Score(Score);
    public double Fraction => Math.Clamp(Score / (Scoring.Base * 2), 0, 1);
    public bool HasValue => Value > 0;
    public bool IsRunning => State == RowState.Running;
    public bool HasError => Error.Length > 0;

    /// <summary>Veränderung zum letzten Lauf in Prozent (z. B. „+4 %“).</summary>
    public string Delta
    {
        get
        {
            if (Previous <= 0 || Score <= 0) return "";
            var d = (Score / Previous - 1) * 100;
            if (Math.Abs(d) < 0.5) return "±0 %";
            return (d > 0 ? "+" : "−") + Math.Abs(d).ToString("0", L.Culture) + " %";
        }
    }

    public bool DeltaUp => Previous > 0 && Score > Previous;

    partial void OnValueChanged(double value)
    {
        OnPropertyChanged(nameof(ValueText));
        OnPropertyChanged(nameof(HasValue));
    }

    partial void OnScoreChanged(double value)
    {
        OnPropertyChanged(nameof(ScoreText));
        OnPropertyChanged(nameof(Fraction));
        OnPropertyChanged(nameof(Delta));
        OnPropertyChanged(nameof(DeltaUp));
    }

    partial void OnPreviousChanged(double value)
    {
        OnPropertyChanged(nameof(Delta));
        OnPropertyChanged(nameof(DeltaUp));
    }

    partial void OnStateChanged(RowState value) => OnPropertyChanged(nameof(IsRunning));

    partial void OnErrorChanged(string value) => OnPropertyChanged(nameof(HasError));

    public void Apply(TestResult r)
    {
        Value = r.Metrics.FirstOrDefault()?.Value ?? 0;
        Score = r.Score;
        Error = r.Error ?? "";
        State = r.Error is null ? RowState.Done : RowState.Failed;
        Detail = string.Join(" · ", r.Metrics.Skip(1).Where(m => m.Key is not "threads" and not "simd").Select(m => m.Name + " " + m.Text));
        DetailHelp = r.Metrics.Count > 1 ? string.Join(Environment.NewLine, r.Metrics.Select(m => m.Name + ": " + m.Text)) : "";
    }

    public void Reset()
    {
        Value = 0;
        Score = 0;
        Error = "";
        Detail = "";
        DetailHelp = "";
        State = RowState.Waiting;
    }
}

/// <summary>Eine Kategorie auf der Übersicht (CPU, Grafik, Speicher, Laufwerk).</summary>
public sealed partial class CategoryCard : ObservableObject
{
    public CategoryCard(BenchCategory cat, string name, string icon, Brush color)
    {
        Category = cat;
        Name = name;
        Icon = icon;
        Color = color;
    }

    public BenchCategory Category { get; }
    public string Name { get; }
    public string Icon { get; }
    public Brush Color { get; }

    [ObservableProperty] private double _score;
    [ObservableProperty] private string _hardware = "";
    [ObservableProperty] private string _when = "";
    [ObservableProperty] private double _previous;

    public string ScoreText => Fmt.Score(Score);
    public double Fraction => Math.Clamp(Score / (Scoring.Base * 2), 0, 1);

    public string HelpTitle => L.T("Punkte: ", "Points: ") + Name;

    public string Help => L.T(
        $"Geometrisches Mittel aller Tests dieser Kategorie aus dem letzten Lauf. 10 000 Punkte = so schnell wie der Bezugs-PC. Zählt {Scoring.Weight(Category) * 100:0} % im Gesamtwert.",
        $"Geometric mean of all tests in this category from the latest run. 10,000 points = as fast as the reference PC. Counts {Scoring.Weight(Category) * 100:0} % in the total.");

    public string Percent => Score > 0 ? L.T($"{Score / Scoring.Base * 100:0} % des Bezugs-PCs", $"{Score / Scoring.Base * 100:0} % of the reference PC") : L.T("noch nicht gemessen", "not measured yet");

    partial void OnScoreChanged(double value)
    {
        OnPropertyChanged(nameof(ScoreText));
        OnPropertyChanged(nameof(Fraction));
        OnPropertyChanged(nameof(Percent));
    }
}

/// <summary>Ein Eintrag im Ergebnisverlauf.</summary>
public sealed class RunItem
{
    public RunItem(BenchRun run)
    {
        Run = run;
    }

    public BenchRun Run { get; }
    public string When => Run.When.ToString(L.T("dd.MM.yyyy · HH:mm", "dd MMM yyyy · HH:mm"), L.Culture);
    public string Kind => Run.Kind;
    public bool IsImported => Run.Imported;

    /// <summary>Zweite Zeile in der Liste: Datum, bei eingelesenen Ergebnissen der Prozessor des anderen PCs.</summary>
    public string Sub => Run.Imported ? $"{When} · {Short(Run.Cpu)}" : When;

    /// <summary>Für die Vergleichsauswahl: Art, Datum, Wert und bei fremden Ergebnissen die Hardware.</summary>
    public string Label => Run.Kind == "ref"
        ? L.T("Bezugs-PC · 10 000 Punkte je Test · Ryzen 7 5700X / RTX 4070 SUPER", "Reference PC · 10,000 points per test · Ryzen 7 5700X / RTX 4070 SUPER")
        : $"{KindName} · {When} · {Total}" + (Run.Imported ? $" · {Short(Run.Cpu)} / {Short(Run.Gpu)}" : "");

    private static string Short(string s) => s.Replace("(R)", "").Replace("(TM)", "").Replace(" Processor", "").Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ").Trim();

    public string KindName => Run.Kind switch
    {
        "all" => L.T("Komplett-Test", "Full benchmark"),
        "cpu" => L.T("Prozessor", "Processor"),
        "gpu" => L.T("Grafik", "Graphics"),
        "mem" => L.T("Arbeitsspeicher", "Memory"),
        "disk" => L.T("Laufwerk", "Storage"),
        "ref" => L.T("Bezugs-PC", "Reference PC"),
        _ => Run.Kind,
    };

    /// <summary>Komplett-Test: Gesamtwert; Einzeltest: Wert seines Bereichs.</summary>
    public string Total => Fmt.Score(Run.Kind == "all" ? Run.Total : Run.Categories.Select(c => Run.CategoryScore(c)).DefaultIfEmpty(0).Max());

    public Brush KindColor => Run.Kind switch
    {
        "cpu" => MainViewModel.Res("CpuBrush"),
        "gpu" => MainViewModel.Res("GpuBrush"),
        "mem" => MainViewModel.Res("MemBrush"),
        "disk" => MainViewModel.Res("DiskBrush"),
        _ => MainViewModel.Res("AccentGrad"),
    };
    public string Cpu => Fmt.Score(Run.CategoryScore(BenchCategory.Cpu));
    public string Gpu => Fmt.Score(Run.CategoryScore(BenchCategory.Gpu));
    public string Mem => Fmt.Score(Run.CategoryScore(BenchCategory.Memory));
    public string Disk => Fmt.Score(Run.CategoryScore(BenchCategory.Disk));
    public string Note => Run.Note;
}

/// <summary>Eine 3D-Welt im Grafiktest.</summary>
public sealed partial class WorldCard : ObservableObject
{
    public WorldCard(Core.Bench.Worlds.WorldInfo info)
    {
        Info = info;
        try
        {
            if (File.Exists(info.PreviewPath))
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(info.PreviewPath);
                bmp.DecodePixelWidth = 960;
                bmp.EndInit();
                bmp.Freeze();
                Preview = bmp;
            }
        }
        catch
        {
            // ohne Vorschaubild
        }
    }

    public Core.Bench.Worlds.WorldInfo Info { get; }
    public string Name => Info.Name;
    public string Description => Info.Description;
    public IReadOnlyList<string> Tech => Info.Tech;
    public ImageSource? Preview { get; }
    public bool Installed => Info.Installed;

    [ObservableProperty] private bool _selected = true;
    [ObservableProperty] private bool _running;
    [ObservableProperty] private double _fps;
    [ObservableProperty] private double _low1;
    [ObservableProperty] private double _score;
    [ObservableProperty] private string _error = "";

    public string FpsText => Fps > 0 ? Fmt.N1(Fps) : "–";
    public string Low1Text => Low1 > 0 ? Fmt.N1(Low1) : "–";
    public string ScoreText => Fmt.Score(Score);
    public bool HasResult => Fps > 0;

    partial void OnFpsChanged(double value)
    {
        OnPropertyChanged(nameof(FpsText));
        OnPropertyChanged(nameof(HasResult));
    }

    partial void OnLow1Changed(double value) => OnPropertyChanged(nameof(Low1Text));

    partial void OnScoreChanged(double value) => OnPropertyChanged(nameof(ScoreText));

    public void Apply(TestResult r)
    {
        Fps = r.Metrics.FirstOrDefault(m => m.Key == "fps")?.Value ?? 0;
        Low1 = r.Metrics.FirstOrDefault(m => m.Key == "low1")?.Value ?? 0;
        Score = r.Score;
        Error = r.Error ?? "";
    }
}

/// <summary>Ein logischer Prozessor in der Live-Ansicht der Systemseite.</summary>
public sealed partial class CoreTile : ObservableObject
{
    public CoreTile(int index, bool preferred = false)
    {
        Name = $"CPU {index + 1}" + (preferred ? " ★" : "");
        Preferred = preferred;
    }

    public string Name { get; }

    /// <summary>Gehört zu einem der schnellsten Kerne, die Windows zuerst belegt.</summary>
    public bool Preferred { get; }

    [ObservableProperty] private double _load;
    [ObservableProperty] private double _mhz = double.NaN;

    public string LoadText => $"{Load:0} %";
    public string MhzText => double.IsNaN(Mhz) || Mhz <= 0 ? "" : $"{Mhz / 1000:0.00} GHz".Replace('.', L.Culture.NumberFormat.NumberDecimalSeparator[0]);
    public double Fraction => Math.Clamp(Load / 100, 0, 1);

    partial void OnLoadChanged(double value)
    {
        OnPropertyChanged(nameof(LoadText));
        OnPropertyChanged(nameof(Fraction));
    }

    partial void OnMhzChanged(double value) => OnPropertyChanged(nameof(MhzText));
}

public sealed class InfoCard
{
    public required string Title { get; init; }
    public required string Headline { get; init; }
    public required string Icon { get; init; }
    public ObservableCollection<Core.SystemInfo.InfoRow> Rows { get; } = [];
}
