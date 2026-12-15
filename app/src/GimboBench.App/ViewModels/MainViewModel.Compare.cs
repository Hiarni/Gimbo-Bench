using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.App.Views;
using GimboBench.Core.Bench;
using GimboBench.Core.Results;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Ein Messwert im aufgeklappten Test: Name, Wert von A und von B.</summary>
public sealed record CompareMetric(string Name, string A, string B);

/// <summary>Eine Zeile im Vergleich: Punkte von A und B mit Balken und Unterschied; Tests lassen sich aufklappen.</summary>
public sealed partial class CompareRow : ObservableObject
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public Brush Color { get; init; } = Brushes.Gray;
    public bool IsHeader { get; init; }
    public bool Advanced { get; init; }
    public double A { get; init; }
    public double B { get; init; }

    /// <summary>Hauptmesswert mit Einheit (z. B. „6,8 MS/s“).</summary>
    public string AValue { get; init; } = "";
    public string BValue { get; init; } = "";
    public string Unit { get; init; } = "";
    public IReadOnlyList<CompareMetric> Metrics { get; init; } = [];
    public string Error { get; init; } = "";

    [ObservableProperty] private bool _isExpanded;

    public bool IsTest => !IsHeader;
    public string About => IsHeader ? "" : TestInfo.About(Id);
    public string UnitHelp => TestInfo.Unit(Unit);
    public string PointsHelp => IsHeader ? "" : TestInfo.Points(Id, Unit);
    public bool HasError => Error.Length > 0;

    public string AText => A > 0 ? Fmt.Score(A) : "–";
    public string BText => B > 0 ? Fmt.Score(B) : "–";
    public double FracA => Math.Max(A, B) > 0 ? A / Math.Max(A, B) : 0;
    public double FracB => Math.Max(A, B) > 0 ? B / Math.Max(A, B) : 0;

    /// <summary>Für die Balken im Kopf: Anteil an 20 000 Punkten (Balkenende), Strich bei 10 000.</summary>
    public double Bar20A => Math.Clamp(A / (Scoring.Base * 2), 0, 1);
    public double Bar20B => Math.Clamp(B / (Scoring.Base * 2), 0, 1);

    /// <summary>A gegenüber B in Prozent.</summary>
    public string Delta
    {
        get
        {
            if (A <= 0 || B <= 0) return "";
            var d = (A / B - 1) * 100;
            if (Math.Abs(d) < 0.5) return "±0 %";
            return (d > 0 ? "+" : "−") + Math.Abs(d).ToString(Math.Abs(d) < 10 ? "0.#" : "0", L.Culture) + " %";
        }
    }

    /// <summary>Anschluss für die Zeile darunter: „als“ (bzw. „wie“ bei gleich schnell) + Name des Gegenübers.</summary>
    public string Than => A > 0 && B > 0 && Math.Abs((A / B - 1) * 100) < 0.5 ? L.T("wie", "as") : L.T("als", "than");

    /// <summary>In Worten: „12 % schneller als B“.</summary>
    public string DeltaWords
    {
        get
        {
            if (A <= 0 || B <= 0) return "";
            var d = (A / B - 1) * 100;
            if (Math.Abs(d) < 0.5) return L.T("gleich schnell", "equally fast");
            var n = Math.Abs(d).ToString(Math.Abs(d) < 10 ? "0.#" : "0", L.Culture);
            return d > 0 ? L.T($"{n} % schneller", $"{n} % faster") : L.T($"{n} % langsamer", $"{n} % slower");
        }
    }

    /// <summary>1 = A besser, −1 = A schlechter, 0 = gleich oder nicht vergleichbar.</summary>
    public int Tone => A <= 0 || B <= 0 || Math.Abs(A / B - 1) < 0.005 ? 0 : A > B ? 1 : -1;
}

