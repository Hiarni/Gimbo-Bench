using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimboBench.App.ViewModels;
using GimboBench.Core.Util;

namespace GimboBench.App.Views;

/// <summary>
/// Karte am Infobereich (Linksklick auf das Symbol): Auslastung, Takt, Temperaturen und Speicher live aus dem SensorHub,
/// dazu Öffnen und Komplett-Test. Schließt, sobald sie den Fokus verliert; wird wiederverwendet.
/// </summary>
public partial class TrayFlyout : Window
{
    private readonly MainViewModel _vm;
    private readonly Action _open;
    private readonly Action _runAll;

    /// <summary>Zeitpunkt des letzten Schließens: Ein Klick auf das Symbol, der die Karte gerade zugemacht hat, öffnet sie nicht gleich wieder.</summary>
    public DateTime HiddenAt { get; private set; }

    public TrayFlyout(MainViewModel vm, Action open, Action runAll)
    {
        InitializeComponent();
        _vm = vm;
        _open = open;
        _runAll = runAll;
        DataContext = vm;
        vm.PropertyChanged += OnVm;
        Deactivated += (_, _) => Close2();
        KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape) Close2();
        };
        UpdateState();
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.IsBusy) or nameof(MainViewModel.BusyTitle)) UpdateState();
    }

    private void UpdateState()
    {
        StateText.Text = _vm.IsBusy ? _vm.BusyTitle : L.T("Bereit", "Ready");
        StateDot.Fill = (Brush)FindResource(_vm.IsBusy ? "WarnBrush" : "OkBrush");
    }

    /// <summary>Zeigen, am Rand des Arbeitsbereichs beim Mauszeiger (Bildschirmpunkte in Pixeln), dort wo die Taskleiste ist.</summary>
    public void ShowAt(System.Drawing.Point cursor)
    {
        var screen = System.Windows.Forms.Screen.FromPoint(cursor);
        var work = screen.WorkingArea;
        var bounds = screen.Bounds;
        // erst unsichtbar auf den Bildschirm des Klicks setzen und zeigen, damit Größe und dessen DPI bekannt sind.
        // Alles in Pixeln über Windows: Left/Top rechnete WPF mit dem Faktor eines anderen Bildschirms um (gemischte Skalierung)
        Opacity = 0;
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Move(hwnd, work.Left, work.Top);
        Show();
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
        double w = ActualWidth * sx, h = ActualHeight * sy;
        const double gap = 0; // der Schatten-Rand der Karte (14) dient als Abstand

        double x = cursor.X - w / 2, y;
        if (work.Bottom < bounds.Bottom) y = work.Bottom - h - gap;          // Taskleiste unten
        else if (work.Top > bounds.Top) y = work.Top + gap;                   // oben
        else y = work.Bottom - h - gap;
        if (work.Right < bounds.Right) x = work.Right - w - gap;              // rechts
        else if (work.Left > bounds.Left) x = work.Left + gap;                // links
        x = Math.Clamp(x, work.Left, Math.Max(work.Left, work.Right - w));
        y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - h));

        Move(hwnd, (int)x, (int)y);
        Opacity = 1;
        Activate();
    }

    private static void Move(IntPtr hwnd, int x, int y) => SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010); // NOSIZE, NOZORDER, NOACTIVATE

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private void Close2()
    {
        if (!IsVisible) return;
        HiddenAt = DateTime.UtcNow;
        Hide();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        Close2();
        _open();
    }

    private void RunAll_Click(object sender, RoutedEventArgs e)
    {
        Close2();
        _runAll();
    }

    protected override void OnClosed(EventArgs e)
    {
        _vm.PropertyChanged -= OnVm;
        base.OnClosed(e);
    }
}
