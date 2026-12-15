using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace GimboBench.App.Controls;

internal static class Paint
{
    public static readonly Typeface Num = new(new FontFamily("Bahnschrift"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    public static readonly Typeface Ui = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public static Brush Frozen(Brush b)
    {
        if (b.CanFreeze) b.Freeze();
        return b;
    }

    public static Pen Pen(Brush b, double w)
    {
        var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }

    public static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    public static FormattedText Text(string s, double size, Brush b, Visual v, Typeface? face = null) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face ?? Ui, size, b, VisualTreeHelper.GetDpi(v).PixelsPerDip);

    public static Color ColorOf(Brush? b) => b is SolidColorBrush s ? s.Color : Color.FromRgb(0x4F, 0x8B, 0xEF);
}

/// <summary>Großer Ring für die Punktzahl: Spur, Verlauf von Lila über Blau nach Petrol, weiches Leuchten am Ende.</summary>
public sealed class ScoreRing : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(nameof(Fraction), typeof(double), typeof(ScoreRing),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(nameof(Thickness), typeof(double), typeof(ScoreRing),
        new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(ScoreRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Anteil des Rings, 0 … 1.</summary>
    public double Fraction
    {
        get => (double)GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// <summary>Farbe des Rings (leer = Gimbo-Verlauf).</summary>
    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    private const double Start = 135, Sweep = 270;

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        double t = Thickness;
        double r = (size - t) / 2 - 6;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        var track = Paint.Pen(new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)), t);
        dc.DrawGeometry(null, track, Arc(c, r, Start, Sweep));
        // Teilstriche
        var tick = Paint.Pen(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 1.2);
        for (int i = 0; i <= 10 && r - t / 2 - 14 > 2; i++) // kleine Ringe: kein Platz, sonst kreuzen sich die Striche in der Mitte
        {
            double a = (Start + Sweep * i / 10) * Math.PI / 180;
            var p1 = new Point(c.X + Math.Cos(a) * (r - t / 2 - 6), c.Y + Math.Sin(a) * (r - t / 2 - 6));
            var p2 = new Point(c.X + Math.Cos(a) * (r - t / 2 - (i % 5 == 0 ? 14 : 10)), c.Y + Math.Sin(a) * (r - t / 2 - (i % 5 == 0 ? 14 : 10)));
            dc.DrawLine(tick, p1, p2);
        }
        double f = Math.Clamp(Fraction, 0, 1);
        if (f <= 0.001) return;
        Brush brush = Brush ?? new LinearGradientBrush(
            [new GradientStop(Color.FromRgb(0x7C, 0x4D, 0xDB), 0), new GradientStop(Color.FromRgb(0x4F, 0x8B, 0xEF), 0.55), new GradientStop(Color.FromRgb(0x19, 0xB3, 0xC4), 1)],
            new Point(0, 1), new Point(1, 0));
        var arc = Arc(c, r, Start, Sweep * f);
        // Leuchten: breiter, durchsichtiger Strich darunter
        var glowBrush = brush.CloneCurrentValue();
        glowBrush.Opacity = 0.22;
        dc.DrawGeometry(null, Paint.Pen(glowBrush, t * 2.2), arc);
        dc.DrawGeometry(null, Paint.Pen(brush, t), arc);
        // heller Punkt am Ende
        double ea = (Start + Sweep * f) * Math.PI / 180;
        var end = new Point(c.X + Math.Cos(ea) * r, c.Y + Math.Sin(ea) * r);
        dc.DrawEllipse(Brushes.White, null, end, t * 0.28, t * 0.28);
    }

    private static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        sweepDeg = Math.Min(sweepDeg, 359.99);
        double a0 = startDeg * Math.PI / 180, a1 = (startDeg + sweepDeg) * Math.PI / 180;
        var p0 = new Point(c.X + Math.Cos(a0) * r, c.Y + Math.Sin(a0) * r);
        var p1 = new Point(c.X + Math.Cos(a1) * r, c.Y + Math.Sin(a1) * r);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p0, false, false);
            ctx.ArcTo(p1, new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, true);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>Waagrechter Balken mit Anteil (z. B. Punktzahl im Vergleich zum Referenz-PC). Über 1 wird der Rest heller gezeichnet.</summary>
public sealed class Meter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(Meter),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Meter),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MarkProperty = DependencyProperty.Register(nameof(Mark), typeof(double), typeof(Meter),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>0 … 1 (Anteil an der Breite).</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Senkrechte Markierung (z. B. Referenz-PC), 0 … 1; NaN = keine.</summary>
    public double Mark
    {
        get => (double)GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        double r = h / 2;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF)), null, new Rect(0, 0, w, h), r, r);
        double v = Math.Clamp(Value, 0, 1);
        if (v > 0)
        {
            // ein Verlauf (z. B. AccentGrad) bleibt einer; eine Vollfarbe läuft von halbdurchsichtig nach voll
            Brush g = Fill is GradientBrush grad ? grad : new LinearGradientBrush(Paint.WithAlpha(Paint.ColorOf(Fill), 0x99), Paint.ColorOf(Fill), 0);
            dc.DrawRoundedRectangle(g, null, new Rect(0, 0, Math.Max(h, w * v), h), r, r);
        }
        if (!double.IsNaN(Mark))
        {
            double x = Math.Round(w * Math.Clamp(Mark, 0, 1)) + 0.5;
            dc.DrawLine(Paint.Pen(new SolidColorBrush(Color.FromArgb(0xA0, 0xFF, 0xFF, 0xFF)), 1.5), new Point(x, -3), new Point(x, h + 3));
        }
    }
}

