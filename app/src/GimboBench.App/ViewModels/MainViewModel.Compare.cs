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

/// <summary>Eine Zeile im Vergleich: Punkte von A und B mit Balken und Unterschied.</summary>
public sealed class CompareRow
{
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";
    public Brush Color { get; init; } = Brushes.Gray;
    public bool IsHeader { get; init; }
    public double A { get; init; }
    public double B { get; init; }
    public string AText => A > 0 ? Fmt.Score(A) : "–";
    public string BText => B > 0 ? Fmt.Score(B) : "–";
    public double FracA => Math.Max(A, B) > 0 ? A / Math.Max(A, B) : 0;
    public double FracB => Math.Max(A, B) > 0 ? B / Math.Max(A, B) : 0;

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
    public bool Differs => !IsHeader && !string.Equals(A, B, StringComparison.Ordinal);
}

public sealed partial class MainViewModel
{
    // ------------------------------------------------------------------ Detail-Reiter: 0 Tests, 1 System, 2 Vergleich

    [ObservableProperty] private int _detailTab;
    [ObservableProperty] private RunItem? _compareRun;
    [ObservableProperty] private string _compareWarning = "";

    public ObservableCollection<RunItem> CompareChoices { get; } = [];
    public ObservableCollection<CompareRow> CompareRows { get; } = [];
    public ObservableCollection<CompareSetupRow> CompareSetup { get; } = [];

    /// <summary>Systemangaben des gewählten Ergebnisses.</summary>
    public IReadOnlyList<SetupGroup> SelectedSetup => SelectedRun?.Run.Setup ?? [];

    public bool SelectedHasSetup => SelectedSetup.Count > 0;

    public bool CanCompare => History.Count > 1;

    partial void OnDetailTabChanged(int value)
    {
        if (value == 2 && CompareRun == null) CompareRun = DefaultCompare();
    }

    partial void OnCompareRunChanged(RunItem? value) => RefreshCompare();

    /// <summary>Nach Auswahl eines Ergebnisses: Vergleichsliste und Systemangaben neu.</summary>
    private void RefreshCompareChoices()
    {
        var keep = CompareRun?.Run.Id;
        CompareChoices.Clear();
        foreach (var h in History.Where(h => h != SelectedRun)) CompareChoices.Add(h);
        var again = CompareChoices.FirstOrDefault(c => c.Run.Id == keep);
        if (again != null && again != CompareRun) CompareRun = again;
        else if (again == null) CompareRun = DetailTab == 2 ? DefaultCompare() : null;
        else RefreshCompare();
        OnPropertyChanged(nameof(SelectedSetup));
        OnPropertyChanged(nameof(SelectedHasSetup));
        OnPropertyChanged(nameof(CanCompare));
    }

    /// <summary>Sinnvollster Gegenpart: ein eingelesenes Ergebnis gleicher Art, sonst der vorige eigene Lauf gleicher Art.</summary>
    private RunItem? DefaultCompare()
    {
        var sel = SelectedRun;
        if (sel == null) return null;
        return CompareChoices.FirstOrDefault(c => c.Run.Imported != sel.Run.Imported && c.Kind == sel.Kind)
               ?? CompareChoices.FirstOrDefault(c => c.Kind == sel.Kind)
               ?? CompareChoices.FirstOrDefault();
    }

