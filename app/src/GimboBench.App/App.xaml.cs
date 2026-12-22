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
/// Start: <c>--tray</c> nur im Infobereich, <c>--screenshots &lt;ordner&gt; --lang de|en</c> Bildschirmfotos mit Beispieldaten, <c>--demo</c> Beispieldaten ohne Messung und Speichern.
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
    private bool _installFailed;

    /// <summary>
    /// Zahlen und Daten in der Sprache der Oberfläche statt der von Windows; JSON-Dateien schreiben immer invariant.
    /// </summary>
    private static void UseLanguageCulture()
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = L.Culture;
        System.Globalization.CultureInfo.CurrentCulture = L.Culture;
    }

    private static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, AppUpdate.ExeName);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        string? shots = Arg(args, "--screenshots");
        bool demo = shots != null || args.Contains("--demo");
        bool tray = args.Contains("--tray");
        _afterUpdate = args.Contains("--nach-update");
        _rolledBackFrom = Arg(args, "--update-zurueck");
        // Grafikkarten in den Systemangaben in derselben Reihenfolge wie die automatische Wahl im Grafiktest
        GimboBench.Core.SystemInfo.Machine.GpuOrder = GimboBench.Gpu.GpuDevice.NamesByRank;

        // Hilfsprozess mit Administratorrechten: Werte für Übertakter per PawnIO lesen, als JSON ablegen, sofort beenden
        if (Arg(args, "--lowlevel") is { } lowOut)
        {
            // Texte in der Sprache der App, die den Hilfsprozess gestartet hat
            var helperLang = Arg(args, "--lang");
            L.Set(L.Parse(helperLang, UiLanguage.Auto));
            UseLanguageCulture();
            GimboBench.Core.LowLevel.LowLevelReader.Dump = args.Contains("--pmdump");
            GimboBench.Core.LowLevel.LowLevelReader.WriteTo(lowOut);
            Shutdown();
            return;
        }

        // Sensor-Helfer (über die Windows-Aufgabe mit Adminrechten gestartet): bedient die App, bis keine mehr verbunden ist
        if (args.Contains("--sensors"))
        {
            GimboBench.Core.LowLevel.SensorService.Run(Arg(args, "--sensors"));
            Shutdown();
            return;
        }

        // Einmalige Freigabe für den Sensor-Helfer (Prozess mit Adminrechten): Kopie und Aufgabe anlegen bzw. entfernen
        if (Arg(args, "--install-sensors") is { } sid)
        {
            int rc = 0;
            try
            {
                GimboBench.Core.LowLevel.SensorSetup.Install(ExePath, ViewModels.MainViewModel.AppVersion, sid, Arg(args, "--user") ?? Environment.UserName);
            }
            catch
            {
                rc = 1;
            }
            Shutdown(rc);
            return;
        }
        // beim Deinstallieren ohne Adminrechte: nur dann nach ihnen fragen, wenn der Helfer für dieses Konto eingerichtet ist
        if (args.Contains("--sensoren-pruefen"))
        {
            if (GimboBench.Core.LowLevel.SensorSetup.IsInstalled())
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo(ExePath, GimboBench.Core.LowLevel.SensorSetup.UninstallArgs) { UseShellExecute = true, Verb = "runas" });
                    p?.WaitForExit();
                }
                catch { } // Adminrechte abgelehnt: Helfer bleibt, wie bisher
            }
            Shutdown();
            return;
        }
        if (args.Contains("--uninstall-sensors"))
        {
            GimboBench.Core.LowLevel.SensorSetup.Uninstall(Arg(args, "--user") ?? Environment.UserName);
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
            // nach einem Update startet die neue Fassung, während die alte sich noch beendet: kurz warten statt aufgeben
            _single = new SingleInstance(_afterUpdate ? TimeSpan.FromSeconds(15) : TimeSpan.Zero);
            if (!_single.IsFirst)
            {
                if (_single.Elevated)
                    Dialog.Info(L.T("Gimbo Bench läuft schon, als Administrator gestartet. Bitte dieses Fenster verwenden oder es zuerst beenden.",
                                    "Gimbo Bench is already running, started as administrator. Please use that window or close it first."));
                _single.SignalFirst();
                Shutdown();
                return;
            }
            _single.OnShow(() => Dispatcher.BeginInvoke(ShowMainWindow));
            if (RollBackUnconfirmedUpdate()) return;
            InstallInfo.RefreshVersion(ExePath, MainViewModel.AppVersion);
        }

        _settings = demo ? new AppSettings { ReadOnly = true } : AppSettings.Load();
        if (_rolledBackFrom != null && !demo)
        {
            _settings.SkippedUpdate = _rolledBackFrom;
            _settings.Save();
        }
        var lang = Arg(args, "--lang");
        L.Set(L.Parse(lang, _settings.Language));
        UseLanguageCulture();

        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true;
            if (_vm != null && _window != null)
            {
                _vm.Notice = L.T("Unerwarteter Fehler: ", "Unexpected error: ") + ex.Exception.Message;
                _vm.NoticeIsError = true;
            }
            else
            {
                // noch kein Fenster: nicht unsichtbar weiterlaufen (das würde jeden weiteren Start blockieren)
                FailStart(ex.Exception);
            }
        };

        try
        {
            StartMain(args, shots, demo, tray);
            // nach einem Update bleibt die alte EXE (.old) der Weg zurück, bis Hardware und Sensoren gelesen sind (ConfirmStart)
            if (!demo && !_unconfirmed) AppUpdate.CleanupOld(ExePath);
        }
        catch (Exception ex)
        {
            FailStart(ex);
        }
    }

    /// <summary>Start ging schief: Meldung zeigen und sauber beenden, damit die Einzelinstanz-Sperre frei wird.</summary>
    private void FailStart(Exception ex)
    {
        if (_exitingAfterFailure) return;
        _exitingAfterFailure = true;
        // nicht bestätigen: das Beenden schließt das Fenster, und ExitApp hielte den Start sonst für gelungen und löschte die alte EXE
        _unconfirmed = false;
        // gleich nach einem Update: zur vorigen Version zurück, sonst bliebe nur eine EXE, die nie startet und nie wieder nach Updates sucht
        bool back = _afterUpdate && File.Exists(ExePath + ".old");
        if (back)
        {
            try { AppUpdate.Unswap(ExePath); } catch { back = false; }
        }
        try
        {
            Dialog.Error(L.T("Gimbo Bench konnte nicht starten: ", "Gimbo Bench could not start: ") + ex.Message +
                         (back ? L.T(" Die vorige Version wird wieder gestartet.", " The previous version is started again.") : ""));
        }
        catch { }
        try { _tray?.Dispose(); } catch { }
        if (back) RestartPrevious(MainViewModel.AppVersion);
        _single?.Dispose();
        _single = null;
        Shutdown(1);
    }

    /// <summary>Vorige Version starten; sie markiert <paramref name="failed"/> als übersprungen. Erst nach dem Freigeben der Einzelinstanz:
    /// die vorige Version wartet mit --nach-update höchstens 15 s darauf.</summary>
    private void RestartPrevious(string failed)
    {
        _single?.Dispose();
        _single = null;
        try { Process.Start(new ProcessStartInfo(ExePath, $"--nach-update --update-zurueck {failed}") { UseShellExecute = false }); } catch { }
    }

    /// <summary>
    /// Erster Start nach einem Update, noch nicht bestätigt. Die Markierung neben der EXE überlebt einen Absturz nach dem ersten Bild
    /// (Treiber, Sensoren), den <see cref="FailStart"/> nicht mehr sieht: steht sie beim nächsten Start noch, geht es zur vorigen Version zurück.
    /// </summary>
    private bool _unconfirmed;

    private string StartMark => ExePath + ".pruefen";

    /// <summary>true: zur vorigen Version zurückgekehrt, dieser Prozess beendet sich.</summary>
    private bool RollBackUnconfirmedUpdate()
    {
        if (_afterUpdate)
        {
            try
            {
                if (File.Exists(ExePath + ".old"))
                {
                    File.WriteAllText(StartMark, MainViewModel.AppVersion);
                    _unconfirmed = true;
                }
            }
            catch
            {
                // ohne Markierung bleibt der Rückweg nur über FailStart
            }
            return false;
        }
        if (!File.Exists(StartMark)) return false;
        string? mark = null;
        try { mark = File.ReadAllText(StartMark); } catch { }
        if (!AppUpdate.ShouldRollBack(mark, MainViewModel.AppVersion, File.Exists(ExePath + ".old")))
        {
            try { File.Delete(StartMark); } catch { }
            return false;
        }
        try
        {
            AppUpdate.Unswap(ExePath);
        }
        catch
        {
            // z. B. EXE kurz vom Virenscanner gesperrt: Markierung und vorige Version behalten, der nächste Start versucht es wieder
            _unconfirmed = true;
            return false;
        }
        try { File.Delete(StartMark); } catch { }
        RestartPrevious(MainViewModel.AppVersion);
        Shutdown(1);
        return true;
    }

    /// <summary>Hardware und Sensoren gelesen oder sauber beendet: die neue Version läuft, die alte darf weg.</summary>
    private void ConfirmStart()
    {
        if (!_unconfirmed) return;
        _unconfirmed = false;
        try { File.Delete(StartMark); } catch { }
        AppUpdate.CleanupOld(ExePath);
    }

    private bool _exitingAfterFailure;
    private bool _afterUpdate;
    private string? _rolledBackFrom;

    private void StartMain(string[] args, string? shots, bool demo, bool tray)
    {
        ResultStore store;
        if (demo)
        {
            Machine.UseDemo(Machine.Demo());
            var demoFile = Path.Combine(Path.GetTempPath(), $"gimbo-bench-demo-{Guid.NewGuid():N}.json");
            AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { File.Delete(demoFile); } catch { } };
            store = new ResultStore(demoFile);
            foreach (var r in DemoData.Runs()) store.Add(r, 100);
        }
        else
        {
            store = new ResultStore();
        }

        _vm = new MainViewModel(_settings, store, demo);
        // nach einem Absturz kann mehreres zugleich kaputt sein: alle Meldungen zeigen, nicht nur die letzte
        var startProblems = new List<string>();
        if (_rolledBackFrom != null)
            startProblems.Add(L.T($"Version {_rolledBackFrom} ließ sich nicht starten, diese Version läuft wieder. Sie wird nicht erneut automatisch installiert.",
                                  $"Version {_rolledBackFrom} failed to start, this version is running again. It will not be installed automatically again."));
        if (_settings.RecoveredFromBadFile)
            startProblems.Add(L.T("Die Einstellungen waren unlesbar und wurden zurückgesetzt (die alte Datei liegt als „settings.json.kaputt-…“ daneben).",
                                  "The settings were unreadable and have been reset (the old file was kept as “settings.json.kaputt-…”)."));
        if (_settings.LoadFailed)
            startProblems.Add(L.T("Die Einstellungen sind gesperrt oder nicht lesbar: Änderungen werden in dieser Sitzung nicht gespeichert, Löschen geht erst wieder nach einem Neustart. Bitte Gimbo Bench neu starten.",
                                  "The settings are locked or unreadable: changes are not saved in this session, deleting works again only after a restart. Please restart Gimbo Bench."));
        if (store.RecoveredFromBadFile)
            startProblems.Add(L.T("Die Ergebnisdatei war unlesbar und wurde beiseitegelegt (als „results.json.kaputt-…“ im selben Ordner). Der Verlauf beginnt neu.",
                                  "The results file was unreadable and was set aside (as “results.json.kaputt-…” in the same folder). The history starts over."));
        if (store.ReadOnly)
            startProblems.Add(L.T("Die Ergebnisdatei ist gesperrt: Ergebnisse werden in dieser Sitzung nicht gespeichert. Bitte Gimbo Bench neu starten.",
                                  "The results file is locked: results are not saved in this session. Please restart Gimbo Bench."));
        if (startProblems.Count > 0)
        {
            _vm.Notice = string.Join(" ", startProblems);
            _vm.NoticeIsError = true;
        }
        _vm.CheckUpdateHandler = manual => CheckUpdateAsync(manual);
        _vm.InstallUpdateHandler = () => InstallUpdateAsync(fresh: true);
        _vm.SettingsApplied += ApplySettings;
        _vm.BusyChanged += () => _tray?.SetStatus(_vm.IsBusy ? _vm.BusyTitle : "");
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.WorldInstallText) && !_vm.IsBusy)
                _tray?.SetStatus(_vm.WorldInstallText.Length > 0 ? "Wildwerk · " + _vm.WorldInstallText : "");
        };
        _vm.WorldInstallFinished += (ok, text) =>
        {
            if (_settings.PlaySound) (ok ? System.Media.SystemSounds.Asterisk : System.Media.SystemSounds.Hand).Play();
            if (_window is not { IsActive: true })
                _tray?.Balloon(ok ? L.T("Download fertig", "Download complete") : L.T("Download gescheitert", "Download failed"), text);
        };
        _vm.RunFinished += run =>
        {
            if (_settings.PlaySound) System.Media.SystemSounds.Asterisk.Play();
            if (_window is not { IsVisible: true })
                _tray?.Balloon(L.T("Komplett-Test fertig", "Full benchmark done"), run.Total > 0 ? L.T($"{Fmt.Score(run.Total)} Punkte", $"{Fmt.Score(run.Total)} points") : L.T("Ohne Gesamtwert, Details in der App", "No total score, details in the app"));
        };
        _vm.RunFailed += reason =>
        {
            if (_settings.PlaySound) System.Media.SystemSounds.Hand.Play();
            if (_window is not { IsVisible: true }) _tray?.Balloon(L.T("Komplett-Test ohne Ergebnis", "Full benchmark without a result"), reason);
        };
        _vm.StressFinished += verdict =>
        {
            if (_window is not { IsVisible: true })
                _tray?.Balloon(L.T("Stabilitätstest beendet", "Stability test finished"), verdict);
        };

        // Schalter (WPF-UI) folgen sonst der Windows-Akzentfarbe
        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(System.Windows.Media.Color.FromRgb(0x8E, 0x99, 0xB0), Wpf.Ui.Appearance.ApplicationTheme.Dark);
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
        // Startprobleme (Verlauf weg, nichts wird gespeichert) nicht ungesehen im versteckten Fenster ausblenden lassen
        if (!(tray && _settings.ShowTrayIcon) || startProblems.Count > 0) _window.Show();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        if (_vm == null) return;
        try
        {
            await _vm.StartAsync();
        }
        catch (Exception ex)
        {
            // trotzdem weiter zur Update-Suche: sonst käme auf diesem PC nie die Version, die den Fehler behebt
            // anhängen: eine Warnung vom Start (results.json gesperrt) soll nicht verschwinden
            _vm.Notice = (_vm.Notice.Length > 0 ? _vm.Notice + " " : "")
                         + L.T("Hardware und Sensoren ließen sich nicht ganz lesen: ", "Hardware and sensors could not be read completely: ") + ex.Message;
            _vm.NoticeIsError = true;
        }
        ConfirmStart();
        await Task.Delay(TimeSpan.FromSeconds(4));
        await CheckUpdateIfDueAsync();
        // läuft die App tagelang im Infobereich (Autostart), alle 6 Stunden erneut, nur wenn gerade kein Test läuft
        var timer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        timer.Tick += async (_, _) => await CheckUpdateIfDueAsync();
        timer.Start();
    }

    private async Task CheckUpdateIfDueAsync()
    {
        var since = DateTime.Now - _settings.LastUpdateCheck; // negativ: die Uhr stand bei der letzten Suche in der Zukunft, dann jetzt suchen
        if (_vm is { CanStart: true } && _settings.Updates != UpdateMode.Manual && (since > TimeSpan.FromHours(6) || since < TimeSpan.Zero))
            await CheckUpdateAsync(false);
    }

    private static FrameworkElement? FindNamed(DependencyObject root, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is FrameworkElement { Name: var n } fe && n == name) return fe;
            // „group:gpu“: die Karte einer Gruppe der Systemseite
            if (name.StartsWith("group:", StringComparison.Ordinal) && c is System.Windows.Controls.ContentPresenter { Content: Core.SystemInfo.InfoGroup g } cp && g.Key == name[6..]) return cp;
            if (FindNamed(c, name) is { } hit) return hit;
        }
        return null;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) yield return t;
            foreach (var d in Descendants<T>(c)) yield return d;
        }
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

    private void ApplySettings()
    {
        if (_tray != null) _tray.Visible = _settings.ShowTrayIcon;
        // unlesbare Einstellungen: hier stehen dann nur Standardwerte, der Autostart ginge sonst still aus
        if (_vm is { Demo: false } && !_settings.LoadFailed)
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

    /// <summary>Ganz beenden; fragt, wenn noch ein Test läuft.</summary>
    public void Quit()
    {
        if (_vm is { IsBusy: true } or { WorldInstalling: true })
        {
            ShowMainWindow();
            if (!Dialog.Ask(L.T("Ein Test oder Download läuft noch. Abbrechen und beenden?", "A test or download is still running. Cancel it and exit?"))) return;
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
        // sauber beendet ist kein Absturz: sonst ginge ein schnelles Schließen gleich nach dem Update als gescheitert zurück
        ConfirmStart();
        // bei verstecktem Fenster läuft OnClosing nicht: den Download hier sauber anhalten, damit der Stand gesichert ist
        _vm?.StopWorldInstall();
        _vm?.Dispose();
        _tray?.Dispose();
        _single?.Dispose();
        Shutdown();
    }

    private async Task CheckUpdateAsync(bool manual)
    {
        // während ein Update lädt, brächte eine neue Suche die Anzeige durcheinander („verfügbar“ und „Lade …“ abwechselnd)
        if (_vm == null || _vm.Demo || _installing) return;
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
            // ohne Gimbo-Signatur nicht anbieten: weder als Hinweis noch über die Download-Seite (Signieren vergessen oder untergeschoben)
            if (_release.Unsigned)
            {
                var unsigned = _release.VersionText;
                _release = null;
                _vm.UpdateAvailable = false;
                _vm.UpdateStatus = L.T($"Version {unsigned} trägt keine gültige Gimbo-Signatur und wird nicht angeboten.",
                                       $"Version {unsigned} has no valid Gimbo signature and is not offered.");
                return;
            }
            _vm.UpdateAvailable = true;
            _vm.UpdateStatus = L.T($"Neue Version {_release.VersionText} verfügbar.", $"New version {_release.VersionText} available.");
            _vm.UpdateNotesTitle = L.T($"Neuerungen in {_release.VersionText}", $"What's new in {_release.VersionText}");
            _vm.UpdatePoints = _release.Points ?? [];
            bool skipped = AppUpdate.SameRelease(_settings.SkippedUpdate, _release);
            if (_settings.Updates == UpdateMode.Automatic && !manual && _vm.CanStart && !skipped && AppUpdate.CanWrite(ExePath))
            {
                await InstallUpdateAsync(fresh: false); // eben gesucht: kein zweiter Abruf, der still scheitern könnte
                // gescheitert: sagen, warum, statt still auf der alten Version zu bleiben (verschoben wegen eines Tests ist kein Fehler)
                if (_installFailed && !_exiting) Announce(_vm.UpdateStatus + L.T(" Einstellungen → Update.", " Settings → Update."), error: true);
                return;
            }
            // eine zurückgenommene Version nicht wieder anpreisen: wer dem Hinweis folgt, landet in derselben Rücknahme
            if (!manual && !skipped)
                Announce(L.T($"Gimbo Bench {_release.VersionText} ist da. Einstellungen → Update.", $"Gimbo Bench {_release.VersionText} is available. Settings → Update."), error: false);
        }
        catch (Exception ex)
        {
            if (manual) _vm.UpdateStatus = L.T("Update-Suche fehlgeschlagen: ", "Update check failed: ") + AppUpdate.Describe(ex);
        }
    }

    private bool _installing;
    private string? _announced;

    /// <summary>Update-Hinweis zeigen, ohne eine stehende Warnung (results.json gesperrt, Einstellungen unlesbar) zu verdrängen.</summary>
    private void Announce(string text, bool error)
    {
        // im Infobereich sähe niemand die Meldung im Fenster; dieselbe nur einmal, gesucht wird alle paar Stunden
        if (!_vm!.WindowShown && text != _announced) _tray?.Balloon("Gimbo Bench", text);
        _announced = text;
        if (_vm.NoticeIsError && _vm.Notice.Length > 0)
        {
            // der Setter von Notice macht jede Meldung erst zum Hinweis: rot bleibt sie nur, wenn es danach wieder gesetzt wird
            if (!_vm.Notice.Contains(text)) _vm.Notice += " " + text;
            _vm.NoticeIsError = true;
            return;
        }
        _vm.Notice = text;
        _vm.NoticeIsError = error;
    }

    /// <param name="fresh">Vorher neu suchen (Knopf „Jetzt aktualisieren“: das letzte Ergebnis kann Stunden alt sein).</param>
    private async Task InstallUpdateAsync(bool fresh)
    {
        if (_vm == null || _installing || _exiting) return;
        _installFailed = false;
        // auch nicht während Wildwerk lädt oder entpackt: der Neustart bräche das still ab
        if (!_vm.CanStart)
        {
            _vm.UpdateStatus = L.T("Bitte erst den laufenden Test oder Download beenden.", "Please finish the running test or download first.");
            return;
        }
        // von Hand: frisch suchen, das letzte Ergebnis kann Stunden alt sein (Vorabversionen inzwischen abgeschaltet, Release neu signiert)
        if (fresh)
        {
            _release = null;
            await CheckUpdateAsync(true);
            // während des Suchens hat die automatische Suche schon begonnen: zwei Updates schrieben in dieselbe .new
            if (_installing || _exiting) return;
        }
        var release = _release;
        if (release == null) return;
        var exe = ExePath;
        if (!AppUpdate.CanWrite(exe))
        {
            // für alle Benutzer unter „Programme“ installiert: ohne Administratorrechte kann sich das Programm nicht selbst ersetzen
            _vm.UpdateStatus = L.T($"Version {release.VersionText}: Gimbo Bench ist für alle Benutzer installiert und lässt sich nur mit dem Setup aktualisieren. Die Download-Seite ist geöffnet.",
                                   $"Version {release.VersionText}: Gimbo Bench is installed for all users and can only be updated with the setup. The download page is open.");
            MainViewModel.Open(release.Page);
            return;
        }
        _installing = true;
        try
        {
            _vm.UpdateAvailable = false;
            _vm.UpdateStatus = L.T($"Lade Version {release.VersionText} …", $"Downloading version {release.VersionText} …");
            using var http = AppUpdate.CreateClient();
            var progress = new Progress<double>(p => _vm.UpdateStatus = L.T($"Lade Version {release.VersionText} … {p:P0}", $"Downloading version {release.VersionText} … {p:P0}"));
            var newExe = await AppUpdate.PrepareAsync(http, release, exe, progress);
            if (!_vm.CanStart || _exiting)
            {
                // während des Ladens wurde ein Test oder Download gestartet: später noch einmal, sonst stünde hier „Lade … 100 %“
                try { File.Delete(newExe); } catch { }
                _vm.UpdateAvailable = true;
                _vm.UpdateStatus = L.T($"Neue Version {release.VersionText} verfügbar.", $"New version {release.VersionText} available.");
                return;
            }
            AppUpdate.Swap(exe, newExe);
            try
            {
                Process.Start(new ProcessStartInfo(exe, _window is { IsVisible: true } ? "--nach-update" : "--nach-update --tray") { UseShellExecute = false });
            }
            catch
            {
                AppUpdate.Unswap(exe);
                throw;
            }
            // die neue Fassung wartet (--nach-update) bis zu 15 s, bis diese hier beendet ist
            ExitApp();
        }
        catch (Exception ex)
        {
            _installFailed = true;
            _vm.UpdateAvailable = true;
            _vm.UpdateStatus = L.T("Update fehlgeschlagen: ", "Update failed: ") + AppUpdate.Describe(ex);
        }
        finally
        {
            _installing = false;
        }
    }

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
            // Breite zum Prüfen anderer Fenstergrößen: GIMBO_SHOT_WIDTH (Standard 1600)
            w.Width = int.TryParse(Environment.GetEnvironmentVariable("GIMBO_SHOT_WIDTH"), out var sw) && sw >= 1080 ? sw : 1600;
            w.Height = 1000;
            w.ShowInTaskbar = false;
            w.Show();
            await _vm!.StartAsync();
            _vm.ApplyDemoLive();
            string suffix = L.German ? "" : "-en";
            foreach (var shot in new[] { "home", "cpu", "gpu", "gpu-tour", "gpu-worlds", "gpu-report", "gpu-report-zone", "mem", "disk", "stress", "results", "results-system", "results-compare", "results-similar", "online", "system", "system-adv", "system-ram", "system-oc", "system-gpu", "system-smart", "settings", "settings-update" })
            {
                var page = shot.Split('-')[0];
                w.ShowPageNow(page);
                if (page == "results")
                {
                    _vm.SelectedRun = _vm.History.FirstOrDefault();
                    _vm.DetailTab = shot.EndsWith("-system") ? 1 : shot.EndsWith("-similar") ? 2 : 0;
                    _vm.CompareRun = shot.EndsWith("-compare")
                        ? _vm.CompareChoices.FirstOrDefault(c => c.IsImported) ?? _vm.CompareRun
                        : _vm.CompareChoices.FirstOrDefault();
                }
                // Bericht der Weltenreise: ganze Reise mit markierter Stelle, eine Zone mit Ruckler
                _vm.TourReport = null;
                if (shot.StartsWith("gpu-report") && _vm.Tour?.Report is { } rep)
                {
                    var first = rep.Stutters().FirstOrDefault();
                    _vm.OpenTourReportCommand.Execute(first?.Frame ?? rep.All.Length / 3);
                    if (shot.EndsWith("-zone") && _vm.TourReport is { } tv) tv.Zone = first?.Zone ?? 0;
                }
                _vm.ShowAdvanced = shot is "system-oc" or "system-adv" or "system-gpu" or "system-ram";
                _vm.SystemArea = shot == "system-ram" ? "ram" : "";
                string? target = null;
                if (shot == "settings-update")
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                    if (FindNamed(w, "TabUpdate") is System.Windows.Controls.Primitives.ToggleButton tab) tab.IsChecked = true;
                    // Beispiel-Update: die nächste Version nach der installierten, nie eine ältere
                    var cur = System.Version.Parse(ViewModels.MainViewModel.AppVersion.Split('-')[0]);
                    var next = $"{cur.Major}.{cur.Minor + 1}.0";
                    _vm.UpdateStatus = L.T($"Neue Version {next} verfügbar.", $"New version {next} available.");
                    _vm.UpdateNotesTitle = L.T($"Neuerungen in {next}", $"What's new in {next}");
                    _vm.UpdatePoints = [L.T("Beispiel: So erscheinen die Neuerungen eines gefundenen Updates, direkt aus seinen Release-Notizen", "Example: this is how the news of an update shows up, straight from its release notes")];
                    _vm.UpdateAvailable = true;
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                    if (FindNamed(w, "ChangelogNow") is System.Windows.Controls.Expander now) now.IsExpanded = true;
                    if (FindNamed(w, "ChangelogEarlier") is System.Windows.Controls.Expander earlier) earlier.IsExpanded = true;
                }
                target ??= shot switch { "system-oc" => "OcCard", "system-gpu" => "group:gpu", "system-smart" => "group:smart", "gpu-tour" => "TourResult", "gpu-worlds" => "TourParts", _ => null };
                if (target != null)
                {
                    await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                    if (FindNamed(w, target) is { } oc && FindAncestor<System.Windows.Controls.ScrollViewer>(oc) is { } sv)
                        sv.ScrollToVerticalOffset(oc.TransformToAncestor((Visual)sv.Content).Transform(new Point(0, 0)).Y - 12);
                }
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                // Positionslinie mit Detailkarte zeigen (die Maus fehlt beim Bildschirmfoto)
                if (shot is "gpu-tour" or "gpu-report" or "gpu-report-zone")
                {
                    var host = shot == "gpu-tour" ? FindNamed(w, "TourResult") : Descendants<Views.TourReportPanel>(w).FirstOrDefault();
                    if (host != null && Descendants<Controls.TourChart>(host).FirstOrDefault() is { } chart) chart.PreviewAt(chart.ActualWidth * (shot == "gpu-report-zone" ? 0.62 : 0.41));
                }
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
            // Erklärungen beim Darüberfahren (Tooltips sind eigene Fenster und fehlen sonst auf den Bildern)
            {
                var strip = new System.Windows.Controls.WrapPanel { Width = 1240, Background = (Brush)FindResource("Bg1") };
                foreach (var (de, v) in new[] { ("tCL", "30"), ("tREFI", "11700"), ("Infinity Fabric (FCLK)", "2 000 MHz"), ("Resizable BAR", "an") })
                {
                    var row = new Core.SystemInfo.InfoRow(de, de, v);
                    // wie die Vorlage des Tooltips in App.xaml (Fläche, Rand, Zeilenumbruch)
                    var cc = new System.Windows.Controls.ContentControl { Content = row, ContentTemplate = (DataTemplate)FindResource("HintTip"), FontFamily = (FontFamily)FindResource("UiFont"), FontSize = 12.5, Foreground = (Brush)FindResource("Text1") };
                    var wrap = new Style(typeof(System.Windows.Controls.TextBlock));
                    wrap.Setters.Add(new Setter(System.Windows.Controls.TextBlock.TextWrappingProperty, TextWrapping.Wrap));
                    wrap.Setters.Add(new Setter(System.Windows.Controls.TextBlock.LineHeightProperty, 18.0));
                    cc.Resources.Add(typeof(System.Windows.Controls.TextBlock), wrap);
                    strip.Children.Add(new System.Windows.Controls.Border { Width = 294, Margin = new Thickness(8), Padding = new Thickness(11, 8, 11, 8), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Background = (Brush)FindResource("Bg3"), BorderBrush = (Brush)FindResource("Stroke2"), VerticalAlignment = VerticalAlignment.Top, Child = cc });
                }
                strip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                strip.Arrange(new Rect(strip.DesiredSize));
                strip.UpdateLayout();
                SaveVisual(strip, Path.Combine(dir, "hints" + suffix + ".png"));
            }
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
