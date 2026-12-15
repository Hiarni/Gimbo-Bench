using System.Windows;
using System.Windows.Media;
using GimboBench.App.ViewModels;
using GimboBench.Core.Util;

namespace GimboBench.App.Controls;

/// <summary>
/// Bildzeiten über den ganzen Lauf: je Bildpunkt-Spalte Schnitt (Linie) und Spitze (Schleier), farbig nach Welt,
/// Hilfslinien bei 60 und 30 FPS und rote Punkte an den Rucklern.
/// </summary>
public sealed class TourChart : FrameworkElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(nameof(Data), typeof(TourChartData), typeof(TourChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(nameof(Labels), typeof(bool), typeof(TourChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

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

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        var d = Data;
        if (w <= 4 || h <= 4 || d is null || d.Ms.Length < 2) return;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));

        double top = Labels ? 22 : 2, bottom = h - (Labels ? 4 : 1);
        // Maßstab nach den üblichen Bildzeiten, nicht nach dem größten Ruckler: Ausreißer stoßen oben an und sind rot markiert
        var sorted = d.Ms.OrderBy(x => x).ToArray();
        double p995 = sorted[(int)Math.Min(sorted.Length - 1, sorted.Length * 0.995)];
        double max = Math.Max(Labels ? 30 : 25, Math.Ceiling(p995 * 1.45 / 5) * 5);
        int n = d.Ms.Length;
        double Y(double ms) => bottom - Math.Min(1, ms / max) * (bottom - top);
        double X(int i) => (double)i / (n - 1) * w;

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
            if (seg.End <= seg.Start) continue; // Welt ohne Bilder (abgebrochen): nichts zu zeichnen
            var c = Paint.ColorOf(seg.Color);
            var area = new StreamGeometry();
            var line = new StreamGeometry();
            using (var a = area.Open())
            using (var l = line.Open())
            {
                bool first = true;
                var ups = new List<Point>();
                int x0 = (int)Math.Floor(X(seg.Start)), x1 = (int)Math.Ceiling(X(Math.Max(seg.Start, seg.End - 1)));
                for (int x = x0; x <= x1; x++)
                {
                    int i0 = Math.Clamp((int)(x / w * (n - 1)), seg.Start, seg.End - 1);
                    int i1 = Math.Clamp((int)((x + 1) / w * (n - 1)), i0, seg.End - 1);
                    double sum = 0, hi = 0;
                    for (int i = i0; i <= i1; i++)
                    {
                        sum += d.Ms[i];
                        hi = Math.Max(hi, d.Ms[i]);
                    }
                    double avg = sum / (i1 - i0 + 1);
                    var p = new Point(x, Y(avg));
                    ups.Add(new Point(x, Y(hi)));
                    if (first)
                    {
                        l.BeginFigure(p, false, false);
                        a.BeginFigure(new Point(x, bottom), true, true);
                        first = false;
                    }
                    else l.LineTo(p, true, true);
                }
                foreach (var u in ups) a.LineTo(u, true, false);
                if (ups.Count > 0) a.LineTo(new Point(ups[^1].X, bottom), true, false);
            }
            area.Freeze();
            line.Freeze();
            var fill = new LinearGradientBrush(Paint.WithAlpha(c, 0x55), Paint.WithAlpha(c, 0x08), 90);
            fill.Freeze();
            dc.DrawGeometry(fill, null, area);
            dc.DrawGeometry(null, Paint.Pen(new SolidColorBrush(c), 1.6), line);

            if (Labels && seg.Label.Length > 0)
            {
                double sx = X(seg.Start);
                var t = Paint.Text(seg.Label.ToUpperInvariant(), 10.5, Paint.Frozen(new SolidColorBrush(c)), this, Paint.Num);
                dc.DrawRectangle(Paint.Frozen(new SolidColorBrush(c)), null, new Rect(sx + (seg.Start == 0 ? 0 : 2), 4, 3, 13));
                dc.DrawText(t, new Point(sx + (seg.Start == 0 ? 8 : 10), 3));
                if (seg.Start > 0)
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
            var p = new Point(X(i), Y(d.Ms[i]));
            dc.DrawEllipse(halo, null, p, Labels ? 6 : 4.5, Labels ? 6 : 4.5);
            dc.DrawEllipse(red, null, p, Labels ? 2.8 : 2.2, Labels ? 2.8 : 2.2);
        }
        dc.Pop();
    }
}