    private void RefreshCompare()
    {
        CompareRows.Clear();
        CompareSetup.Clear();
        CompareWarning = "";
        var a = SelectedRun?.Run;
        var b = CompareRun?.Run;
        if (a == null || b == null) return;

        if (a.TestVersion != b.TestVersion)
            CompareWarning = L.T("Unterschiedliche Testversionen: Die Werte sind nur bedingt vergleichbar.",
                                 "Different test versions: values are only roughly comparable.");

        // Gesamt und Bereiche
        if (a.Total > 0 || b.Total > 0)
            CompareRows.Add(new CompareRow { Name = L.T("Gesamtwert", "Total score"), Color = Res("AccentGrad"), IsHeader = true, A = a.Total, B = b.Total });
        foreach (var c in Enum.GetValues<BenchCategory>())
        {
            double sa = a.CategoryScore(c), sb = b.CategoryScore(c);
            if (sa <= 0 && sb <= 0) continue;
            CompareRows.Add(new CompareRow { Name = CategoryName(c), Color = CategoryBrush(c), IsHeader = true, A = sa, B = sb });
        }

        // einzelne Tests in fester Reihenfolge: erst A, dann was nur B hat
        var ids = a.Tests.Select(t => t.Id).Concat(b.Tests.Select(t => t.Id)).Distinct().ToList();
        foreach (var id in ids)
        {
            var ta = a.Tests.FirstOrDefault(t => t.Id == id);
            var tb = b.Tests.FirstOrDefault(t => t.Id == id);
            var any = ta ?? tb!;
            string Main(TestResult? t) => t?.Metrics.FirstOrDefault() is { } m ? m.Text : "–";
            CompareRows.Add(new CompareRow
            {
                Name = TestTitle(any),
                Detail = $"{Main(ta)}  ·  {Main(tb)}",
                Color = CategoryBrush(any.Category),
                A = ta is { Ok: true } ? ta.Score : 0,
                B = tb is { Ok: true } ? tb.Score : 0,
            });
        }

        // Systemangaben Seite an Seite
        var keys = a.Setup.Select(g => g.Key).Concat(b.Setup.Select(g => g.Key)).Distinct();
        foreach (var key in keys)
        {
            var ga = a.Setup.FirstOrDefault(g => g.Key == key);
            var gb = b.Setup.FirstOrDefault(g => g.Key == key);
            var g0 = ga ?? gb!;
            CompareSetup.Add(new CompareSetupRow { Name = g0.Title, A = ga?.Headline ?? "", B = gb?.Headline ?? "", IsHeader = true });
            var names = (ga?.Rows ?? []).Select(r => r.De).Concat((gb?.Rows ?? []).Select(r => r.De)).Distinct();
            foreach (var n in names)
            {
                var ra = ga?.Rows.FirstOrDefault(r => r.De == n);
                var rb = gb?.Rows.FirstOrDefault(r => r.De == n);
                CompareSetup.Add(new CompareSetupRow { Name = (ra ?? rb)!.Name, A = ra?.Value ?? "–", B = rb?.Value ?? "–" });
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
        if (a == null || b == null) return;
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
        foreach (var f in dlg.FileNames)
        {
            try
            {
                var got = Store.Import(File.ReadAllText(f));
                if (got.Count == 0) failed.Add(Path.GetFileName(f));
                added.AddRange(got);
            }
            catch
            {
                failed.Add(Path.GetFileName(f));
            }
        }
        if (added.Count > 0)
        {
            SelectedRun = History.FirstOrDefault(h => h.Run.Id == added[0].Id) ?? SelectedRun;
            if (History.Count > 1) DetailTab = 2;
        }
        Notice = added.Count > 0
            ? L.T($"{added.Count} Ergebnis(se) zum Vergleichen eingelesen.", $"{added.Count} result(s) imported for comparison.")
              + (failed.Count > 0 ? L.T($" Nicht lesbar: {string.Join(", ", failed)}", $" Not readable: {string.Join(", ", failed)}") : "")
            : L.T("Keine neuen Ergebnisse gefunden (schon vorhanden oder keine Gimbo-Bench-Datei).",
                  "No new results found (already there or not a Gimbo Bench file).");
        NoticeIsError = added.Count == 0;
    }

    /// <summary>Teilen-Bild des gewählten Ergebnisses (oder des Vergleichs) als PNG.</summary>
    private BitmapSource? ShareImage()
    {
        if (SelectedRun == null) return null;
        var card = new ShareCard();
        card.Fill(SelectedRun.Run, DetailTab == 2 ? CompareRun?.Run : null);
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