/// <summary>Verlaufskurve mit Fläche darunter (Live-Werte, Bildzeiten, Sensoren). Optional zweite Kurve und Gitterlinien.</summary>
public sealed class LineChart : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(nameof(Values), typeof(IReadOnlyList<double>), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Values2Property = DependencyProperty.Register(nameof(Values2), typeof(IReadOnlyList<double>), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(LineChart),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Stroke2Property = DependencyProperty.Register(nameof(Stroke2), typeof(Brush), typeof(LineChart),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxProperty = DependencyProperty.Register(nameof(Max), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Max2Property = DependencyProperty.Register(nameof(Max2), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridProperty = DependencyProperty.Register(nameof(Grid), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(nameof(Capacity), typeof(int), typeof(LineChart),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IReadOnlyList<double>? Values2
    {
        get => (IReadOnlyList<double>?)GetValue(Values2Property);
        set => SetValue(Values2Property, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public Brush Stroke2
    {
        get => (Brush)GetValue(Stroke2Property);
        set => SetValue(Stroke2Property, value);
    }

    public double Max
    {
        get => (double)GetValue(MaxProperty);
        set => SetValue(MaxProperty, value);
    }

    public double Max2
    {
        get => (double)GetValue(Max2Property);
        set => SetValue(Max2Property, value);
    }

    public bool Grid
    {
        get => (bool)GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    /// <summary>Feste Anzahl Punkte über die Breite (Live-Kurven laufen dann von rechts herein); 0 = alle Werte über die ganze Breite.</summary>
    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    public static readonly DependencyProperty Unit2Property = DependencyProperty.Register(nameof(Unit2), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Label2Property = DependencyProperty.Register(nameof(Label2), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StepSecondsProperty = DependencyProperty.Register(nameof(StepSeconds), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Einheit der zweiten Kurve (sonst die der ersten).</summary>
    public string Unit2
    {
        get => (string)GetValue(Unit2Property);
        set => SetValue(Unit2Property, value);
    }

    /// <summary>Name der Kurve im Hinweis beim Überfahren.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Label2
    {
        get => (string)GetValue(Label2Property);
        set => SetValue(Label2Property, value);
    }

    /// <summary>Sekunden zwischen zwei Punkten. Größer 0: Zeitangabe im Hinweis („vor 42 s“ bei Live-Verläufen mit Capacity, sonst „bei 12 s“).</summary>
    public double StepSeconds
    {
        get => (double)GetValue(StepSecondsProperty);
        set => SetValue(StepSecondsProperty, value);
    }

    // ---------------- Überfahren mit der Maus: Fadenkreuz mit Werten ----------------

    private double _hoverX = double.NaN;

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverX = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverX = double.NaN;
        InvalidateVisual();
    }

    /// <summary>Lage der Punkte wie in <see cref="Draw"/>: erster x-Wert und Abstand.</summary>
    private (double X0, double Step, double Max) Layout(IReadOnlyList<double> values, double fixedMax, double w)
    {
        int n = values.Count;
        double max = fixedMax;
        if (double.IsNaN(max))
        {
            max = 0;
            for (int i = 0; i < n; i++)
                if (double.IsFinite(values[i])) max = Math.Max(max, values[i]);
            max = max <= 0 ? 1 : NiceMax(max * 1.1);
        }
        int cap = Capacity > 0 ? Math.Max(Capacity, n) : n;
        double step = w / (cap - 1);
        return (w - (n - 1) * step, step, max);
    }

    private void DrawHover(DrawingContext dc, double w, double h)
    {
        if (double.IsNaN(_hoverX) || Values is not { Count: >= 2 } v1) return;
        var (x0, step, max) = Layout(v1, Max, w);
        int i = (int)Math.Round((_hoverX - x0) / step);
        if (i < 0 || i >= v1.Count) return; // fehlende Werte der ersten Kurve überspringt Point1, die zweite zeigt ihren trotzdem
        double x = Math.Round(x0 + i * step) + 0.5;
        dc.DrawLine(Paint.Pen(new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), 1), new Point(x, 0), new Point(x, h));

        var lines = new List<(string Text, Brush Dot)>();
        void Point1(IReadOnlyList<double> vals, double fixedMax, Brush stroke, string label, string unit)
        {
            var (vx0, vstep, vmax) = Layout(vals, fixedMax, w);
            int j = (int)Math.Round((x - vx0) / vstep);
            if (j < 0 || j >= vals.Count || !double.IsFinite(vals[j])) return;
            var p = new Point(vx0 + j * vstep, h - 1 - (h - 3) * Math.Clamp(vals[j] / vmax, 0, 1));
            dc.DrawEllipse(Brushes.White, Paint.Pen(stroke, 2), p, 3.5, 3.5);
            var t = (label.Length > 0 ? label + "  " : "") + Fmt(vals[j]) + (unit.Length > 0 ? " " + unit : "");
            lines.Add((t, stroke));
        }
        Point1(v1, Max, Stroke, Label, Unit);
        if (Values2 is { Count: >= 2 } v2) Point1(v2, Max2, Stroke2, Label2, Unit2.Length > 0 ? Unit2 : Unit);
        if (lines.Count == 0) return;

        string? when = null;
        if (StepSeconds > 0)
        {
            double sec = Capacity > 0 ? (v1.Count - 1 - i) * StepSeconds : i * StepSeconds;
            when = Capacity > 0
                ? (sec < 0.5 ? Core.Util.L.T("jetzt", "now") : Core.Util.L.T($"vor {Dur(sec)}", $"{Dur(sec)} ago"))
                : Core.Util.L.T($"bei {Dur(sec)}", $"at {Dur(sec)}");
        }

        // Kästchen mit den Werten neben dem Strich, innerhalb des Diagramms
        var white = new SolidColorBrush(Color.FromRgb(0xF2, 0xF4, 0xF8));
        var grey = new SolidColorBrush(Color.FromRgb(0xAE, 0xB5, 0xC6));
        var texts = lines.Select(l => Paint.Text(l.Text, 11.5, white, this)).ToList();
        var head = when != null ? Paint.Text(when, 10.5, grey, this) : null;
        double bw = Math.Max(texts.Max(t => t.Width) + 16, head?.Width ?? 0) + 12;
        double lh = 16, bh = 8 + (head != null ? 15 : 0) + lh * texts.Count;
        double bx = x + 10 + bw > w ? x - 10 - bw : x + 10;
        double by = 4;
        if (bh > h - 4) by = 0;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xEE, 0x1A, 0x1E, 0x2A)), Paint.Pen(new SolidColorBrush(Color.FromRgb(0x2C, 0x33, 0x46)), 1),
            new Rect(bx, by, bw, bh), 6, 6);
        double ty = by + 4;
        if (head != null)
        {
            dc.DrawText(head, new Point(bx + 8, ty));
            ty += 15;
        }
        for (int k = 0; k < texts.Count; k++)
        {
            dc.DrawEllipse(lines[k].Dot, null, new Point(bx + 11, ty + lh / 2 - 0.5), 3, 3);
            dc.DrawText(texts[k], new Point(bx + 19, ty + (lh - texts[k].Height) / 2));
            ty += lh;
        }
    }

    private static string Dur(double s) => s >= 90 ? $"{s / 60:0.#} min" : $"{s:0} s";

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 2 || h <= 2) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // ganze Fläche reagiert auf die Maus
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        if (Grid)
        {
            var gp = Paint.Pen(new SolidColorBrush(Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF)), 1);
            for (int i = 1; i < 4; i++)
            {
                double y = Math.Round(h * i / 4) + 0.5;
                dc.DrawLine(gp, new Point(0, y), new Point(w, y));
            }
        }
        double max1 = Draw(dc, Values, Stroke, Max, w, h, true);
        Draw(dc, Values2, Stroke2, Max2, w, h, false);
        if (Grid && max1 > 0 && Unit.Length > 0)
        {
            var t = Paint.Text(Fmt(max1) + " " + Unit, 10.5, new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)), this);
            dc.DrawText(t, new Point(w - t.Width - 4, 2));
        }
        DrawHover(dc, w, h);
        dc.Pop();
    }

    private static string Fmt(double v) => v >= 100 ? v.ToString("N0", Core.Util.L.Culture) : v >= 10 ? v.ToString("0.#", Core.Util.L.Culture) : v.ToString("0.##", Core.Util.L.Culture);

    private double Draw(DrawingContext dc, IReadOnlyList<double>? values, Brush stroke, double fixedMax, double w, double h, bool fill)
    {
        if (values is null || values.Count < 2) return 0;
        int n = values.Count;
        // dieselbe Lage wie beim Überfahren, sonst säße das Fadenkreuz neben der Linie
        var (x0, step, max) = Layout(values, fixedMax, w);
        bool any = false;
        var g = new StreamGeometry();
        var area = new StreamGeometry();
        using (var c = g.Open())
        using (var a = area.Open())
        {
            bool started = false;
            var last = default(Point);
            for (int i = 0; i < n; i++)
            {
                var v = values[i];
                if (!double.IsFinite(v))
                {
                    // Lücke: Linie und Fläche hier beenden, statt quer über den fehlenden Abschnitt zu ziehen
                    if (started) a.LineTo(new Point(last.X, h), false, false);
                    started = false;
                    continue;
                }
                var p = new Point(x0 + i * step, h - 1 - (h - 3) * Math.Clamp(v / max, 0, 1));
                if (!started)
                {
                    c.BeginFigure(p, false, false);
                    a.BeginFigure(new Point(p.X, h), true, true);
                    a.LineTo(p, false, false);
                    started = true;
                }
                else
                {
                    c.LineTo(p, true, true);
                    a.LineTo(p, false, false);
                }
                last = p;
                any = true;
            }
            // Fläche am letzten vorhandenen Punkt schließen (fehlt der letzte Wert, liefe sie sonst schräg zurück)
            if (started) a.LineTo(new Point(last.X, h), false, false);
        }
        g.Freeze();
        area.Freeze();
        var col = Paint.ColorOf(stroke);
        if (fill)
        {
            var fb = new LinearGradientBrush(Paint.WithAlpha(col, 0x55), Paint.WithAlpha(col, 0x00), 90);
            dc.DrawGeometry(fb, null, area);
        }
        dc.DrawGeometry(null, Paint.Pen(stroke, 1.8), g);
        return any ? max : 0; // ohne einen echten Wert keine Skala („1 GHz“ über leerem Diagramm)
    }

    public static double NiceMax(double v)
    {
        double p = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1, 1.2, 1.5, 2, 2.5, 3, 4, 5, 6, 8, 10 })
            if (m * p >= v) return m * p;
        return 10 * p;
    }
}

