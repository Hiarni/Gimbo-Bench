using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GimboBench.App.Views;

/// <summary>Banner der Weltenreise (eine Sequenz aus mehreren 3D-Welten), Ausblick und Ergebnis mit jeder Welt im Detail.</summary>
public partial class WorldTourPanel : UserControl
{
    public WorldTourPanel()
    {
        InitializeComponent();
        // runde Ecken auch für die schrägen Bilder, die über den Rand ragen
        Banner.SizeChanged += (_, e) =>
            Banner.Clip = new RectangleGeometry(new Rect(0, 0, e.NewSize.Width, e.NewSize.Height), 16, 16);
    }
}
