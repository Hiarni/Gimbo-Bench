using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GimboBench.App.ViewModels;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Util;

namespace GimboBench.App.Controls;

/// <summary>
/// Bildzeiten über den ganzen Lauf: je Bildpunkt-Spalte Schnitt (Linie) und Spitze (Schleier), farbig nach Welt,
/// Hilfslinien bei 60 und 30 FPS und rote Punkte an den Rucklern. Unter der Maus eine Positionslinie mit Detailkarte
/// (Zeit, Zone, Szene, Bildzeit, Ruckler); mit <see cref="Zoomable"/> zoomt das Mausrad, Ziehen verschiebt, Doppelklick zeigt alles.
/// </summary>
public sealed class TourChart : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(nameof(Data), typeof(TourChartData), typeof(TourChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((TourChart)d).ResetView()));

    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(nameof(Labels), typeof(bool), typeof(TourChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZoomableProperty = DependencyProperty.Register(nameof(Zoomable), typeof(bool), typeof(TourChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ClickCommandProperty = DependencyProperty.Register(nameof(ClickCommand), typeof(ICommand), typeof(TourChart),
        new PropertyMetadata(null, (d, _) => ((TourChart)d).UpdateCursor()));

    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(nameof(Marker), typeof(int), typeof(TourChart),
        new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((TourChart)d).ShowMarker()));

    public TourChartData? Data
    {
        get => (TourChartData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <summary>Weltnamen und Hilfslinien beschriften (aus für kleine Verläufe je Welt).</summary>
    public bool Labels
    {
        get => (bool)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    /// <summary>Mausrad zoomt, Ziehen verschiebt, Doppelklick zeigt wieder alles (im Bericht; auf der Seite scrollt das Mausrad die Seite).</summary>
    public bool Zoomable
    {
        get => (bool)GetValue(ZoomableProperty);
        set => SetValue(ZoomableProperty, value);
    }

    /// <summary>Klick ins Diagramm: bekommt das Bild unter der Maus, über die ganze Reise gezählt (<see cref="TourReport.All"/>).</summary>
    public ICommand? ClickCommand
    {
        get => (ICommand?)GetValue(ClickCommandProperty);
        set => SetValue(ClickCommandProperty, value);
    }

    /// <summary>Feste Markierung (Bild über die ganze Reise gezählt, -1 = keine), etwa die Stelle, an der der Bericht geöffnet wurde.</summary>
    public int Marker
    {
        get => (int)GetValue(MarkerProperty);
        set => SetValue(MarkerProperty, value);
    }

    private double? _mouseX;
    private int _v0, _v1;          // sichtbarer Ausschnitt [v0, v1) in Bildern dieser Reihe
    private Point? _dragFrom;
    private int _dragV0;
    private bool _dragged;
    private TourChartData? _scaleFor;   // Maßstab nur bei neuen Daten rechnen, nicht bei jeder Mausbewegung
    private double _p995;

    public TourChart()
    {
        Focusable = false;
        UpdateCursor();
    }

    private int Count => Data?.Ms.Length ?? 0;

    private void ResetView()
    {
        _v0 = 0;
        _v1 = Count;
        InvalidateVisual();
    }

    /// <summary>Liegt die Markierung außerhalb des gezoomten Ausschnitts, den Ausschnitt mit gleicher Breite darauf mittig setzen.</summary>
    private void ShowMarker()
    {
        int m = Marker - (Data?.Offset ?? 0);
        var (v0, v1) = View();
        if (Marker < 0 || m < 0 || m >= Count || (m >= v0 && m < v1)) return;
        int span = v1 - v0;
        _v0 = Math.Clamp(m - span / 2, 0, Count - span);
        _v1 = _v0 + span;
    }

    private void UpdateCursor() => Cursor = ClickCommand != null ? Cursors.Hand : Zoomable ? Cursors.Cross : null;

    /// <summary>Gültiger Ausschnitt (nach neuen Daten oder Größenänderung).</summary>
    private (int V0, int V1) View()
    {
        int n = Count;
        if (_v1 <= _v0 || _v1 > n || _v0 < 0) return (0, n);
        return (_v0, _v1);
    }

    /// <summary>Bilder unter der Spalte x: von, bis (einschließlich).</summary>
    private (int I0, int I1) Column(double x, double w, int v0, int v1)
    {
        int span = v1 - v0;
        // nächstliegendes Bild (gezoomt trifft die Maus so den Punkt, auf dem sie steht), Spalten ohne Überlappung
        int i0 = Math.Clamp(v0 + (int)Math.Round(x / w * (span - 1)), v0, v1 - 1);
        // letzte Spalte nimmt den Rest (bei gebrochener Breite, z. B. 1400,8 px bei 125 %, fehlte sonst das letzte Bild)
        int i1 = x + 1 >= w ? v1 - 1 : Math.Clamp(v0 + (int)Math.Round((x + 1) / w * (span - 1)) - 1, i0, v1 - 1);
        return (i0, i1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var d = Data;
        if (w <= 4 || h <= 4 || d is null || d.Ms.Length < 2) return;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        var (v0, v1) = View();
        if (v1 - v0 < 2) (v0, v1) = (0, d.Ms.Length);
        int span = v1 - v0;

        double top = Labels ? 22 : 2, bottom = h - (Labels ? 4 : 1);
        // Maßstab nach den üblichen Bildzeiten der ganzen Reihe (bleibt beim Zoomen gleich), nicht nach dem größten Ruckler:
        // Ausreißer stoßen oben an und sind rot markiert
        if (_scaleFor != d)
        {
            var sorted = d.Ms.OrderBy(x => x).ToArray();
            _p995 = sorted[(int)Math.Min(sorted.Length - 1, sorted.Length * 0.995)];
            _scaleFor = d;
        }
        double p995 = _p995;
        double max = Math.Max(Labels ? 30 : 25, Math.Ceiling(p995 * 1.45 / 5) * 5);
        double Y(double ms) => bottom - Math.Min(1, ms / max) * (bottom - top);
        double X(int i) => (double)(i - v0) / (span - 1) * w;

        // Hilfslinien bei 60 und 30 FPS
        var guide = Paint.Pen(new SolidColorBrush(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF)), 1);
        var dim = Paint.Frozen(new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)));
        var tags = new List<(double Y, string Text)>();
        foreach (var (ms, label) in new[] { (1000 / 60.0, "60 FPS"), (1000 / 30.0, "30 FPS") })
        {
            if (ms > max) continue;
            double y = Math.Round(Y(ms)) + 0.5;
            dc.DrawLine(guide, new Point(0, y), new Point(w, y));
            if (Labels) tags.Add((y, $"{label} · {Fmt.N1(ms)} ms"));
        }

        // je Welt: Schleier für die Spitzen, Linie für den Schnitt
        foreach (var seg in d.Segments)
        {
            int a = Math.Max(seg.Start, v0), e = Math.Min(seg.End, v1);
            if (e <= a) continue; // Welt ohne Bilder oder außerhalb des Ausschnitts
            var c = Paint.ColorOf(seg.Color);
            var area = new StreamGeometry();
            var line = new StreamGeometry();
            using (var ga = area.Open())
            using (var gl = line.Open())
            {
                bool first = true;
                var ups = new List<Point>();
                int x0 = (int)Math.Floor(X(a)), x1 = (int)Math.Ceiling(X(e - 1));
                for (int x = Math.Max(0, x0); x <= Math.Min((int)w, x1); x++)
                {
                    var (i0, i1) = Column(x, w, v0, v1);
                    i0 = Math.Clamp(i0, a, e - 1);
                    i1 = Math.Clamp(i1, i0, e - 1);
                    double sum = 0, hi = 0;
                    for (int i = i0; i <= i1; i++)
                    {
                        sum += d.Ms[i];
                        hi = Math.Max(hi, d.Ms[i]);
                    }
                    var p = new Point(x, Y(sum / (i1 - i0 + 1)));
                    ups.Add(new Point(x, Y(hi)));
                    if (first)
                    {
                        gl.BeginFigure(p, false, false);
                        ga.BeginFigure(new Point(x, bottom), true, true);
                        first = false;
                    }
                    else gl.LineTo(p, true, true);
                }
                foreach (var u in ups) ga.LineTo(u, true, false);
                if (ups.Count > 0) ga.LineTo(new Point(ups[^1].X, bottom), true, false);
            }
            area.Freeze();
            line.Freeze();
            var fill = new LinearGradientBrush(Paint.WithAlpha(c, 0x55), Paint.WithAlpha(c, 0x08), 90);
            fill.Freeze();
            dc.DrawGeometry(fill, null, area);
            dc.DrawGeometry(null, Paint.Pen(new SolidColorBrush(c), 1.6), line);

            if (Labels && seg.Label.Length > 0)
            {
                double sx = Math.Max(0, X(a));
                var t = Paint.Text(seg.Label.ToUpperInvariant(), 10.5, Paint.Frozen(new SolidColorBrush(c)), this, Paint.Num);
                dc.DrawRectangle(Paint.Frozen(new SolidColorBrush(c)), null, new Rect(sx + (a == 0 ? 0 : 2), 4, 3, 13));
                dc.DrawText(t, new Point(sx + (a == 0 ? 8 : 10), 3));
                if (a > 0 && a == seg.Start)
                    dc.DrawLine(Paint.Pen(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1), new Point(Math.Round(sx) + 0.5, top - 4), new Point(Math.Round(sx) + 0.5, bottom));
            }
        }

        // Beschriftung der Hilfslinien über den Kurven
        foreach (var (y, text) in tags)
        {
            var t = Paint.Text(text, 10, dim, this);
            dc.DrawRoundedRectangle(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0xD8, 0x0C, 0x0E, 0x14))), null, new Rect(w - t.Width - 12, y - t.Height / 2 - 2, t.Width + 8, t.Height + 4), 4, 4);
            dc.DrawText(t, new Point(w - t.Width - 8, y - t.Height / 2));
        }

        // Ruckler
        var red = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71)));
        var halo = Paint.Frozen(new SolidColorBrush(Color.FromArgb(0x40, 0xF8, 0x71, 0x71)));
        foreach (var i in d.Spikes)
        {
            if (i < v0 || i >= v1) continue;
            var p = new Point(X(i), Y(d.Ms[i]));
            dc.DrawEllipse(halo, null, p, Labels ? 6 : 4.5, Labels ? 6 : 4.5);
            dc.DrawEllipse(red, null, p, Labels ? 2.8 : 2.2, Labels ? 2.8 : 2.2);
        }

        // feste Markierung (Stelle, an der der Bericht geöffnet wurde)
        int mark = Marker - d.Offset;
        if (Marker >= 0 && mark >= v0 && mark < v1)
        {
            double mx = Math.Round(X(mark)) + 0.5;
            dc.DrawLine(Paint.Pen(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0xB0, 0x8B, 0x5C, 0xF6))), 2), new Point(mx, top - 4), new Point(mx, bottom));
        }

        if (_mouseX is { } mouse && mouse >= 0 && mouse <= w) DrawHover(dc, d, mouse, w, top, bottom, v0, v1, Y);
        dc.Pop();
    }

    /// <summary>Positionslinie, Punkt auf der Kurve und Detailkarte zur Spalte unter der Maus.</summary>
    private void DrawHover(DrawingContext dc, TourChartData d, double mouse, double w, double top, double bottom, int v0, int v1, Func<double, double> Y)
    {
        var (i0, i1) = Column(Math.Floor(mouse), w, v0, v1);
        double sum = 0, hi = 0;
        int peak = i0;
        for (int i = i0; i <= i1; i++)
        {
            sum += d.Ms[i];
            if (d.Ms[i] > hi)
            {
                hi = d.Ms[i];
                peak = i;
            }
        }
        int count = i1 - i0 + 1;
        double avg = sum / count;
        var seg = d.Segments.FirstOrDefault(s => peak >= s.Start && peak < s.End);
        var color = Paint.ColorOf(seg?.Color);
        double x = Math.Round(mouse) + 0.5;

        var line = new Pen(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0xC0, 0xF2, 0xF4, 0xF8))), 1) { DashStyle = new DashStyle([3, 3], 0) };
        line.Freeze();
        dc.DrawLine(line, new Point(x, top - 4), new Point(x, bottom));
        dc.DrawEllipse(Paint.Frozen(new SolidColorBrush(color)), new Pen(Brushes.White, 1.5), new Point(x, Y(avg)), 4, 4);

        // Text der Karte
        var r = d.Report;
        int g = d.Offset + peak;
        bool hasReport = r != null && g < r.All.Length;
        int zone = hasReport ? r!.ZoneOf(g) : -1;
        string where = hasReport ? r!.Zones[zone].Name + (r.SceneOf(g) is { Length: > 0 } sc ? " · " + sc : "") : seg?.Label ?? "";
        string when = hasReport ? $"{Clock(r!.Time[g])} · {Fmt.N1(r.ZoneTime(g))} s {L.T("in der Zone", "in zone")}" : "";
        string value = count == 1
            ? L.T($"Bildzeit {Fmt.N1(avg)} ms · {Fmt.N0(1000 / avg)} FPS", $"Frame time {Fmt.N1(avg)} ms · {Fmt.N0(1000 / avg)} FPS")
            : L.T($"Ø {Fmt.N1(avg)} ms ({Fmt.N0(1000 / avg)} FPS) · Spitze {Fmt.N1(hi)} ms", $"Avg {Fmt.N1(avg)} ms ({Fmt.N0(1000 / avg)} FPS) · peak {Fmt.N1(hi)} ms");
        string frames = count == 1 ? L.T($"Bild {Fmt.N0(g + 1)}", $"Frame {Fmt.N0(g + 1)}") : L.T($"{Fmt.N0(count)} Bilder in dieser Spalte", $"{Fmt.N0(count)} frames in this column");
        string? stutter = null;
        if (hasReport && TourReport.IsStutter(hi, r!.Median[zone]))
            stutter = L.T($"Ruckler: {Fmt.N0(hi)} ms, {Fmt.N1(hi / r.Median[zone])} × so lang wie üblich", $"Stutter: {Fmt.N0(hi)} ms, {Fmt.N1(hi / r.Median[zone])} × as long as usual");
        string hint = Zoomable ? L.T("Mausrad: Zoom · Ziehen: verschieben · Doppelklick: alles", "Wheel: zoom · drag: pan · double-click: all")
            : ClickCommand != null ? L.T("Klick: genauer Bericht an dieser Stelle", "Click: detailed report at this point") : "";

        var t1 = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF8)));
        var t2 = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0xAE, 0xB5, 0xC6)));
        var t3 = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0x71, 0x7A, 0x92)));
        var redText = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71)));
        var lines = new List<FormattedText>();
        bool compact = !Labels || ActualHeight < 120;
        if (compact)
        {
            // kleine Verläufe: eine Zeile, damit die Karte nicht über den Rand ragt
            string text = (hasReport ? Clock(r!.ZoneTime(g)) + " · " + (r.SceneOf(g) is { Length: > 0 } s ? s + " · " : "") : "") + Fmt.N1(hi) + " ms" + (stutter != null ? " · " + L.T("Ruckler", "stutter") : "");
            lines.Add(Paint.Text(text, 11, stutter != null ? redText : t1, this));
        }
        else
        {
            var head = Paint.Text(where, 12.5, Paint.Frozen(new SolidColorBrush(color)), this);
            head.SetFontWeight(FontWeights.SemiBold);
            lines.Add(head);
            if (when.Length > 0) lines.Add(Paint.Text(when, 12, t2, this));
            lines.Add(Paint.Text(value, 12, t1, this));
            lines.Add(Paint.Text(frames, 11.5, t3, this));
            if (stutter != null) lines.Add(Paint.Text(stutter, 12, redText, this));
            if (hint.Length > 0) lines.Add(Paint.Text(hint, 11, t3, this));
        }

        double pad = compact ? 6 : 10, gap = compact ? 0 : 3;
        double cw = lines.Max(l => l.Width) + pad * 2, ch = lines.Sum(l => l.Height) + gap * (lines.Count - 1) + pad * 2 - (compact ? 2 : 0);
        double cx = x + 12 + cw <= w ? x + 12 : Math.Max(0, x - 12 - cw);
        double cy = compact ? Math.Max(0, top) : top + 2;
        dc.DrawRoundedRectangle(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0xF2, 0x1A, 0x1E, 0x2A))), Paint.Pen(Paint.Frozen(new SolidColorBrush(Color.FromRgb(0x2C, 0x33, 0x46))), 1), new Rect(cx, cy, cw, ch), 8, 8);
        double ty = cy + pad - (compact ? 1 : 0);
        foreach (var l in lines)
        {
            dc.DrawText(l, new Point(cx + pad, ty));
            ty += l.Height + gap;
        }
    }

    /// <summary>Für Bildschirmfotos: Positionslinie und Karte an Stelle x zeigen, als stünde die Maus dort.</summary>
    internal void PreviewAt(double x)
    {
        _mouseX = x;
        InvalidateVisual();
    }

    private static string Clock(double seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);
        _mouseX = p.X;
        if (_dragFrom is { } f0 && Math.Abs(p.X - f0.X) > 3) _dragged = true; // Ziehen ist kein Klick, auch auf der Seite
        if (_dragFrom is { } from && Zoomable && e.LeftButton == MouseButtonState.Pressed)
        {
            double dx = p.X - from.X;
            var (v0, v1) = View();
            int span = v1 - v0;
            int shift = (int)Math.Round(-dx / Math.Max(1, ActualWidth) * span);
            _v0 = Math.Clamp(_dragV0 + shift, 0, Count - span);
            _v1 = _v0 + span;
        }
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _mouseX = null;
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Zoomable || Count < 2 || ActualWidth <= 0) return; // auf der Seite scrollt das Mausrad weiter die Seite
        var (v0, v1) = View();
        double f = Math.Clamp(e.GetPosition(this).X / ActualWidth, 0, 1);
        double center = v0 + f * (v1 - v0);
        int span = (int)Math.Round((v1 - v0) * (e.Delta > 0 ? 0.8 : 1.25));
        span = Math.Clamp(span, Math.Min(60, Count), Count);
        if (span == v1 - v0) return; // schon ganz drin oder draußen: das Rad scrollt weiter den Bericht
        _v0 = Math.Clamp((int)Math.Round(center - f * span), 0, Count - span);
        _v1 = _v0 + span;
        e.Handled = true;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ClickCount == 2 && Zoomable)
        {
            ResetView();
            e.Handled = true;
            return;
        }
        _dragFrom = e.GetPosition(this);
        _dragV0 = View().V0;
        _dragged = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragFrom = null;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        bool click = _dragFrom != null && !_dragged;
        _dragFrom = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (!click || Data is not { } d || d.Ms.Length < 2 || ActualWidth <= 0) return;
        var (v0, v1) = View();
        var (i0, i1) = Column(Math.Floor(Math.Clamp(e.GetPosition(this).X, 0, ActualWidth)), ActualWidth, v0, v1);
        // das Spitzenbild der Spalte, wie es die Karte zeigt (sonst landet ein Klick auf einen Ruckler daneben)
        int frame = d.Offset + Enumerable.Range(i0, i1 - i0 + 1).MaxBy(i => d.Ms[i]);
        if (ClickCommand?.CanExecute(frame) == true) ClickCommand.Execute(frame);
        e.Handled = true;
    }
}

