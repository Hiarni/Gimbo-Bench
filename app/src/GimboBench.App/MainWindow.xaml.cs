using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using GimboBench.App.ViewModels;
using GimboBench.App.Views;
using GimboBench.Core.Settings;

namespace GimboBench.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly Dictionary<string, FrameworkElement> _pages = [];

    /// <summary>Schließen beendet das Programm wirklich (sonst: in den Infobereich, falls eingestellt).</summary>
    public bool ReallyClose { get; set; }

    public event Action? HideToTray;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        FitToScreen();
        RestorePlace(vm.Settings.Window);
        ShowPage(vm.Page);
        vm.PropertyChanged += OnVm;
        // Meldungen vom Start (Einstellungen oder Ergebnisdatei unlesbar) kamen vor der Anmeldung oben: Farbe gleich richtig
        NoticeDot.Fill = (Brush)FindResource(vm.NoticeIsError ? "ErrBrush" : "OkBrush");
        vm.WindowResetRequested += () =>
        {
            WindowState = WindowState.Normal;
            Width = 1500;
            Height = 940;
            FitToScreen();
            Left = (SystemParameters.WorkArea.Width - Width) / 2 + SystemParameters.WorkArea.Left;
            Top = (SystemParameters.WorkArea.Height - Height) / 2 + SystemParameters.WorkArea.Top;
        };
        StateChanged += (_, _) =>
        {
            UpdateMaxState();
            _vm.WindowShown = IsVisible && WindowState != WindowState.Minimized;
        };
        IsVisibleChanged += (_, _) => _vm.WindowShown = IsVisible && WindowState != WindowState.Minimized;
        Activated += (_, _) => _vm.RefreshPawnIo(); // z. B. PawnIO installiert, während die App lief
        UpdateMaxState();
    }

    private void OnVm(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Page)) ShowPage(_vm.Page);
        else if (e.PropertyName == nameof(MainViewModel.NoticeIsError))
            NoticeDot.Fill = (Brush)FindResource(_vm.NoticeIsError ? "ErrBrush" : "OkBrush");
    }

    private void ShowPage(string key)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            page = key switch
            {
                "cpu" => new CpuView(),
                "gpu" => new GpuView(),
                "mem" => new MemoryView(),
                "disk" => new DiskView(),
                "stress" => new StressView(),
                "results" => new ResultsView(),
                "online" => new OnlineView(),
                "system" => new SystemView(),
                "settings" => new SettingsView(),
                _ => new HomeView(),
            };
            page.DataContext = _vm;
            _pages[key] = page;
        }
        Host.Content = page;
    }

    /// <summary>Für den Bildschirmfoto-Modus: eine Seite sofort zeigen und auslegen.</summary>
    public void ShowPageNow(string key)
    {
        _vm.Page = key;
        ShowPage(key);
        UpdateLayout();
    }

    private void UpdateMaxState()
    {
        // WindowChrome ragt maximiert über den Bildschirmrand hinaus: Rand ausgleichen
        Root.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        MaxButton.Content = WindowState == WindowState.Maximized ? "" : "";
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.RadioButton r) r.IsChecked = false;
        ((App)Application.Current).Quit();
    }

    /// <summary>Bildschirmfoto des Fensterinhalts: Zwischenablage und Bilder\Gimbo Bench.</summary>
    private void Screenshot_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(Root);
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)Math.Ceiling(Root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(Root.ActualHeight * dpi.DpiScaleY),
                dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            bmp.Render(Root);
            bmp.Freeze();
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Gimbo Bench");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"Gimbo Bench {DateTime.Now:yyyy-MM-dd HH-mm-ss}.png");
            MainViewModel.SavePng(bmp, file);
            try
            {
                Clipboard.SetImage(bmp);
                _vm.Notice = Core.Util.L.T($"Bildschirmfoto kopiert und gespeichert: {file}", $"Screenshot copied and saved: {file}");
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                // gespeichert ist es; nur die Zwischenablage hielt gerade ein anderes Programm
                _vm.Notice = Core.Util.L.T($"Bildschirmfoto gespeichert: {file} (Zwischenablage war belegt)", $"Screenshot saved: {file} (clipboard was busy)");
            }
            _vm.NoticeIsError = false;
        }
        catch (Exception ex)
        {
            _vm.Notice = ex.Message;
            _vm.NoticeIsError = true;
        }
    }

    private void CloseNotice_Click(object sender, RoutedEventArgs e) => _vm.Notice = "";

    protected override void OnClosing(CancelEventArgs e)
    {
        SavePlace();
        if (!ReallyClose && _vm.Settings.CloseToTray && _vm.Settings.ShowTrayIcon)
        {
            e.Cancel = true;
            Hide();
            HideToTray?.Invoke();
            return;
        }
        if (!ReallyClose && (_vm.IsBusy || _vm.WorldInstalling)
            && !Dialog.Ask(Core.Util.L.T("Ein Test oder Download läuft noch. Abbrechen und beenden?", "A test or download is still running. Cancel it and exit?")))
        {
            e.Cancel = true;
            return;
        }
        Core.Bench.Worlds.WorldRunner.KillRunning(); // sonst liefe eine Welt ohne Gimbo Bench weiter
        _vm.StopWorldInstall();
        base.OnClosing(e);
    }

    private void SavePlace()
    {
        var r = RestoreBounds;
        if (r.IsEmpty) return;
        _vm.Settings.Window = new WindowPlace { Left = r.Left, Top = r.Top, Width = r.Width, Height = r.Height, Maximized = WindowState == WindowState.Maximized };
        _vm.Settings.Save();
    }

    // kleine Laptops oder hohe Skalierung (z. B. 1920×1080 bei 175 % = 1097×617): nie größer als der Bildschirm starten
    private void FitToScreen()
    {
        var wa = SystemParameters.WorkArea;
        MinWidth = Math.Min(MinWidth, wa.Width);
        MinHeight = Math.Min(MinHeight, wa.Height);
        Width = Math.Min(Width, wa.Width);
        Height = Math.Min(Height, wa.Height);
    }

    private void RestorePlace(WindowPlace? p)
    {
        if (p == null || p.Width < MinWidth || p.Height < MinHeight || double.IsNaN(p.Left) || double.IsNaN(p.Top)) return;
        // nur übernehmen, wenn das Fenster noch auf einem vorhandenen Bildschirm liegt
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!screen.IntersectsWith(new Rect(p.Left + 40, p.Top + 10, Math.Max(1, p.Width - 80), 40))) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // gespeichert auf einem größeren Bildschirm (Laptop ohne Monitor, andere Auflösung): auf den Arbeitsbereich zurechtrücken,
        // sonst ragen Titelleiste oder Rand hinaus; auf einem Zweitbildschirm gilt die Fläche aller Bildschirme
        var wa = SystemParameters.WorkArea;
        var area = wa.Contains(new Point(p.Left + p.Width / 2, p.Top + p.Height / 2)) ? wa : screen;
        Width = Math.Max(MinWidth, Math.Min(p.Width, area.Width));
        Height = Math.Max(MinHeight, Math.Min(p.Height, area.Height));
        Left = Math.Clamp(p.Left, area.Left, Math.Max(area.Left, area.Right - Width));
        Top = Math.Clamp(p.Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
        if (p.Maximized) WindowState = WindowState.Maximized;
    }
}
