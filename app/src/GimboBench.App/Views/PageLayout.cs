using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GimboBench.App.Views;

/// <summary>Schalter und Auswahlen, die direkt an die Einstellungen binden, nach jeder Änderung sofort sichern (gebündelt).</summary>
public static class PageLayout
{
    public static void AutoSave(FrameworkElement page)
    {
        bool pending = false;
        void Soon(object? sender, RoutedEventArgs e)
        {
            if (!page.IsLoaded || pending) return;
            pending = true;
            page.Dispatcher.BeginInvoke(() =>
            {
                pending = false;
                if (page.DataContext is ViewModels.MainViewModel vm) vm.SettingsChanged();
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
        page.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(Soon));
        page.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(Soon));
        page.AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((s, e) => Soon(s, e)));
    }
}
