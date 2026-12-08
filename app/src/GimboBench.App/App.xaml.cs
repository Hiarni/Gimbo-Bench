using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GimboBench.App.Services;
using GimboBench.App.ViewModels;
using GimboBench.Core.Bench;
using GimboBench.Core.Results;
using GimboBench.Core.Settings;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App;

/// <summary>
/// Start: <c>--tray</c> nur im Infobereich (Autostart), <c>--screenshots &lt;ordner&gt; --lang de|en</c> Bildschirmfotos aller Seiten mit
/// Beispieldaten (für README und Release), <c>--demo</c> Beispieldaten ohne Messung und ohne zu speichern.
/// </summary>
public partial class App : Application
{
    private SingleInstance? _single;
    private AppSettings _settings = new();
    private MainViewModel? _vm;
    private MainWindow? _window;
    private Tray? _tray;
    private AppRelease? _release;
    private bool _exiting;

    private static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, AppUpdate.ExeName);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        string? shots = Arg(args, "--screenshots");
        bool demo = shots != null || args.Contains("--demo");
        bool tray = args.Contains("--tray");

        // Hilfsprozess mit Administratorrechten: Werte für Übertakter per PawnIO lesen, als JSON ablegen, sofort beenden
        if (Arg(args, "--lowlevel") is { } lowOut)
        {
            GimboBench.Core.LowLevel.LowLevelReader.Dump = args.Contains("--pmdump");
            GimboBench.Core.LowLevel.LowLevelReader.WriteTo(lowOut);
            Shutdown();
            return;
        }

        if (args.Contains("--deinstallieren"))
        {
            InstallInfo.Cleanup(ExePath);
            Shutdown();
            return;
        }

        if (!demo)
        {
            _single = new SingleInstance();
            if (!_single.IsFirst)
            {
                _single.SignalFirst();
                Shutdown();
                return;
            }
            _single.OnShow(() => Dispatcher.BeginInvoke(ShowMainWindow));
            AppUpdate.CleanupOld(ExePath);
            InstallInfo.RefreshVersion(ExePath, MainViewModel.AppVersion);
        }

        _settings = demo ? new AppSettings() : AppSettings.Load();
        var lang = Arg(args, "--lang");
        L.Set(lang == "de" ? UiLanguage.German : lang == "en" ? UiLanguage.English : _settings.Language);

        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true;
            if (_vm != null)
            {
                _vm.Notice = L.T("Unerwarteter Fehler: ", "Unexpected error: ") + ex.Exception.Message;
                _vm.NoticeIsError = true;
            }
        };

        ResultStore store;
        if (demo)
        {
            Machine.UseDemo(Machine.Demo());
            store = new ResultStore(Path.Combine(Path.GetTempPath(), $"gimbo-bench-demo-{Guid.NewGuid():N}.json"));
            foreach (var r in DemoData.Runs()) store.Add(r, 100);
        }
        else
        {
            store = new ResultStore();
        }

        _vm = new MainViewModel(_settings, store, demo);
        _vm.CheckUpdateHandler = manual => CheckUpdateAsync(manual);
        _vm.InstallUpdateHandler = InstallUpdateAsync;
        _vm.SettingsApplied += ApplySettings;
        _vm.BusyChanged += () => _tray?.SetStatus(_vm.IsBusy ? _vm.BusyTitle : "", _vm.IsBusy);
        _vm.RunFinished += run =>
        {
            if (_settings.PlaySound) System.Media.SystemSounds.Asterisk.Play();
            if (_window is not { IsVisible: true })
                _tray?.Balloon(L.T("Komplett-Test fertig", "Full benchmark done"), L.T($"{Fmt.Score(run.Total)} Punkte", $"{Fmt.Score(run.Total)} points"));
        };

        _window = new MainWindow(_vm);
        MainWindow = _window;
        _window.Closed += (_, _) => ExitApp();
        _window.HideToTray += () => _tray?.Balloon("Gimbo Bench", L.T("Läuft im Infobereich weiter.", "Keeps running in the notification area."));

        if (shots != null)
        {
            _ = TakeScreenshotsAsync(shots);
            return;
        }

        _tray = new Tray(_vm, ShowMainWindow, page => { ShowMainWindow(); _vm.Page = page; }, Quit);
        ApplySettings();
        if (!(tray && _settings.ShowTrayIcon)) _window.Show();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        if (_vm == null) return;
        await _vm.StartAsync();
        if (_settings.Updates != UpdateMode.Manual && DateTime.Now - _settings.LastUpdateCheck > TimeSpan.FromHours(6))
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            await CheckUpdateAsync(false);
        }
    }

    private static FrameworkElement? FindNamed(DependencyObject root, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is FrameworkElement { Name: var n } fe && n == name) return fe;
            if (FindNamed(c, name) is { } hit) return hit;
        }
        return null;
    }

    private static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
    {
        for (var p = VisualTreeHelper.GetParent(d); p != null; p = VisualTreeHelper.GetParent(p))
            if (p is T t) return t;
        return null;
    }

    private static string? Arg(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>Einstellungen wirken lassen: Infobereich, Autostart.</summary>
    private void ApplySettings()
    {
        if (_tray != null) _tray.Visible = _settings.ShowTrayIcon;
        if (_vm is { Demo: false })
        {
            if (Autostart.IsOn != _settings.StartWithWindows || _settings.StartWithWindows) Autostart.Set(_settings.StartWithWindows, _settings.StartMinimized && _settings.ShowTrayIcon);
        }
    }

    public void ShowMainWindow()
    {
        if (_window == null || _exiting) return;
        if (!_window.IsVisible) _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    /// <summary>Ganz beenden (Knopf „Beenden“, Menü im Infobereich); fragt, wenn noch ein Test läuft.</summary>
    public void Quit()
    {
        if (_vm is { IsBusy: true })
        {
            ShowMainWindow();
            if (!Dialog.Ask(L.T("Ein Test läuft noch. Abbrechen und beenden?", "A test is still running. Cancel it and exit?"))) return;
        }
        ExitApp();
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        if (_window != null)
        {
            _window.ReallyClose = true;
            if (_window.IsVisible) _window.Close();
        }
        _vm?.Dispose();
        _tray?.Dispose();
        _single?.Dispose();
        Shutdown();
    }

    // ------------------------------------------------------------------ Update

    private async Task CheckUpdateAsync(bool manual)
    {
        if (_vm == null || _vm.Demo) return;
        if (manual) _vm.UpdateStatus = L.T("Suche nach Updates …", "Checking for updates …");
        try
        {
            using var http = AppUpdate.CreateClient();
            int stage = AppUpdate.ParseStage(MainViewModel.AppVersion);
            var found = await AppUpdate.CheckGitHubAsync(http, includePrerelease: _settings.IncludePrerelease || stage < AppUpdate.Final);
            _settings.LastUpdateCheck = DateTime.Now;
            _settings.Save();
            var current = AppUpdate.Norm(typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0));
            _release = AppUpdate.NewerThan(current, stage, found);
            if (_release == null)
            {
                _vm.UpdateAvailable = false;
                _vm.UpdateStatus = L.T("Du hast die neueste Version.", "You have the latest version.");
                return;
            }
            _vm.UpdateAvailable = true;
            _vm.UpdateStatus = L.T($"Neue Version {_release.VersionText} verfügbar.", $"New version {_release.VersionText} available.");
            if (_settings.Updates == UpdateMode.Automatic && !manual && !_vm.IsBusy && AppUpdate.CanWrite(ExePath))
            {
                await InstallUpdateAsync();
                return;
            }
            if (!manual)
            {
                _vm.Notice = L.T($"Gimbo Bench {_release.VersionText} ist da. Einstellungen → Update.", $"Gimbo Bench {_release.VersionText} is available. Settings → Update.");
                _vm.NoticeIsError = false;
            }
        }
        catch (Exception ex)
        {
            if (manual) _vm.UpdateStatus = L.T("Update-Suche fehlgeschlagen: ", "Update check failed: ") + AppUpdate.Describe(ex);
        }
    }

    private bool _installing;

    private async Task InstallUpdateAsync()
    {
        if (_vm == null || _installing || _exiting) return;
        if (_vm.IsBusy)
        {
            _vm.UpdateStatus = L.T("Bitte erst den laufenden Test beenden.", "Please finish the running test first.");
            return;
        }
        if (_release == null) await CheckUpdateAsync(true);
        var release = _release;
        if (release == null) return;
        _installing = true;
        var exe = ExePath;
        try
        {
            _vm.UpdateAvailable = false;
            _vm.UpdateStatus = L.T($"Lade Version {release.VersionText} …", $"Downloading version {release.VersionText} …");
            using var http = AppUpdate.CreateClient();
            var progress = new Progress<double>(p => _vm.UpdateStatus = L.T($"Lade Version {release.VersionText} … {p:P0}", $"Downloading version {release.VersionText} … {p:P0}"));
            var newExe = await AppUpdate.PrepareAsync(http, release, exe, progress);
            if (_vm.IsBusy || _exiting)
            {
                try { File.Delete(newExe); } catch { }
                _vm.UpdateAvailable = true;
                return;
            }
            AppUpdate.Swap(exe, newExe);
            try
            {
                Process.Start(new ProcessStartInfo(exe, _window is { IsVisible: true } ? "" : "--tray") { UseShellExecute = false });
            }
            catch
            {
                AppUpdate.Unswap(exe);
                throw;
            }
            // der Neustart wartet auf die Einzelinstanz: sofort beenden
            ExitApp();
        }
        catch (Exception ex)
        {
            _vm.UpdateAvailable = true;
            _vm.UpdateStatus = L.T("Update fehlgeschlagen: ", "Update failed: ") + AppUpdate.Describe(ex);
        }
        finally
        {
            _installing = false;
        }
    }

    // ------------------------------------------------------------------ Bildschirmfotos

    /// <summary>Jede Seite mit Beispieldaten als PNG (1600 × 1000) in <paramref name="dir"/>, dann beenden.</summary>
    private static void SaveVisual(FrameworkElement e, string file)
    {
        // über einen VisualBrush, damit ein Außenrand (Margin) das Bild nicht verschiebt und abschneidet
        double w = e.ActualWidth, h = e.ActualHeight;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRectangle(new VisualBrush(e), null, new Rect(0, 0, w, h));
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(w * 2), (int)Math.Ceiling(h * 2), 192, 192, PixelFormats.Pbgra32);
        bmp.Render(dv);
        MainViewModel.SavePng(bmp, file);
    }

    private async Task TakeScreenshotsAsync(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var w = _window!;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -4000;
            w.Top = 0;
            w.Width = 1600;
            w.Height = 1000;
            w.ShowInTaskbar = false;
            w.Show();
            await _vm!.StartAsync();
            _vm.ApplyDemoLive();
            string suffix = L.German ? "" : "-en";
            foreach (var shot in new[] { "home", "cpu", "gpu", "mem", "disk", "stress", "results", "results-system", "results-compare", "system", "system-oc", "settings" })
            {
                var page = shot.Split('-')[0];
                w.ShowPageNow(page);
                if (page == "results")
                {
                    _vm.SelectedRun = _vm.History.FirstOrDefault();
                    _vm.DetailTab = shot.EndsWith("-system") ? 1 : 0;
                    _vm.CompareRun = shot.EndsWith("-compare")
                        ? _vm.CompareChoices.FirstOrDefault(c => c.IsImported) ?? _vm.CompareRun
                        : _vm.CompareChoices.FirstOrDefault();
                }
                _vm.ShowAdvanced = shot == "system-oc";
                if (shot == "system-oc")
                {
                    // zur Karte „Für Übertakter“ blättern
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                    if (FindNamed(w, "OcCard") is { } oc && FindAncestor<System.Windows.Controls.ScrollViewer>(oc) is { } sv)
                        sv.ScrollToVerticalOffset(oc.TransformToAncestor((Visual)sv.Content).Transform(new Point(0, 0)).Y - 12);
                }
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                await Task.Delay(400);
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                var root = (FrameworkElement)w.Content;
                var bmp = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(root);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using var f = File.Create(Path.Combine(dir, shot + suffix + ".png"));
                enc.Save(f);
            }
            // Infobereich: Sensor-Karte und Menü
            var flyout = new Views.TrayFlyout(_vm, () => { }, () => { }) { Left = -4000, Top = 0, ShowActivated = false };
            flyout.Show();
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            SaveVisual((FrameworkElement)flyout.Content, Path.Combine(dir, "tray-card" + suffix + ".png"));
            flyout.Close();
            using (var tray = new Tray(_vm, () => { }, _ => { }, () => { }))
            {
                var menu = tray.BuildMenu();
                menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                menu.Arrange(new Rect(menu.DesiredSize));
                menu.UpdateLayout();
                SaveVisual(menu, Path.Combine(dir, "tray-menu" + suffix + ".png"));
            }
            // Teilen-Bilder: einzeln und als Vergleich
            var card = new Views.ShareCard();
            card.Fill(_vm.History[0].Run, null);
            MainViewModel.SavePng(card.Render(), Path.Combine(dir, "share" + suffix + ".png"));
            var cmp = new Views.ShareCard();
            cmp.Fill(_vm.History[0].Run, _vm.History.First(h => h.IsImported).Run);
            MainViewModel.SavePng(cmp.Render(), Path.Combine(dir, "share-compare" + suffix + ".png"));
        }
        catch (Exception ex)
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "error.txt"), ex.ToString());
        }
        finally
        {
            ExitApp();
        }
    }
}