/// <summary>Latenz je Datenmenge (logarithmische Achse) mit Beschriftung der Cache-Stufen.</summary>
public sealed class CacheChart : FrameworkElement
{
    private static string SizeText(double bytes, string format) =>
        bytes >= 1 << 20 ? (bytes / (1 << 20)).ToString(format, CultureInfo.CurrentCulture) + " MB" : (bytes / 1024).ToString(format, CultureInfo.CurrentCulture) + " KB";

    public static readonly DependencyProperty SizesProperty = DependencyProperty.Register(nameof(Sizes), typeof(IReadOnlyList<double>), typeof(CacheChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LatencyProperty = DependencyProperty.Register(nameof(Latency), typeof(IReadOnlyList<double>), typeof(CacheChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Sizes
    {
        get => (IReadOnlyList<double>?)GetValue(SizesProperty);
        set => SetValue(SizesProperty, value);
    }

    public IReadOnlyList<double>? Latency
    {
        get => (IReadOnlyList<double>?)GetValue(LatencyProperty);
        set => SetValue(LatencyProperty, value);
    }

    private double _hoverX = double.NaN;

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverX = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverX = double.NaN;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Math.Max(0, w), Math.Max(0, h)));
        var sizes = Sizes;
        var lat = Latency;
        const double left = 44, bottom = 26, top = 10;
        var axis = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF));
        var gridPen = Paint.Pen(new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)), 1);
        double pw = w - left - 10, ph = h - bottom - top;
        if (pw <= 10 || ph <= 10) return;
        // y: logarithmisch 0,5 … 200 ns
        double yMin = Math.Log10(0.5), yMax = Math.Log10(200);
        foreach (var v in new[] { 1.0, 10, 100 })
        {
            double y = top + ph - ph * (Math.Log10(v) - yMin) / (yMax - yMin);
            dc.DrawLine(gridPen, new Point(left, y), new Point(left + pw, y));
            var t = Paint.Text(v.ToString("0") + " ns", 10.5, axis, this);
            dc.DrawText(t, new Point(left - t.Width - 6, y - t.Height / 2));
        }
        if (sizes is null || lat is null || sizes.Count < 2 || lat.Count < 2) return;
        double xMin = Math.Log2(sizes[0]), xMax = Math.Log2(sizes[^1]);
        // x hängt nur an der Datenmenge: die Achse steht schon, während die Kurve noch wächst
        double X(int i) => left + pw * (Math.Log2(sizes[i]) - xMin) / (xMax - xMin);
        Point P(int i) => new(X(i), top + ph - ph * Math.Clamp((Math.Log10(Math.Max(0.5, lat[i])) - yMin) / (yMax - yMin), 0, 1));
        for (int i = 0; i < sizes.Count; i += 2)
        {
            var label = SizeText(sizes[i], "0");
            var t = Paint.Text(label, 10.5, axis, this);
            dc.DrawText(t, new Point(X(i) - t.Width / 2, top + ph + 6));
        }
        int n = Math.Min(sizes.Count, lat.Count);
        var g = new StreamGeometry();
        var area = new StreamGeometry();
        using (var c = g.Open())
        using (var a = area.Open())
        {
            c.BeginFigure(P(0), false, false);
            a.BeginFigure(new Point(P(0).X, top + ph), true, true);
            a.LineTo(P(0), false, false);
            for (int i = 1; i < n; i++)
            {
                c.LineTo(P(i), true, true);
                a.LineTo(P(i), false, false);
            }
            a.LineTo(new Point(P(n - 1).X, top + ph), false, false);
        }
        var teal = Color.FromRgb(0x19, 0xB3, 0xC4);
        dc.DrawGeometry(new LinearGradientBrush(Paint.WithAlpha(teal, 0x50), Paint.WithAlpha(teal, 0), 90), null, area);
        dc.DrawGeometry(null, Paint.Pen(new SolidColorBrush(teal), 2.2), g);
        for (int i = 0; i < n; i++) dc.DrawEllipse(new SolidColorBrush(teal), null, P(i), 3, 3);
        // Überfahren: nächster Messpunkt mit Datenmenge und Latenz
        if (!double.IsNaN(_hoverX))
        {
            int best = 0;
            for (int i = 1; i < n; i++)
                if (Math.Abs(P(i).X - _hoverX) < Math.Abs(P(best).X - _hoverX)) best = i;
            var hp = P(best);
            dc.DrawLine(Paint.Pen(new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), 1), new Point(hp.X, top), new Point(hp.X, top + ph));
            dc.DrawEllipse(Brushes.White, Paint.Pen(new SolidColorBrush(teal), 2), hp, 4.5, 4.5);
            var size = SizeText(sizes[best], "0.#");
            var t1 = Paint.Text(Core.Util.L.T($"Datenmenge {size}", $"Data size {size}"), 10.5, new SolidColorBrush(Color.FromRgb(0xAE, 0xB5, 0xC6)), this);
            var t2 = Paint.Text(Core.Util.L.T($"Latenz {lat[best]:0.0} ns", $"Latency {lat[best]:0.0} ns"), 12, Brushes.White, this);
            double bw = Math.Max(t1.Width, t2.Width) + 16, bh = 40;
            double bx = hp.X + 12 + bw > left + pw ? hp.X - 12 - bw : hp.X + 12;
            double by = Math.Clamp(hp.Y - bh - 8, top, top + ph - bh);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xEE, 0x1A, 0x1E, 0x2A)), Paint.Pen(new SolidColorBrush(Color.FromRgb(0x2C, 0x33, 0x46)), 1), new Rect(bx, by, bw, bh), 6, 6);
            dc.DrawText(t1, new Point(bx + 8, by + 4));
            dc.DrawText(t2, new Point(bx + 8, by + 19));
        }
        // Stufen beschriften: wo die Latenz springt
        string[] names = ["L1", "L2", "L3", "RAM"];
        int level = 0;
        int startIdx = 0;
        for (int i = 1; i <= n && level < names.Length; i++)
        {
            bool jump = i == n || lat[i] > lat[i - 1] * 1.7;
            if (!jump) continue;
            var a = P(startIdx);
            var b = P(i - 1);
            var t = Paint.Text(names[level], 12, Brushes.White, this, Paint.Num);
            dc.DrawText(t, new Point((a.X + b.X) / 2 - t.Width / 2, Math.Min(a.Y, b.Y) - 22));
            level++;
            startIdx = i;
        }
    }
}