/// <summary>Eine Zeile der Systemangaben im Vergleich (oder Gruppenüberschrift).</summary>
public sealed class CompareSetupRow
{
    public string Name { get; init; } = "";
    public string A { get; init; } = "";
    public string B { get; init; } = "";
    public bool IsHeader { get; init; }
    public bool Advanced { get; init; }
    /// <summary>Erklärung beim Darüberfahren (wie auf der Systemseite).</summary>
    public GimboBench.Core.SystemInfo.InfoHint? Hint { get; init; }
    public bool HasHint => Hint != null;
    public bool Differs => !IsHeader && A.Length > 0 && B.Length > 0 && A != "–" && B != "–" && !string.Equals(A, B, StringComparison.Ordinal);
}

public sealed partial class MainViewModel
{
    // ------------------------------------------------------------------ Detail-Reiter: 0 Tests mit Vergleich, 1 System-Setup

    [ObservableProperty] private int _detailTab;
    [ObservableProperty] private RunItem? _compareRun;
    [ObservableProperty] private string _compareWarning = "";
    [ObservableProperty] private CompareRow? _compareTotal;

    public ObservableCollection<RunItem> CompareChoices { get; } = [];
    public ObservableCollection<CompareRow> CompareRows { get; } = [];
    public ObservableCollection<CompareRow> CompareCats { get; } = [];
    public ObservableCollection<CompareSetupRow> CompareSetup { get; } = [];

    /// <summary>Verglichen wird mit dem Referenz-PC (keine Systemangaben Seite an Seite).</summary>
    public bool CompareIsReference => CompareRun?.Run.Kind == "ref";

    public bool CanSwapCompare => CompareRun is { } c && c.Run.Kind != "ref" && History.Contains(c);

    /// <summary>Name der Gegenseite für Spaltenköpfe und „schneller als …“: Referenz-PC, Datum eines früheren Laufs oder Prozessor des anderen PCs.</summary>
    public string CompareName => CompareRun?.ShortName ?? "";

    /// <summary>Systemangaben des gewählten Ergebnisses.</summary>
    public IReadOnlyList<SetupGroup> SelectedSetup => SelectedRun?.Run.Setup ?? [];

    public bool SelectedHasSetup => SelectedSetup.Count > 0;

    public bool CanCompare => SelectedRun != null;

    partial void OnCompareRunChanged(RunItem? value)
    {
        OnPropertyChanged(nameof(CompareIsReference));
        OnPropertyChanged(nameof(CanSwapCompare));
        OnPropertyChanged(nameof(CompareName));
        RefreshCompare();
    }

