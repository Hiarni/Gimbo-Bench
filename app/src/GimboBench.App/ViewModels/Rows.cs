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
        $"Mittelwert aller Tests dieses Bereichs aus dem letzten Lauf; ein einzelner Ausreißer verzerrt ihn nicht. 10 000 Punkte = so schnell wie der Referenz-PC. Zählt {Scoring.Weight(Category) * 100:0} % im Gesamtwert.",
        $"Average of all tests in this area from the latest run; a single outlier does not skew it. 10,000 points = as fast as the reference PC. Counts {Scoring.Weight(Category) * 100:0} % in the total.");

    public string Percent => Score > 0 ? L.T($"{Score / Scoring.Base * 100:0} % des Referenz-PCs", $"{Score / Scoring.Base * 100:0} % of the reference PC") : L.T("noch nicht gemessen", "not measured yet");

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

    /// <summary>Aus der Online-Liste geladen (Name des Teilenden, bei neueren Ergebnissen leer); sonst null.</summary>
    public string? OnlineUser { get; init; }

    /// <summary>Herkunft: "ref" Referenz-PC, "here" auf diesem PC gemessen, "file" aus einer Datei eingelesen, "online" aus der Online-Liste.</summary>
    public string Origin => Run.Kind == "ref" ? "ref" : OnlineUser != null ? "online" : Run.Imported ? "file" : "here";

    /// <summary>Gruppe in der Vergleichsauswahl.</summary>
    public string Group => Origin switch
    {
        "ref" => L.T("Referenz-PC", "Reference PC"),
        "here" => L.T("Dieser PC · frühere Läufe", "This PC · earlier runs"),
        "file" => L.T("Aus Datei", "From file"),
        _ => L.T("Online", "Online"),
    };

    /// <summary>Kurzname des Gegenübers für „schneller als …“ und Spaltenköpfe: Referenz-PC, Datum oder Prozessor.</summary>
    public string ShortName => Origin switch
    {
        "ref" => L.T("Referenz-PC", "Reference PC"),
        "here" => Run.When.ToString(L.T("dd.MM.yyyy", "dd MMM yyyy"), L.Culture),
        _ => Brief(Run.Cpu),
    };

    /// <summary>Hardware-Name ohne Hersteller und Beiwerk: „AMD Ryzen 9 9950X3D 16-Core Processor“ → „Ryzen 9 9950X3D“.</summary>
    private static string Brief(string s) => System.Text.RegularExpressions.Regex.Replace(OnlineText.Short(s), @"^(AMD|Intel|NVIDIA)\s+|\s+\d+-Core$", "").Trim();

    /// <summary>Erklärung beim Darüberfahren in der Vergleichsauswahl.</summary>
    public string Tip => Origin switch
    {
        "ref" => L.T($"Referenz-PC: {Core.Bench.TestInfo.ReferencePc}. Gemessen am 07.12.2026, jeder Test zählt dort 10 000 Punkte.",
                     $"Reference PC: {Core.Bench.TestInfo.ReferencePc}. Measured on 7 Dec 2026, every test scores 10,000 points there."),
        "here" => L.T("Früherer Lauf auf diesem PC", "Earlier run on this PC"),
        "file" => L.T($"Aus einer Datei eingelesen: {Run.Cpu} · {Run.Gpu}", $"Read from a file: {Run.Cpu} · {Run.Gpu}"),
        _ => L.T($"Aus der Online-Liste: {Run.Cpu} · {Run.Gpu}", $"From the online list: {Run.Cpu} · {Run.Gpu}"),
    };

    /// <summary>Eigenes Ergebnis, das schon in der Online-Liste steht.</summary>
    public bool IsShared { get; init; }

    /// <summary>Gesendet, aber die Prüfung hat es noch nicht in die Online-Liste aufgenommen.</summary>
    public bool IsPending { get; init; }

    /// <summary>Zweite Zeile in der Liste: Datum, bei eingelesenen Ergebnissen der Prozessor des anderen PCs.</summary>
    public string Sub => Run.Imported ? $"{When} · {Short(Run.Cpu)}" : When;

    /// <summary>Für die Vergleichsauswahl, in jeder Gruppe gleich aufgebaut: Art · Datum bzw. Hardware (Punkte stehen rechts in <see cref="ChoicePoints"/>).</summary>
    public string Label => Origin switch
    {
        "ref" => L.T("Referenz-PC · Ryzen 7 5700X / RTX 4070 SUPER", "Reference PC · Ryzen 7 5700X / RTX 4070 SUPER"),
        "here" => $"{KindName} · {When}",
        _ => $"{KindName} · {Brief(Run.Cpu)} / {Brief(Run.Gpu)}",
    };

    /// <summary>Punkte rechts in der Vergleichsauswahl.</summary>
    public string ChoicePoints => Origin == "ref" ? L.T("10 000 je Test", "10,000 per test") : Total;

    private static string Short(string s) => s.Replace("(R)", "").Replace("(TM)", "").Replace(" Processor", "").Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ").Trim();

    public string KindName => Run.Kind switch
    {
        "all" => L.T("Komplett-Test", "Full benchmark"),
        "cpu" => L.T("Prozessor", "Processor"),
        "gpu" => L.T("Grafik", "Graphics"),
        "mem" => L.T("Arbeitsspeicher", "Memory"),
        "disk" => L.T("Laufwerk", "Storage"),
        "ref" => L.T("Referenz-PC", "Reference PC"),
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

    /// <summary>Noch nicht zu haben: Karte als Vorschau, ohne Start.</summary>
    public bool Planned => !Info.Installed && string.IsNullOrEmpty(Info.DownloadUrl);

    /// <summary>Farbstimmung der Karte, solange es kein Vorschaubild gibt.</summary>
    public Brush Art => Arts.TryGetValue(Info.Id, out var a) ? a.Brush : Arts["wildnis"].Brush;

    /// <summary>Großes Sinnbild auf der Karte ohne Vorschaubild.</summary>
    public Wpf.Ui.Controls.SymbolRegular Symbol => Arts.TryGetValue(Info.Id, out var a) ? a.Symbol : Wpf.Ui.Controls.SymbolRegular.Cube24;

    public bool ShowArt => Preview == null;

    /// <summary>Leuchtfarbe der Welt (Zeitleiste, Verlauf, Ergebnis).</summary>
    public Brush Accent => Accents.TryGetValue(Info.Id, out var a) ? a : Accents["wildnis"];

    /// <summary>Kapitelnummer in der Weltenreise („01“ …).</summary>
    public string Number { get; set; } = "";

    /// <summary>Dauer des Kapitels in der Weltenreise („1:00“).</summary>
    public string DurationText => $"{(int)(Info.Seconds / 60)}:{(int)(Info.Seconds % 60):00}";

    private static readonly Dictionary<string, (Brush Brush, Wpf.Ui.Controls.SymbolRegular Symbol)> Arts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wildnis"] = (MakeArt("#1F7A4D", "#0E3B3A", "#0B1418"), Wpf.Ui.Controls.SymbolRegular.LeafTwo24),
        ["giesserei"] = (MakeArt("#C2541B", "#5A1E12", "#120B0B"), Wpf.Ui.Controls.SymbolRegular.Fire24),
        ["neon"] = (MakeArt("#B5179E", "#1B3A8C", "#0A0B1A"), Wpf.Ui.Controls.SymbolRegular.City24),
        ["pfad"] = (MakeArt("#6D4AE0", "#2A1F6B", "#0C0A1A"), Wpf.Ui.Controls.SymbolRegular.Lightbulb24),
    };

    private static readonly Dictionary<string, Brush> Accents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wildnis"] = Solid("#34D399"),
        ["giesserei"] = Solid("#FB923C"),
        ["neon"] = Solid("#F472B6"),
        ["pfad"] = Solid("#A78BFA"),
    };

    private static Brush Solid(string c)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
        b.Freeze();
        return b;
    }

    private static Brush MakeArt(string a, string b, string c)
    {
        var brush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(a), 0));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(b), 0.55));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c), 1));
        brush.Freeze();
        return brush;
    }

    /// <summary>Die geplanten Welten (Name, Beschreibung, Technik). Fertige Welten bringen dieselben Angaben in ihrer world.json mit.</summary>
    public static IEnumerable<Core.Bench.Worlds.WorldInfo> PlannedWorlds() =>
    [
        new() { Id = "wildnis", De = "Wildnis", En = "Wilderness",
            DescDe = "Früher Morgen an einem Bergfluss. Die Kamera folgt dem Wasser durch dichten Mischwald, Wind fährt durch Farn und Äste, dann zieht Regen auf und Nebel bleibt zwischen den Stämmen hängen. Jedes Blatt wirft Schatten und der Fluss spiegelt den Wald: die schwerste der vier Welten.",
            DescEn = "Early morning at a mountain river. The camera follows the water through dense mixed forest, wind moves through ferns and branches, then rain sets in and fog hangs between the trunks. Every leaf casts a shadow and the river reflects the forest: the heaviest of the four worlds.",
            Tech = ["Nanite", "Lumen", "Raytracing", L.T("Volumetrischer Nebel", "Volumetric fog")] },
        new() { Id = "giesserei", De = "Gießerei 2050", En = "Foundry 2050",
            DescDe = "Nachtschicht in einer Gießerei ohne Menschen. Roboterarme gießen glühenden Stahl, Funken springen über den Boden, Rauch zieht unter das Hallendach. Das flüssige Metall ist das hellste Licht im Raum, und jede Stahlfläche wirft sein Glühen zurück.",
            DescEn = "Night shift in a foundry with no people in it. Robot arms pour glowing steel, sparks skip across the floor, smoke drifts up under the roof. The molten metal is the brightest light in the hall, and every steel surface throws its glow back.",
            Tech = [L.T("Partikel", "Particles"), "Lumen", "Raytracing"] },
        new() { Id = "neon", De = "Neon-Stadt", En = "Neon City",
            DescDe = "Regennacht zwischen engen Hochhäusern. Leuchtreklamen in allen Farben, Pfützen auf dem Asphalt, darüber eine Hochbahn und Verkehr auf mehreren Ebenen. Hunderte Lichter auf einmal und Spiegelungen auf jeder nassen Fläche halten die Raytracing-Kerne beschäftigt.",
            DescEn = "A rainy night between cramped high-rises. Neon signs in every colour, puddles on the asphalt, an elevated railway above and traffic on several levels. Hundreds of lights at once and reflections on every wet surface keep the ray tracing cores busy.",
            Tech = [L.T("RT-Spiegelungen", "RT reflections"), "Lumen", "DLSS"] },
        new() { Id = "pfad", De = "Pfad-Raytracing", En = "Path tracing",
            DescDe = "Ein stilles Atelier mit Glas, Messing und Samt, ganz ohne klassisches Rastern: Jedes Pixel entsteht aus Lichtstrahlen, die mehrmals durch den Raum springen. Klein und kurz, zeigt aber ohne Umweg, wie viel Raytracing deine Karte schafft.",
            DescEn = "A quiet studio full of glass, brass and velvet, without any classic rasterising: every pixel comes from light rays bouncing through the room several times. Small and short, but it shows directly how much ray tracing your card can handle.",
            Tech = ["Path Tracing", "Hardware-RT", "DLSS"] },
    ];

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