/// <summary>Daten für <see cref="TourHistogram"/>: Häufigkeit je Stufe von <see cref="BinMs"/> ms (das letzte Fach nimmt alles darüber auf).</summary>
public sealed record TourHistogramData(int[] Bins, double BinMs, Brush Color, double P50, double P90, double P99);

/// <summary>Verteilung der Bildzeiten als Säulen mit P50, P90 und P99; unter der Maus Bereich, Anzahl und Anteil.</summary>
public sealed class TourHistogram : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(nameof(Data), typeof(TourHistogramData), typeof(TourHistogram),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public TourHistogramData? Data
    {
        get => (TourHistogramData?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    private double? _mouseX;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var d = Data;
        if (w <= 20 || h <= 40 || d is null || d.Bins.Length == 0) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // auch zwischen den Säulen Mausereignisse bekommen
        double top = 18, bottom = h - 18, bw = w / d.Bins.Length;
        int max = Math.Max(1, d.Bins.Max());
        long total = Math.Max(1, d.Bins.Sum(x => (long)x));
        var c = Paint.ColorOf(d.Color);
        var fill = Paint.Frozen(new SolidColorBrush(Paint.WithAlpha(c, 0xC0)));
        var hot = Paint.Frozen(new SolidColorBrush(c));
        int over = _mouseX is { } mx ? Math.Clamp((int)(mx / bw), 0, d.Bins.Length - 1) : -1;
        for (int b = 0; b < d.Bins.Length; b++)
        {
            double bh = (double)d.Bins[b] / max * (bottom - top);
            if (bh > 0) dc.DrawRoundedRectangle(b == over ? hot : fill, null, new Rect(b * bw + 1, bottom - bh, Math.Max(1, bw - 2), bh), 2, 2);
        }
        var t3 = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0x71, 0x7A, 0x92)));
        var t1 = Paint.Frozen(new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF8)));
        var axis = new[] { (0.0, "0 ms"), (d.Bins.Length / 2.0, $"{Fmt.N0(d.Bins.Length / 2.0 * d.BinMs)} ms"), (d.Bins.Length, $"≥ {Fmt.N0((d.Bins.Length - 1) * d.BinMs)} ms") };
        foreach (var (b, text) in axis)
        {
            var t = Paint.Text(text, 10.5, t3, this);
            double x = b * bw - (b == 0 ? 0 : b >= d.Bins.Length ? t.Width : t.Width / 2);
            dc.DrawText(t, new Point(x, bottom + 3));
        }
        // P50, P90, P99 als gestrichelte Linien
        var dash = new Pen(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0x90, 0xF2, 0xF4, 0xF8))), 1) { DashStyle = new DashStyle([3, 3], 0) };
        dash.Freeze();
        double lastRight = -100;
        foreach (var (ms, label) in new[] { (d.P50, "P50"), (d.P90, "P90"), (d.P99, "P99") })
        {
            if (ms <= 0) continue;
            double x = Math.Min(w - 1, ms / d.BinMs * bw);
            dc.DrawLine(dash, new Point(Math.Round(x) + 0.5, top), new Point(Math.Round(x) + 0.5, bottom));
            var t = Paint.Text(label, 10.5, t3, this);
            double tx = Math.Clamp(x - t.Width / 2, Math.Max(0, lastRight + 4), w - t.Width);
            dc.DrawText(t, new Point(tx, 0));
            lastRight = tx + t.Width;
        }
        if (over >= 0)
        {
            string range = over == d.Bins.Length - 1 ? $"≥ {Fmt.N0(over * d.BinMs)} ms" : $"{Fmt.N0(over * d.BinMs)}–{Fmt.N0((over + 1) * d.BinMs)} ms";
            var t = Paint.Text($"{range}: {Fmt.N0(d.Bins[over])} {L.T("Bilder", "frames")} ({Fmt.N1(100.0 * d.Bins[over] / total)} %)", 11.5, t1, this);
            double x = Math.Clamp(over * bw + bw / 2 - t.Width / 2 - 8, 0, w - t.Width - 16);
            dc.DrawRoundedRectangle(Paint.Frozen(new SolidColorBrush(Color.FromArgb(0xF2, 0x1A, 0x1E, 0x2A))), Paint.Pen(Paint.Frozen(new SolidColorBrush(Color.FromRgb(0x2C, 0x33, 0x46))), 1), new Rect(x, top + 2, t.Width + 16, t.Height + 8), 6, 6);
            dc.DrawText(t, new Point(x + 8, top + 6));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouseX = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _mouseX = null;
        InvalidateVisual();
    }
}
