using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.App.Controls;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Knopf im Bericht: alle Zonen (Index -1) oder eine Zone.</summary>
public sealed record TourFilter(int Index, string Name, Brush Color, bool Selected);

public sealed record TourKpi(string Caption, string Value, Brush? Color = null, string Tip = "");

public sealed record TourSceneLine(Brush Color, string Name, string From, string Fps, string Low1, string P99, string Max, string Stutters, bool HasStutters);

public sealed record TourStutterLine(int Frame, int Zone, Brush Color, string Time, string Where, string ZoneTime, string Ms, string Usual, string Factor);

/// <summary>Der genaue Bericht der Weltenreise (Überlagerung über der App): Auswahl einer Zone, Kennzahlen, Verlauf, Szenen, Verteilung, Ruckler, Export.</summary>
public sealed partial class TourReportView : ObservableObject
{
    public TourReport Report { get; }
    [ObservableProperty] private List<TourFilter> _filters = [];

    private readonly Brush[] _brushes;

    public TourReportView(TourReport report, int zone, int marker)
    {
        Report = report;
        _brushes = [.. report.Zones.Select(z => BrushOf(z.Color))];
        _marker = marker;
        _zone = Math.Clamp(zone, -1, report.Zones.Count - 1);
        Refresh();
    }

    public string Title => Report.Settings;
    public string Subtitle => Report.When.ToString(L.T("dd.MM.yyyy · HH:mm", "dd MMM yyyy · HH:mm"), L.Culture) + (Report.System.Length > 0 ? " · " + Report.System : "");

    /// <summary>Gewählte Zone, -1 = alle.</summary>
    [ObservableProperty] private int _zone;

    /// <summary>Markierte Stelle (Bild über die ganze Reise gezählt), -1 = keine.</summary>
    [ObservableProperty] private int _marker;

    partial void OnZoneChanged(int value) => Refresh();

    partial void OnMarkerChanged(int value) => OnPropertyChanged(nameof(MarkerText));

    [ObservableProperty] private TourChartData _chart = new() { Ms = [] };
    [ObservableProperty] private List<TourKpi> _kpis = [];
    [ObservableProperty] private List<TourSceneLine> _scenes = [];
    [ObservableProperty] private List<TourStutterLine> _stutters = [];
    [ObservableProperty] private TourHistogramData? _histogram;
    [ObservableProperty] private string _stutterTitle = "";
    [ObservableProperty] private string _percentiles = "";

    public bool HasStutters => Stutters.Count > 0;

    /// <summary>Die markierte Stelle in Worten: Zeit, Zone, Szene, Bildzeit.</summary>
    public string MarkerText
    {
        get
        {
            if (Marker < 0 || Marker >= Report.All.Length) return "";
            int z = Report.ZoneOf(Marker);
            double ms = Report.All[Marker];
            string scene = Report.SceneOf(Marker);
            string text = $"{Clock(Report.Time[Marker])} · {Report.Zones[z].Name}{(scene.Length > 0 ? " · " + scene : "")} · {Fmt.N1(Report.ZoneTime(Marker))} s {L.T("in der Zone", "in zone")} · " +
                L.T($"Bild {Fmt.N0(Marker + 1)}: {Fmt.N1(ms)} ms", $"frame {Fmt.N0(Marker + 1)}: {Fmt.N1(ms)} ms");
            if (TourReport.IsStutter(ms, Report.Median[z])) text += " · " + L.T($"Ruckler, {Fmt.N1(ms / Report.Median[z])} × so lang wie üblich", $"stutter, {Fmt.N1(ms / Report.Median[z])} × as long as usual");
            return text;
        }
    }

    [RelayCommand]
    private void SelectZone(int zone) => Zone = zone;

    /// <summary>Klick ins Diagramm oder auf einen Ruckler: Stelle markieren.</summary>
    [RelayCommand]
    private void Mark(int frame)
    {
        Marker = Math.Clamp(frame, 0, Math.Max(0, Report.All.Length - 1));
    }

