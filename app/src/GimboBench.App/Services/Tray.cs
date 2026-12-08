using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using GimboBench.App.ViewModels;
using GimboBench.App.Views;
using GimboBench.Core.Util;
using Wpf.Ui.Controls;
using Forms = System.Windows.Forms;
using MenuItem = System.Windows.Controls.MenuItem;

namespace GimboBench.App.Services;

/// <summary>
/// Symbol im Infobereich. Klick: Karte mit den Sensoren live (<see cref="TrayFlyout"/>). Doppelklick: Fenster.
/// Rechtsklick: Menü im Stil des Programms (WPF statt des grauen Windows-Menüs). Beim Überfahren der Zustand.
/// </summary>
public sealed class Tray : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly MainViewModel _vm;
    private readonly Action _open;
    private readonly Action<string> _openPage;
    private readonly Action _exit;
    private TrayFlyout? _card;
    private ContextMenu? _menu;
    private DateTime _lastDouble;

    public Tray(MainViewModel vm, Action open, Action<string> openPage, Action exit)
    {
        _vm = vm;
        _open = open;
        _openPage = openPage;
        _exit = exit;
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/GimboBench-tray.ico"))?.Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = stream != null ? new System.Drawing.Icon(stream) : System.Drawing.SystemIcons.Application,
            Text = "Gimbo Bench",
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ToggleCard();
            else if (e.Button == Forms.MouseButtons.Right) ShowMenu();
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != Forms.MouseButtons.Left) return;
            _lastDouble = DateTime.UtcNow;
            HideCard();
            _open();
        };
    }

    public bool Visible
    {
        get => _icon.Visible;
        set
        {
            _icon.Visible = value;
            if (!value) HideCard();
        }
    }

    /// <summary>Hinweistext beim Überfahren (höchstens 127 Zeichen).</summary>
    public void SetStatus(string text, bool busy)
    {
        var t = string.IsNullOrEmpty(text) ? "Gimbo Bench" : "Gimbo Bench · " + text;
        _icon.Text = t.Length > 127 ? t[..127] : t;
    }

    public void Balloon(string title, string text)
    {
        if (!_icon.Visible) return;
        _icon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);
    }

    // ---------------- Karte ----------------

    private void ToggleCard()
    {
        var cursor = Forms.Cursor.Position;
        // Der erste Klick eines Doppelklicks soll die Karte nicht kurz aufblitzen lassen: etwas warten.
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime * 0.6) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if ((DateTime.UtcNow - _lastDouble).TotalMilliseconds < Forms.SystemInformation.DoubleClickTime * 2) return;
            if (_card is { IsVisible: true })
            {
                HideCard();
                return;
            }
            // Hat genau dieser Klick die Karte gerade geschlossen (Fokus verloren), nicht wieder öffnen.
            if (_card != null && (DateTime.UtcNow - _card.HiddenAt).TotalMilliseconds < 400) return;
            _card ??= new TrayFlyout(_vm, _open, () => { _open(); _vm.RunAllCommand.Execute(null); });
            _card.ShowAt(cursor);
            TakeForeground(new WindowInteropHelper(_card).Handle);
        };
        timer.Start();
    }

    private void HideCard()
    {
        if (_card is { IsVisible: true }) _card.Hide();
    }

    // ---------------- Menü ----------------

    private void ShowMenu()
    {
        HideCard();
        if (_menu?.IsOpen == true) _menu.IsOpen = false;
        var menu = BuildMenu();
        menu.Placement = PlacementMode.MousePoint;
        menu.Closed += (_, _) =>
        {
            if (_menu == menu) _menu = null;
        };
        _menu = menu;
        menu.IsOpen = true;
        // Ohne Vordergrund schließt das Menü nicht, wenn man daneben klickt, und Pfeiltasten und Esc gehen nicht.
        if (PresentationSource.FromVisual(menu) is HwndSource source) TakeForeground(source.Handle);
    }

    internal ContextMenu BuildMenu()
    {
        bool busy = _vm.IsBusy;
        var menu = new ContextMenu { MinWidth = 270 };
        menu.Items.Add(StatusItem(busy));
        menu.Items.Add(new Separator());

        var open = Item(L.T("Gimbo Bench öffnen", "Open Gimbo Bench"), SymbolRegular.WindowNew24, _open);
        open.FontWeight = FontWeights.SemiBold;
        menu.Items.Add(open);
        menu.Items.Add(Item(L.T("Sensoren anzeigen", "Show sensors"), SymbolRegular.Gauge24, () =>
        {
            _card ??= new TrayFlyout(_vm, _open, () => { _open(); _vm.RunAllCommand.Execute(null); });
            _card.ShowAt(Forms.Cursor.Position);
            TakeForeground(new WindowInteropHelper(_card).Handle);
        }));
        menu.Items.Add(new Separator());

        menu.Items.Add(Item(L.T("Komplett-Test starten", "Run full benchmark"), SymbolRegular.Rocket24, () =>
        {
            _open();
            _vm.RunAllCommand.Execute(null);
        }, !busy));
        menu.Items.Add(Item(L.T("Stabilitätstest …", "Stability test …"), SymbolRegular.Temperature24, () => _openPage("stress"), !busy));
        if (busy)
        {
            var cancel = Item(L.T("Laufenden Test abbrechen", "Cancel running test"), SymbolRegular.Dismiss24, () => _vm.CancelCommand.Execute(null));
            if (cancel.Icon is SymbolIcon ci) ci.Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("ErrBrush");
            menu.Items.Add(cancel);
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("Ergebnisse", "Results"), SymbolRegular.DataHistogram24, () => _openPage("results")));
        menu.Items.Add(Item(L.T("Systeminfo", "System info"), SymbolRegular.Info24, () => _openPage("system")));
        menu.Items.Add(Item(L.T("Einstellungen", "Settings"), SymbolRegular.Settings24, () => _openPage("settings")));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item(L.T("Beenden", "Exit"), SymbolRegular.Power24, _exit));
        return menu;
    }

    private static MenuItem Item(string text, SymbolRegular icon, Action click, bool enabled = true)
    {
        var item = new MenuItem
        {
            Header = text.Replace("_", "__"),
            IsEnabled = enabled,
            Icon = new SymbolIcon { Symbol = icon, FontSize = 16 },
        };
        item.Click += (_, _) => click();
        return item;
    }

    /// <summary>Oberste Zeile: Zustand und die wichtigsten Sensoren in einer Zeile, nicht anklickbar.</summary>
    private MenuItem StatusItem(bool busy)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = busy ? _vm.BusyTitle + L.T(" läuft", " running") : L.T("Bereit", "Ready"),
            FontWeight = busy ? FontWeights.SemiBold : FontWeights.Normal,
        });
        var parts = new List<string> { "CPU " + _vm.SensorCpu, "GPU " + _vm.SensorGpu };
        if (_vm.SensorGpuTemp.Length > 0) parts.Add(_vm.SensorGpuTemp);
        parts.Add("RAM " + _vm.SensorRam);
        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = string.Join("  ·  ", parts),
            FontSize = 11.5,
            Margin = new Thickness(0, 2, 0, 0),
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("Text3"),
        });
        var icon = new SymbolIcon { Symbol = busy ? SymbolRegular.ArrowSync24 : SymbolRegular.DesktopPulse24, FontSize = 16 };
        icon.Foreground = (System.Windows.Media.Brush)Application.Current.FindResource(busy ? "WarnBrush" : "OkBrush");
        return new MenuItem
        {
            Header = panel,
            Icon = icon,
            Focusable = false,
            IsHitTestVisible = false,
            StaysOpenOnClick = true,
        };
    }

    // ---------------- Vordergrund ----------------

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);

    private static void TakeForeground(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
    }

    public void Dispose()
    {
        _menu?.SetCurrentValue(ContextMenu.IsOpenProperty, false);
        _card?.Close();
        _icon.Visible = false;
        _icon.Dispose();
    }
}
