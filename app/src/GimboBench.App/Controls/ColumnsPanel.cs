using System.Windows;
using System.Windows.Controls;

namespace GimboBench.App.Controls;

/// <summary>
/// Karten in gleich breiten Spalten, jede Karte so hoch wie ihr Inhalt.
/// Die nächste Karte kommt in die Spalte, die gerade am kürzesten ist,
/// damit keine großen Lücken unter kurzen Karten entstehen.
/// </summary>
public sealed class ColumnsPanel : Panel
{
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(ColumnsPanel),
        new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>Kind über alle Spalten (unter allem, was schon steht).</summary>
    public static readonly DependencyProperty SpanProperty = DependencyProperty.RegisterAttached(
        "Span", typeof(bool), typeof(ColumnsPanel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static bool GetSpan(DependencyObject d) => (bool)d.GetValue(SpanProperty);

    public static void SetSpan(DependencyObject d, bool v) => d.SetValue(SpanProperty, v);

    private double[] Layout(double width, bool arrange)
    {
        int n = Math.Max(1, Columns);
        double colW = double.IsInfinity(width) ? 400 : width / n;
        var heights = new double[n];
        foreach (UIElement child in InternalChildren)
        {
            bool span = GetSpan(child);
            if (!arrange) child.Measure(new Size(span ? colW * n : colW, double.PositiveInfinity));
            if (child.Visibility == Visibility.Collapsed) continue;
            if (span)
            {
                double top = heights.Max();
                if (arrange) child.Arrange(new Rect(0, top, colW * n, child.DesiredSize.Height));
                for (int i = 0; i < n; i++) heights[i] = top + child.DesiredSize.Height;
                continue;
            }
            int col = 0;
            for (int i = 1; i < n; i++)
                if (heights[i] < heights[col] - 0.5) col = i;
            double h = child.DesiredSize.Height;
            if (arrange) child.Arrange(new Rect(col * colW, heights[col], colW, h));
            heights[col] += h;
        }
        return heights;
    }

    protected override Size MeasureOverride(Size available)
    {
        var heights = Layout(available.Width, false);
        double w = double.IsInfinity(available.Width) ? 400 * Math.Max(1, Columns) : available.Width;
        return new Size(w, heights.Length == 0 ? 0 : heights.Max());
    }

    protected override Size ArrangeOverride(Size final)
    {
        Layout(final.Width, true);
        return final;
    }
}
