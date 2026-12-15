using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using GimboBench.App.ViewModels;
using GimboBench.Core.Bench;
using GimboBench.Core.Util;

namespace GimboBench.App.Views;

/// <summary>
/// Teilen-Bild (1200 × 675, gerendert doppelt so groß): Gesamtwert, Bereiche, Hardware. Mit zweitem Ergebnis als Vergleich A gegen B.
/// Wird nur im Speicher aufgebaut und nie angezeigt.
/// </summary>
public sealed class ShareCard
{
    private const double W = 1200, H = 675;
    private readonly Grid _root = new() { Width = W, Height = H, ClipToBounds = true };

    private static Brush Res(string key) => (Brush)Application.Current.FindResource(key);

    private static FontFamily Font(string key) => (FontFamily)Application.Current.FindResource(key);

    private static TextBlock Text(string text, double size, string brush = "Text1", string font = "UiFont", FontWeight? weight = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = Res(brush),
        FontFamily = Font(font),
        FontWeight = weight ?? FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static Ellipse Glow(double w, double h, Thickness m, HorizontalAlignment ha, VerticalAlignment va, double opacity, params (double, string)[] stops)
    {
        var b = new RadialGradientBrush();
        foreach (var (o, c) in stops) b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c), o));
        return new Ellipse { Width = w, Height = h, Margin = m, HorizontalAlignment = ha, VerticalAlignment = va, Opacity = opacity, Fill = b };
    }

    public void Fill(BenchRun a, BenchRun? b)
    {
        _root.Background = Res("Bg0");
        _root.Children.Add(new Rectangle { Fill = Res("DotGrid") });
        _root.Children.Add(Glow(1100, 760, new Thickness(0, -420, -320, 0), HorizontalAlignment.Right, VerticalAlignment.Top, 0.3, (0, "#7C4DDB"), (0.55, "#204F8BEF"), (1, "#004F8BEF")));
        _root.Children.Add(Glow(900, 600, new Thickness(-200, 0, 0, -380), HorizontalAlignment.Left, VerticalAlignment.Bottom, 0.16, (0, "#19B3C4"), (1, "#0019B3C4")));
        _root.Children.Add(new Rectangle { Height = 4, VerticalAlignment = VerticalAlignment.Top, Fill = Res("AccentGrad") });

        var page = new Grid { Margin = new Thickness(64, 52, 64, 44) };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.Children.Add(page);

        // Kopf
        var item = new RunItem(a);
        var head = new DockPanel();
        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        right.Children.Add(new TextBlock { Text = item.When, FontSize = 16, Foreground = Res("Text2"), FontFamily = Font("NumFont"), HorizontalAlignment = HorizontalAlignment.Right });
        right.Children.Add(new TextBlock { Text = L.T($"Testversion {a.TestVersion}", $"Test version {a.TestVersion}"), FontSize = 13, Foreground = Res("Text3"), FontFamily = Font("NumFont"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) });
        DockPanel.SetDock(right, Dock.Right);
        head.Children.Add(right);
        var left = new StackPanel();
        var brand = Text("GIMBO BENCH", 15, "Text2", "NumFont", FontWeights.SemiBold);
        brand.Foreground = Res("AccentGrad");
        left.Children.Add(brand);
        left.Children.Add(Text(b == null ? item.KindName : L.T("Vergleich", "Comparison") + " · " + item.KindName, 34, "Text1", "HeadFont", FontWeights.SemiBold));
        head.Children.Add(left);
        page.Children.Add(head);

        // Hauptteil
        var body = new Grid { Margin = new Thickness(0, 28, 0, 24) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(430) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 1);
        page.Children.Add(body);

        // wie in der Ergebnisliste (RunItem.Total): nur eine 3D-Welt zählt in keinen Bereich, dann ihre eigenen Punkte
        double Main(BenchRun r) => r.Kind == "all" ? r.Total
            : r.Categories.Select(r.CategoryScore).DefaultIfEmpty(0).Max() is > 0 and var best ? best
            : r.Tests.Where(t => t.Ok && !Core.Bench.Worlds.WorldRunner.IsPart(t.Id)).Select(t => t.Score).DefaultIfEmpty(0).Max();
        var big = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        big.Children.Add(Text(a.Kind == "all" ? L.T("GESAMTWERT", "TOTAL SCORE") : L.T("PUNKTE", "POINTS"), 14, "Text3", "NumFont", FontWeights.SemiBold));
        var num = Text(Fmt.Score(Main(a)), b == null ? 128 : 96, "Text1", "NumFont", FontWeights.SemiBold);
        num.Foreground = Res("AccentGrad");
        num.Margin = new Thickness(-4, -6, 0, 0);
        big.Children.Add(num);
        if (b != null)
        {
            var row = new CompareRow { A = Main(a), B = Main(b) };
            var vs = new TextBlock { FontSize = 26, FontFamily = Font("NumFont"), FontWeight = FontWeights.SemiBold, Foreground = Res("Text2") };
            vs.Inlines.Add(new System.Windows.Documents.Run(L.T("gegen ", "vs ")) { Foreground = Res("Text3") });
            vs.Inlines.Add(new System.Windows.Documents.Run(row.BText));
            // Abstand nur bei gleicher Art (sonst stünde z. B. ein Gesamtwert gegen reine Prozessor-Punkte)
            if (a.Kind == b.Kind)
                vs.Inlines.Add(new System.Windows.Documents.Run("   " + row.Delta) { Foreground = Res(row.Tone > 0 ? "OkBrush" : row.Tone < 0 ? "ErrBrush" : "Text2") });
            big.Children.Add(vs);
        }
        else
        {
            big.Children.Add(Text(L.T("Punkte", "points"), 22, "Text2", "NumFont"));
        }
        body.Children.Add(big);

        var cats = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(cats, 2);
        foreach (var c in Enum.GetValues<BenchCategory>())
        {
            double sa = a.CategoryScore(c), sb = b?.CategoryScore(c) ?? 0;
            var cr = new CompareRow { A = sa, B = sb };
            var g = new Grid { Margin = new Thickness(0, 0, 0, 22) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var line = new DockPanel();
            var val = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(val, Dock.Right);
            if (b != null)
            {
                val.Children.Add(Text(cr.BText, 18, "Text3", "NumFont", FontWeights.SemiBold));
                val.Children[^1].SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 14, 0));
            }
            val.Children.Add(Text(sa > 0 ? Fmt.Score(sa) : "–", 26, "Text1", "NumFont", FontWeights.SemiBold));
            if (b != null && cr.Delta.Length > 0)
            {
                var d = Text(cr.Delta, 16, cr.Tone > 0 ? "OkBrush" : cr.Tone < 0 ? "ErrBrush" : "Text2", "NumFont", FontWeights.SemiBold);
                d.Margin = new Thickness(12, 7, 0, 0);
                d.Width = 70;
                d.TextAlignment = TextAlignment.Right;
                val.Children.Add(d);
            }
            line.Children.Add(val);
            var name = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = MainViewModel.CategoryBrush(c), Margin = new Thickness(0, 2, 10, 0) });
            name.Children.Add(Text(MainViewModel.CategoryName(c), 18, "Text2"));
            line.Children.Add(name);
            g.Children.Add(line);

            var track = new Grid { Height = b == null ? 6 : 10, Margin = new Thickness(0, 8, 0, 0) };
            Grid.SetRow(track, 1);
            double max = Math.Max(Scoring.Base * 2, Math.Max(sa, sb));
            track.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Res("Bg3") });
            track.Children.Add(Bar(sa / max, MainViewModel.CategoryBrush(c), b == null ? 6 : 5, VerticalAlignment.Top, 1));
            if (b != null) track.Children.Add(Bar(sb / max, Res("Text3"), 3, VerticalAlignment.Bottom, 0.8));
            g.Children.Add(track);
            cats.Children.Add(g);
        }
        body.Children.Add(cats);

        // Fuß: Hardware
        var foot = new StackPanel();
        Grid.SetRow(foot, 2);
        foot.Children.Add(new Rectangle { Height = 1, Fill = Res("Stroke"), Margin = new Thickness(0, 0, 0, 16) });
        string Hw(BenchRun r) => string.Join("  ·  ", new[] { r.Cpu, r.Gpu, r.Ram }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (b == null)
        {
            foot.Children.Add(Text(Hw(a), 16, "Text2"));
        }
        else
        {
            var fa = Text("A   " + Hw(a), 15, "Text2");
            var fb = Text("B   " + Hw(b), 15, "Text3");
            fb.Margin = new Thickness(0, 6, 0, 0);
            foot.Children.Add(fa);
            foot.Children.Add(fb);
        }
        var ver = Text($"Gimbo Bench {(a.AppVersion.Length > 0 ? a.AppVersion : MainViewModel.AppVersion)}", 13, "Text3", "NumFont");
        ver.Margin = new Thickness(0, 8, 0, 0);
        foot.Children.Add(ver);
        page.Children.Add(foot);
    }

    /// <summary>Balken als Anteil der Breite (Sternspalten, damit er ohne Anzeige richtig misst).</summary>
    private static Grid Bar(double frac, Brush brush, double height, VerticalAlignment va, double opacity)
    {
        frac = Math.Clamp(double.IsFinite(frac) ? frac : 0, 0, 1);
        var g = new Grid { Height = height, VerticalAlignment = va, Opacity = opacity };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(frac, 1e-6), GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - frac, 1e-6), GridUnitType.Star) });
        if (frac > 0) g.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = brush });
        return g;
    }

    public BitmapSource Render()
    {
        _root.Measure(new Size(W, H));
        _root.Arrange(new Rect(0, 0, W, H));
        _root.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)(W * 2), (int)(H * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(_root);
        bmp.Freeze();
        return bmp;
    }
}