    /// <summary>Nach Auswahl eines Ergebnisses: Vergleichsliste und Systemangaben neu.</summary>
    private void RefreshCompareChoices()
    {
        // beim Neuladen der Liste ist kurz nichts gewählt: dann die Wahl der Gegenseite nicht verwerfen
        if (SelectedRun == null && History.Count > 0) return;
        var keep = CompareRun?.Run.Id;
        bool keptRef = CompareRun?.Run.Kind == "ref";
        CompareChoices.Clear();
        if (SelectedRun != null) CompareChoices.Add(new RunItem(ReferenceRun(SelectedRun.Run)));
        // nach Herkunft geordnet, wie die Gruppen der Auswahl: dieser PC, aus Datei, online
        foreach (var h in History.Where(h => h != SelectedRun && !h.IsImported)) CompareChoices.Add(h);
        foreach (var h in History.Where(h => h != SelectedRun && h.IsImported)) CompareChoices.Add(h);
        // in dieser Sitzung geladene Online-Ergebnisse (nicht gespeichert)
        foreach (var o in _onlineRuns.Values.Where(o => SelectedRun != null && o.Run.Id != SelectedRun.Run.Id)) CompareChoices.Add(o);
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(CompareChoices);
        if (view.GroupDescriptions.Count == 0) view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(nameof(RunItem.Group)));
        var again = keptRef ? CompareChoices.FirstOrDefault() : CompareChoices.FirstOrDefault(c => c.Run.Id == keep);
        if (again != null && again != CompareRun) CompareRun = again;
        else if (again == null) CompareRun = DefaultCompare();
        else RefreshCompare();
        OnPropertyChanged(nameof(SelectedSetup));
        OnPropertyChanged(nameof(SelectedHasSetup));
        OnPropertyChanged(nameof(CanCompare));
    }

    /// <summary>
    /// Sinnvollster Gegenpart: ein eingelesenes Ergebnis gleicher Art, sonst der vorige eigene Lauf gleicher Art
    /// (gleiche Testversion), sonst der Referenz-PC (steht immer an erster Stelle).
    /// </summary>
    private RunItem? DefaultCompare()
    {
        var sel = SelectedRun;
        if (sel == null) return null;
        var runs = CompareChoices.Where(c => c.Run.Kind != "ref" && c.Run.TestVersion == sel.Run.TestVersion).ToList();
        return runs.FirstOrDefault(c => c.Run.Imported != sel.Run.Imported && c.Kind == sel.Kind)
               ?? runs.FirstOrDefault(c => !c.Run.Imported && c.Kind == sel.Kind && c.Run.When < sel.Run.When)
               ?? CompareChoices.FirstOrDefault();
    }

    /// <summary>Der Referenz-PC als Ergebnis: jeder Test von A mit seinem Referenzwert und 10 000 Punkten.</summary>
    private BenchRun ReferenceRun(BenchRun a)
    {
        var run = new BenchRun
        {
            Id = Guid.Empty,
            Kind = "ref",
            When = a.When,
            TestVersion = Scoring.TestVersion,
            Cpu = "AMD Ryzen 7 5700X",
            Gpu = "NVIDIA GeForce RTX 4070 SUPER",
            Ram = "64 GB DDR4-3200",
            Setup = TestInfo.ReferenceSetup(),
        };
        foreach (var t in a.Tests)
        {
            double refValue;
            if (Scoring.Reference.TryGetValue(t.Id, out var r)) refValue = r;
            else if (Worlds.FirstOrDefault(w => w.Info.TestId == t.Id) is { } w) refValue = w.Info.ReferenceFps;
            else continue;
            var main = t.Metrics.FirstOrDefault();
            var rt = new TestResult { Id = t.Id, Category = t.Category, De = t.De, En = t.En, Score = Scoring.Base };
            rt.Metrics.Add(Metric.Of(main?.Key ?? "value", main?.De ?? "", main?.En ?? "", refValue, main?.Unit ?? ""));
            run.Tests.Add(rt);
        }
        return run;
    }

    /// <summary>Zeile im Band „Erweitert“ des Reiters System-Setup.</summary>
    public string CompareAdvancedHint
    {
        get
        {
            int n = CompareSetup.Count(r => r.Advanced && !r.IsHeader);
            string count = n > 0 ? Fmt.N0(n) + " " : "";
            return ShowAdvanced
                ? L.T($"An: alle {count}zusätzlichen Angaben beider Läufe stehen Seite an Seite, Unterschiede hervorgehoben.",
                      $"On: all {count}extra details of both runs are side by side, differences highlighted.")
                : L.T($"Stellt {count}weitere Angaben beider Läufe Seite an Seite: Speicher-Timings, Fabric-Takt, Spannungen, Microcode und Leistungsgrenzen.",
                      $"Puts {count}more details of both runs side by side: memory timings, fabric clock, voltages, microcode and power limits.");
        }
    }

    private void RefreshCompare()
    {
        try { RefreshCompareCore(); }
        finally { OnPropertyChanged(nameof(CompareAdvancedHint)); }
    }

    private void RefreshCompareCore()
    {
        CompareRows.Clear();
        CompareCats.Clear();
        CompareSetup.Clear();
        CompareTotal = null;
        CompareWarning = "";
        var a = SelectedRun?.Run;
        var b = CompareRun?.Run;
        if (a == null || b == null) return;

        if (a.TestVersion != b.TestVersion)
            CompareWarning = L.T("Unterschiedliche Testversionen: Die Punkte sind nur bedingt vergleichbar (die Referenzwerte wurden inzwischen neu gemessen).",
                                 "Different test versions: points are only roughly comparable (the reference values have been re-measured since).");

        // Gesamt und Bereiche
        // Gesamtwert nur bei gleicher Art: ein reiner Prozessor-Lauf hat als „Gesamt“ nur seine Prozessor-Punkte
        if (a.Kind == b.Kind && (a.Total > 0 || b.Total > 0))
            CompareTotal = new CompareRow { Name = L.T("Gesamtwert", "Total score"), Color = Res("AccentGrad"), IsHeader = true, A = a.Total, B = b.Total };
        // nur Bereiche, die beide gemessen haben: ein reiner Grafik-Lauf gegen einen Komplett-Test zeigt sonst lauter „–“
        var cats = a.Categories.Intersect(b.Categories).OrderBy(c => c).ToList();
        if (cats.Count == 0) cats = a.Categories.Concat(b.Categories).Distinct().OrderBy(c => c).ToList();
        foreach (var c in cats)
        {
            double sa = a.CategoryScore(c), sb = b.CategoryScore(c);
            var head = new CompareRow { Name = CategoryName(c), Color = CategoryBrush(c), IsHeader = true, A = sa, B = sb };
            CompareCats.Add(head);
            CompareRows.Add(head);

            // einzelne Tests der Kategorie: erst die von A, dann was nur B hat
            var ids = a.Tests.Where(t => t.Category == c).Select(t => t.Id)
                .Concat(b.Tests.Where(t => t.Category == c).Select(t => t.Id)).Distinct().ToList();
            foreach (var id in ids)
            {
                var ta = a.Tests.FirstOrDefault(t => t.Id == id);
                var tb = b.Tests.FirstOrDefault(t => t.Id == id);
                var any = ta ?? tb!;
                var main = any.Metrics.FirstOrDefault();
                string Main(TestResult? t) => t?.Metrics.FirstOrDefault() is { } m && m.Value > 0 ? m.Text : "–";
                // alle Messwerte beider Seiten, nach Schlüssel zusammengeführt
                var mkeys = (ta?.Metrics ?? []).Concat(tb?.Metrics ?? []).Select(m => m.Key).Distinct();
                var metrics = mkeys.Select(k =>
                {
                    var ma = ta?.Metrics.FirstOrDefault(m => m.Key == k);
                    var mb = tb?.Metrics.FirstOrDefault(m => m.Key == k);
                    return new CompareMetric((ma ?? mb)!.Name, ma?.Text ?? "–", mb?.Text ?? "–");
                }).ToList();
                if (ta is { Seconds: > 0 }) metrics.Add(new CompareMetric(L.T("Dauer", "Duration"), $"{ta.Seconds:0.#} s".Replace('.', L.Culture.NumberFormat.NumberDecimalSeparator[0]), tb is { Seconds: > 0 } ? $"{tb.Seconds:0.#} s".Replace('.', L.Culture.NumberFormat.NumberDecimalSeparator[0]) : "–"));
                CompareRows.Add(new CompareRow
                {
                    Id = id,
                    Name = TestTitle(any),
                    Color = CategoryBrush(any.Category),
                    A = ta is { Ok: true } ? ta.Score : 0,
                    B = tb is { Ok: true } ? tb.Score : 0,
                    AValue = Main(ta),
                    BValue = Main(tb),
                    Unit = main?.Unit ?? "",
                    Metrics = metrics,
                    Error = string.Join(" · ", new[] { ta?.Error is { } ea ? (tb?.Error != null ? "A: " + ea : ea) : null, tb?.Error is { } eb ? "B: " + eb : null }.OfType<string>()),
                });
            }
        }

        // Systemangaben Seite an Seite, Zeile für Zeile nach Namen zugeordnet
        var keys = a.Setup.Select(g => g.Key).Concat(b.Setup.Select(g => g.Key)).Distinct();
        foreach (var key in keys)
        {
            var ga = a.Setup.FirstOrDefault(g => g.Key == key);
            var gb = b.Setup.FirstOrDefault(g => g.Key == key);
            var g0 = ga ?? gb!;
            // Überschrift einer Gruppe, deren Zeilen alle zu „Erweitert“ gehören, verschwindet mit ihnen
            bool allAdv = (ga?.Rows ?? []).Concat(gb?.Rows ?? []).All(r => r.Advanced);
            CompareSetup.Add(new CompareSetupRow { Name = g0.Title, A = SetupRow.CleanClock(ga?.Headline ?? ""), B = SetupRow.CleanClock(gb?.Headline ?? ""), IsHeader = true, Advanced = allAdv });
            // Reihenfolge der ausführlicheren Seite (meist die neuere Version), alte Zeilennamen auf die heutigen abgebildet
            var (more, less) = (ga?.Rows.Count ?? 0) >= (gb?.Rows.Count ?? 0) ? (ga, gb) : (gb, ga);
            var names = (more?.Rows ?? []).Concat(less?.Rows ?? []).Select(r => SetupRow.Canon(r.De)).Distinct();
            foreach (var n in names)
            {
                var ra = ga?.Rows.FirstOrDefault(r => SetupRow.Canon(r.De) == n);
                var rb = gb?.Rows.FirstOrDefault(r => SetupRow.Canon(r.De) == n);
                var r0 = (n == rb?.De ? rb : ra) ?? rb!;
                CompareSetup.Add(new CompareSetupRow { Name = r0.Name, A = ra == null ? "–" : SetupRow.CleanClock(ra.Value), B = rb == null ? "–" : SetupRow.CleanClock(rb.Value), Advanced = r0.Advanced, Hint = GimboBench.Core.SystemInfo.InfoHints.For(n) });
            }
        }
        if (CompareSetup.Count == 0)
        {
            // ältere Ergebnisse ohne ausführliche Angaben: wenigstens die Eckdaten
            CompareSetup.Add(new CompareSetupRow { Name = L.T("Prozessor", "Processor"), A = a.Cpu, B = b.Cpu });
            CompareSetup.Add(new CompareSetupRow { Name = L.T("Grafik", "Graphics"), A = a.Gpu, B = b.Gpu });
            CompareSetup.Add(new CompareSetupRow { Name = L.T("Arbeitsspeicher", "Memory"), A = a.Ram, B = b.Ram });
            CompareSetup.Add(new CompareSetupRow { Name = "Windows", A = a.Os, B = b.Os });
        }
    }

    /// <summary>Testname mit Kernzahl, damit „ein Kern“ und „alle Kerne“ auseinanderzuhalten sind.</summary>
    internal static string TestTitle(TestResult t) =>
        t.Id.StartsWith("cpu.") && t.Id.EndsWith(".1") ? t.Name + L.T(" · ein Kern", " · single core")
        : t.Id.StartsWith("cpu.") && t.Id.EndsWith(".n") ? t.Name + L.T(" · alle Kerne", " · all cores")
        : t.Name;

    internal static string CategoryName(BenchCategory c) => c switch
    {
        BenchCategory.Cpu => L.T("Prozessor", "Processor"),
        BenchCategory.Gpu => L.T("Grafik", "Graphics"),
        BenchCategory.Memory => L.T("Arbeitsspeicher", "Memory"),
        _ => L.T("Laufwerk", "Storage"),
    };

    [RelayCommand]
    private void SwapCompare()
    {
        var a = SelectedRun;
        var b = CompareRun;
        // ein Online-Ergebnis steht nicht in der eigenen Liste: links wäre dann nichts markiert und Löschen ginge ins Leere
        if (a == null || b == null || !History.Contains(b)) return;
        SelectedRun = b;
        CompareRun = CompareChoices.FirstOrDefault(c => c.Run.Id == a.Run.Id);
    }

    // ------------------------------------------------------------------ Einlesen, Teilen

    [RelayCommand]
    private void ImportRuns()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = L.T("Gimbo-Bench-Ergebnis|*.json|Alle Dateien|*.*", "Gimbo Bench result|*.json|All files|*.*"),
            Multiselect = true,
        };
        if (dlg.ShowDialog() != true) return;
        var added = new List<BenchRun>();
        var failed = new List<string>();
        int known = 0;
        foreach (var f in dlg.FileNames)
        {
            try
            {
                // Grenze vor dem Lesen: eine versehentlich gewählte Riesendatei soll nicht erst ganz in den Speicher
                if (new FileInfo(f).Length > 20_000_000) throw new InvalidDataException("file too large");
                var got = Store.Import(File.ReadAllText(f));
                if (got.Added.Count == 0 && got.AlreadyThere == 0) failed.Add(Path.GetFileName(f));
                added.AddRange(got.Added);
                known += got.AlreadyThere;
            }
            catch
            {
                failed.Add(Path.GetFileName(f));
            }
        }
        if (added.Count > 0)
        {
            // Liste sofort neu aufbauen (Store.Changed kommt erst später an die Reihe), dann den neuen Lauf zeigen
            LoadHistory();
            HistoryFilter = "";
            HistorySearch = "";
            SelectedRun = History.FirstOrDefault(h => h.Run.Id == added[0].Id) ?? SelectedRun;
            DetailTab = 0;
        }
        string known1 = known > 0 ? L.T($" {known} war(en) schon vorhanden.", $" {known} already there.") : "";
        string failed1 = failed.Count > 0 ? L.T($" Nicht lesbar: {string.Join(", ", failed)}", $" Not readable: {string.Join(", ", failed)}") : "";
        Notice = added.Count > 0
            ? L.T($"{added.Count} Ergebnis(se) zum Vergleichen eingelesen.", $"{added.Count} result(s) imported for comparison.") + known1 + failed1
            : known > 0 && failed.Count == 0
                ? L.T("Diese Ergebnisse sind schon vorhanden.", "These results are already there.")
                : L.T("Keine neuen Ergebnisse gefunden (keine Gimbo-Bench-Datei).", "No new results found (not a Gimbo Bench file).") + known1;
        if (Store.SaveError != null && added.Count > 0)
            Notice += L.T(" Achtung: konnte nicht gespeichert werden (", " Note: could not be saved (") + Store.SaveError + ").";
        NoticeIsError = added.Count == 0 && !(known > 0 && failed.Count == 0) || Store.SaveError != null;
    }

    /// <summary>Teilen-Bild des gewählten Ergebnisses (oder des Vergleichs) als PNG.</summary>
    private BitmapSource? ShareImage()
    {
        if (SelectedRun == null) return null;
        var card = new ShareCard();
        card.Fill(SelectedRun.Run, CompareRun?.Run is { Kind: not "ref" } b ? b : null);
        return card.Render();
    }

    [RelayCommand]
    private void CopyShareImage()
    {
        var img = ShareImage();
        if (img == null) return;
        try
        {
            Clipboard.SetImage(img);
            Notice = L.T("Bild in die Zwischenablage kopiert. Zum Teilen einfach einfügen.", "Image copied to the clipboard. Just paste it to share.");
            NoticeIsError = false;
        }
        catch (Exception ex)
        {
            Notice = ex.Message;
            NoticeIsError = true;
        }
    }

    [RelayCommand]
    private void SaveShareImage()
    {
        var img = ShareImage();
        if (img == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"Gimbo Bench {SelectedRun!.Run.When:yyyy-MM-dd HH-mm}.png",
            Filter = "PNG|*.png",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            SavePng(img, dlg.FileName);
        }
        catch (Exception ex)
        {
            Dialog.Error(ex.Message);
        }
    }

    internal static void SavePng(BitmapSource img, string file)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(img));
        using var f = File.Create(file);
        enc.Save(f);
    }
}
