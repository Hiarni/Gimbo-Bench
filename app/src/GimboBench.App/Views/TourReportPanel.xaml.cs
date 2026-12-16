using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GimboBench.App.ViewModels;

namespace GimboBench.App.Views;

public partial class TourReportPanel : UserControl
{
    public TourReportPanel()
    {
        InitializeComponent();
        // Esc schließt, auch wenn der Fokus noch auf der Seite darunter liegt
        IsVisibleChanged += (_, e) =>
        {
            if ((bool)e.NewValue) Dispatcher.BeginInvoke(() => Focus());
        };
        Focusable = true;
        FocusVisualStyle = null;
        // ersetzt die Liste das fokussierte Element (Zone gewechselt), bleibt der Fokus im Bericht, damit Esc und Tab weiter gehen
        IsKeyboardFocusWithinChanged += (_, e) =>
        {
            if (!(bool)e.NewValue && IsVisible)
                Dispatcher.BeginInvoke(() =>
                {
                    if (IsVisible && (Keyboard.FocusedElement is null || Keyboard.FocusedElement is DependencyObject d && !IsAncestorOf(d))) Focus();
                }, System.Windows.Threading.DispatcherPriority.Input);
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            Close();
            e.Handled = true;
        };
    }

    private void Close()
    {
        if (Window.GetWindow(this)?.DataContext is MainViewModel vm) vm.CloseTourReportCommand.Execute(null);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // nur ein einfacher Klick: der zweite Druck eines Doppelklicks, der den Bericht geöffnet hat, schließt ihn nicht gleich wieder
    private void Backdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1) Close();
    }
}
