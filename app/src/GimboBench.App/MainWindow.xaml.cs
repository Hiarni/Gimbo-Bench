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
        RestorePlace(vm.Settings.Window);
        ShowPage(vm.Page);
        vm.PropertyChanged += OnVm;
        vm.WindowResetRequested += () =>
        {
            WindowState = WindowState.Normal;
            Width = 1500;
            Height = 940;
            Left = (SystemParameters.WorkArea.Width - Width) / 2 + SystemParameters.WorkArea.Left;
            Top = (SystemParameters.WorkArea.Height - Height) / 2 + SystemParameters.WorkArea.Top;
        };
        StateChanged += (_, _) => UpdateMaxState();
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
        if (!ReallyClose && _vm.IsBusy && !Dialog.Ask(Core.Util.L.T("Ein Test läuft noch. Abbrechen und beenden?", "A test is still running. Cancel it and exit?")))
        {
            e.Cancel = true;
            return;
        }
        base.OnClosing(e);
    }

    private void SavePlace()
    {
        var r = RestoreBounds;
        if (r.IsEmpty) return;
        _vm.Settings.Window = new WindowPlace { Left = r.Left, Top = r.Top, Width = r.Width, Height = r.Height, Maximized = WindowState == WindowState.Maximized };
        _vm.Settings.Save();
    }

    private void RestorePlace(WindowPlace? p)
    {
        if (p == null || p.Width < MinWidth || p.Height < MinHeight || double.IsNaN(p.Left) || double.IsNaN(p.Top)) return;
        // nur übernehmen, wenn das Fenster noch auf einem vorhandenen Bildschirm liegt
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!screen.IntersectsWith(new Rect(p.Left + 40, p.Top + 10, Math.Max(1, p.Width - 80), 40))) return;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = p.Left;
        Top = p.Top;
        Width = p.Width;
        Height = p.Height;
        if (p.Maximized) WindowState = WindowState.Maximized;
    }
}
