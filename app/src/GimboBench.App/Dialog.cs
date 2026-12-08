using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using GimboBench.Core.Util;

namespace GimboBench.App;

/// <summary>
/// Rückfragen und Hinweise im Stil der App statt der System-MessageBox (deren Knöpfe folgen der Windows-Sprache und sie bleibt hell).
/// Modal und synchron wie MessageBox.Show.
/// </summary>
public static class Dialog
{
    public static bool Ask(string text) => Show(text, L.T("Ja", "Yes"), L.T("Abbrechen", "Cancel"), false);

    public static void Info(string text) => Show(text, "OK", null, false);

    /// <summary>Rückfrage mit eigener Beschriftung des Hauptknopfs (z. B. „Auf GitHub öffnen“).</summary>
    public static bool Confirm(string text, string yes) => Show(text, yes, L.T("Abbrechen", "Cancel"), false);

    public static void Error(string text) => Show(text, "OK", null, true);

    private static bool Show(string text, string yes, string? no, bool error)
    {
        var w = new DialogWindow(text, yes, no, error);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(x => x.IsActive && x is not DialogWindow)
                    ?? (Application.Current?.MainWindow is { IsVisible: true } m ? m : null);
        if (owner != null)
        {
            try { w.Owner = owner; } catch (InvalidOperationException) { }
        }
        w.WindowStartupLocation = w.Owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        w.ShowInTaskbar = w.Owner is null;
        return w.ShowDialog() == true;
    }
}

internal sealed class DialogWindow : Window
{
    public DialogWindow(string text, string yes, string? no, bool error)
    {
        Title = "Gimbo Bench";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0) });

        var res = Application.Current.Resources;
        var panel = new StackPanel { Margin = new Thickness(28, 26, 28, 22), MaxWidth = 480 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new Border
        {
            Width = 8,
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 0, 10, 0),
            Background = error ? (Brush)res["ErrBrush"] : (Brush)res["AccentGrad"],
            VerticalAlignment = VerticalAlignment.Center,
        });
        head.Children.Add(new TextBlock { Text = "GIMBO BENCH", Style = (Style)res["Caps"] });
        panel.Children.Add(head);
        panel.Children.Add(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            LineHeight = 21,
            Foreground = (Brush)res["Text1"],
            FontFamily = (FontFamily)res["UiFont"],
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        if (no != null)
        {
            var cancel = new Button { Content = no, Style = (Style)res["Ghost"], MinWidth = 96, Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
            cancel.Click += (_, _) => DialogResult = false;
            buttons.Children.Add(cancel);
        }
        var ok = new Button { Content = yes, Style = (Style)res["GoButton"], Height = 36, MinWidth = 96, IsDefault = true, IsCancel = no == null };
        ok.Click += (_, _) => DialogResult = true;
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);

        Content = new Border
        {
            Margin = new Thickness(16),
            Background = (Brush)res["Bg2"],
            BorderBrush = (Brush)res["Stroke2"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Child = panel,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 0, Opacity = 0.6, Color = Colors.Black },
        };
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        Loaded += (_, _) => ok.Focus();
    }
}
