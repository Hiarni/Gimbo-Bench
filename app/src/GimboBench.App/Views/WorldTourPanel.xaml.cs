using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GimboBench.App.Views;

public partial class WorldTourPanel : UserControl
{
    private const double Left = 34;   // Einzug des Textes
    private const double Gap = 10;    // Abstand Text – erste Welt
    private const double MinPanel = 120;

    public static readonly DependencyProperty CompactProperty = DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(WorldTourPanel));

    /// <summary>Schmale Ansicht: Kennzahlen und auffällige Stellen rutschen unter Punkte und Verlauf.</summary>
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    public WorldTourPanel()
    {
        InitializeComponent();
        Banner.SizeChanged += (_, e) => Fit(e.NewSize);
        Chapters.ItemContainerGenerator.ItemsChanged += (_, _) => Fit(Banner.RenderSize); // Zahl der Zonen kommt aus der installierten Reise
    }

    /// <summary>Text links, Welten rechts ohne Überlappung: die Textspalte wächst mit (300–460 px), bei zu wenig Platz bleiben nur Text und Zeitleiste.</summary>
    private void Fit(Size size)
    {
        double w = size.Width;
        if (w <= 0) return;
        // runde Ecken auch für die schrägen Bilder, die über den Rand ragen
        Banner.Clip = new RectangleGeometry(new Rect(0, 0, w, size.Height), 16, 16);

        double text = Math.Clamp(w * 0.40, 300, 460);
        double start = Left + text + Gap;
        double room = w - start + 20; // rechts ragen die Welten 20 px über den Rand (abgeschnitten)
        bool show = room / Math.Max(1, Chapters.Items.Count) >= MinPanel;
        Chapters.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        ChapterList.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        Compact = w < 900;
        Chapters.Margin = new Thickness(start, -2, -20, -2);
        Copy.Width = show ? text : Math.Max(200, w - 2 * Left);
        // die Welten sind um 12° schräg: unten ragt die erste weiter nach links, dort bricht die Zeile mit dem Startknopf früher um
        Actions.Margin = new Thickness(0, 14, show ? Math.Max(0, size.Height * Math.Tan(12 * Math.PI / 180) - Gap) : 0, 0);
        // Verlauf: unter dem Text deckend, vor dem Text der ersten Welt durchsichtig
        ShadeSolid.Offset = Math.Clamp((Left + text - 60) / w, 0.05, 0.9);
        ShadeClear.Offset = show ? Math.Clamp((start - 20) / w, ShadeSolid.Offset + 0.01, 0.95) : 1;
    }
}