    [RelayCommand]
    private void JumpTo(TourStutterLine? line)
    {
        if (line is null) return;
        Zone = line.Zone;
        Marker = -1; // gleicher Ruckler noch einmal: trotzdem neu setzen, damit der gezoomte Verlauf wieder hinspringt
        Mark(line.Frame);
    }

    [RelayCommand]
    private void ExportHtml() => Export("html", "HTML|*.html", Report.ToHtml, open: true);

    [RelayCommand]
    private void ExportCsv() => Export("csv", "CSV (Excel)|*.csv", Report.ToCsv, open: false);

    private void Export(string ext, string filter, Func<string> text, bool open)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"Gimbo Bench {L.T("Weltenreise", "World tour")} {Report.When:yyyy-MM-dd HH-mm}.{ext}",
            Filter = filter,
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            // mit BOM, damit Excel Umlaute in der CSV richtig liest
            File.WriteAllText(dlg.FileName, text(), new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
            Dialog.Error(ex.Message);
            return;
        }
        if (!open) return;
        try
        {
            Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Dialog.Error(L.T($"Gespeichert unter {dlg.FileName}, aber nicht geöffnet: {ex.Message}", $"Saved to {dlg.FileName}, but not opened: {ex.Message}"));
        }
    }

    private void Refresh()
    {
        var r = Report;
        int z = Zone;
        var st = r.Stats(z);
        var gpu = (Brush)System.Windows.Application.Current.FindResource("GpuBrush");
        var warn = (Brush)System.Windows.Application.Current.FindResource("WarnBrush");
        Filters = [new TourFilter(-1, L.T("Alle Zonen", "All zones"), gpu, z < 0), .. r.Zones.Select((zd, i) => new TourFilter(i, zd.Name, _brushes[i], z == i))];

        // Verlauf der Auswahl
        if (z < 0)
        {
            var spikes = new List<int>();
            for (int i = 0; i < r.Zones.Count; i++) spikes.AddRange(TourReport.StutterIndices(r.Zones[i].Ms).Select(k => k + r.ZoneStart[i]));
            Chart = new TourChartData
            {
                Ms = r.All,
                Segments = [.. r.Zones.Select((zd, i) => new TourSegment(r.ZoneStart[i], r.ZoneStart[i + 1], _brushes[i], zd.Name))],
                Spikes = spikes,
                Report = r,
            };
        }
        else
        {
            var ms = r.Zones[z].Ms;
            Chart = new TourChartData { Ms = ms, Segments = [new TourSegment(0, ms.Length, _brushes[z], r.Zones[z].Name)], Spikes = TourReport.StutterIndices(ms), Report = r, Offset = r.ZoneStart[z] };
        }

        double score = z < 0 ? r.Total : r.Zones[z].Score;
        Kpis =
        [
            new(L.T("PUNKTE", "POINTS"), Fmt.Score(score), z < 0 ? gpu : _brushes[z], L.T("10 000 = so schnell wie der Referenz-PC. Nur in der Referenzeinstellung.", "10,000 = as fast as the reference PC. Only in the reference settings.")),
            new(L.T("FPS IM SCHNITT", "AVG FPS"), Fps(st.AvgFps)),
            new(L.T("1 % TIEF", "1% LOW"), Fps(st.Low1Fps), null, L.T("Bildrate der langsamsten 1 % der Bilder.", "Frame rate of the slowest 1% of frames.")),
            new(L.T("0,1 % TIEF", "0.1% LOW"), Fps(st.Low01Fps), null, L.T("Bildrate der langsamsten 0,1 % der Bilder.", "Frame rate of the slowest 0.1% of frames.")),
            new("P99", Ms(st.P99Ms), null, L.T("99 % der Bilder waren schneller fertig.", "99% of frames were done faster.")),
            new("MAX", Ms(st.MaxMs), null, L.T("Das langsamste Bild.", "The slowest frame.")),
            new(L.T("RUCKLER", "STUTTERS"), Fmt.N0(st.Stutters), warn, L.T("Bilder über 2,5-mal so lang wie üblich und über 20 ms.", "Frames over 2.5 times as long as usual and over 20 ms.")),
            new(L.T("DAUER", "DURATION"), Clock(st.Seconds)),
            new(L.T("BILDER", "FRAMES"), Fmt.N0(st.Frames)),
        ];

        Scenes = [.. r.Scenes(z).Select(s => new TourSceneLine(_brushes[s.Zone], z < 0 ? $"{r.Zones[s.Zone].Name} · {s.Scene}" : s.Scene, Clock(s.Start),
            Fps(s.Stats.AvgFps), Fps(s.Stats.Low1Fps), Ms(s.Stats.P99Ms), Ms(s.Stats.MaxMs), Fmt.N0(s.Stats.Stutters), s.Stats.Stutters > 0))];

        Stutters = [.. r.Stutters(z).Select(s => new TourStutterLine(s.Frame, s.Zone, _brushes[s.Zone], Clock(s.Time), $"{r.Zones[s.Zone].Name}{(s.Scene.Length > 0 ? " · " + s.Scene : "")}",
            Fmt.N1(s.ZoneTime) + " s", Ms(s.Ms), Ms(r.Median[s.Zone]), Fmt.N1(s.Factor) + " ×"))];
        StutterTitle = L.T($"ALLE RUCKLER ({Fmt.N0(Stutters.Count)})", $"ALL STUTTERS ({Fmt.N0(Stutters.Count)})");
        OnPropertyChanged(nameof(HasStutters));

        // Verteilung: 40 Fächer bis etwa zum 1,5-fachen von P99, in Viertel-Millisekunden
        double bin = Math.Max(0.25, Math.Ceiling(st.P99Ms * 1.5 / 40 * 4) / 4);
        Histogram = new TourHistogramData(r.Histogram(z, bin, 40), bin, z < 0 ? gpu : _brushes[z], st.P50Ms, st.P90Ms, st.P99Ms);
        Percentiles = $"P50 {Ms(st.P50Ms)} · P90 {Ms(st.P90Ms)} · P99 {Ms(st.P99Ms)} · Max {Ms(st.MaxMs)}";
    }

    private static Brush BrushOf(string hex)
    {
        try
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
        catch (FormatException)
        {
            return Brushes.SlateGray;
        }
    }

    private static string Fps(double v) => v <= 0 ? "–" : Fmt.N0(v);
    private static string Ms(double v) => v <= 0 ? "–" : Fmt.N1(v) + " ms";
    private static string Clock(double s) => $"{(int)(s / 60)}:{(int)(s % 60):00}";
}

public partial class MainViewModel
{
    /// <summary>Offener Bericht der Weltenreise, sonst null.</summary>
    [ObservableProperty] private TourReportView? _tourReport;

    /// <summary>Bericht öffnen; Parameter: Bild unter der Maus (über die ganze Reise gezählt) oder nichts.</summary>
    [RelayCommand]
    private void OpenTourReport(object? frame)
    {
        if (Tour?.Report is not { All.Length: > 0 } r) return;
        int marker = frame is int f && f >= 0 && f < r.All.Length ? f : -1;
        TourReport = new TourReportView(r, -1, marker);
    }

    /// <summary>Bericht für eine Zone öffnen (Klick in den Verlauf einer Welt).</summary>
    [RelayCommand]
    private void OpenTourZone(object? frame)
    {
        if (Tour?.Report is not { All.Length: > 0 } r || frame is not int f || f < 0 || f >= r.All.Length) return;
        TourReport = new TourReportView(r, r.ZoneOf(f), f);
    }

    [RelayCommand]
    private void CloseTourReport() => TourReport = null;
}
