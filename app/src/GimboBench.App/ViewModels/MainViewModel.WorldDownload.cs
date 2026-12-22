using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.Bench.Worlds;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Wildwerk laden, prüfen, entpacken und wieder entfernen.</summary>
public partial class MainViewModel
{
    private CancellationTokenSource? _worldCts;

    /// <summary>Lädt, prüft oder entpackt gerade: kein Test daneben (Laufwerk und Leitung wären belegt, die Welt halb da).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanStart), nameof(CanDownloadTour), nameof(TourDownloadLabel), nameof(TaskbarProgress))]
    private bool _worldInstalling;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TaskbarProgress))]
    private double _worldInstallFraction;

    /// <summary>Fortschritt in der Taskleiste, solange geladen wird.</summary>
    public System.Windows.Shell.TaskbarItemProgressState TaskbarProgress => WorldInstalling
        ? System.Windows.Shell.TaskbarItemProgressState.Normal : System.Windows.Shell.TaskbarItemProgressState.None;

    /// <summary>Fertig (true) oder gescheitert (false), mit Text für die Benachrichtigung; nicht beim Anhalten.</summary>
    public event Action<bool, string>? WorldInstallFinished;
    [ObservableProperty] private string _worldInstallText = "";

    private static WorldPackage TourPackage => WorldInstaller.Wildwerk;

    /// <summary>Wildwerk fehlt oder es gibt eine neuere Fassung.</summary>
    public bool TourDownloadAvailable => WorldInstaller.IsNewer(TourPackage, TourWorld?.Info);

    public bool CanDownloadTour => TourDownloadAvailable && !WorldInstalling;

    /// <summary>Installiert im Benutzerordner (also von hier geladen) und damit entfernbar.</summary>
    public bool CanRemoveTour => !Demo && TourWorld is { } w && WorldInstaller.IsUserWorld(w.Info) && !WorldInstalling;

    public string TourDownloadLabel
    {
        get
        {
            long have = WorldInstaller.Resumable(TourPackage);
            if (TourWorld != null) return L.T($"Auf {TourPackage.Version} aktualisieren · {WorldInstaller.Gb(TourPackage.Size)}", $"Update to {TourPackage.Version} · {WorldInstaller.Gb(TourPackage.Size)}");
            // ganz geladen, nur Prüfen oder Entpacken angehalten: nichts mehr zu laden
            if (have >= TourPackage.Size) return L.T("Installation fortsetzen", "Resume installation");
            if (have > 0) return L.T($"Download fortsetzen · noch {WorldInstaller.Gb(TourPackage.Size - have)}", $"Resume download · {WorldInstaller.Gb(TourPackage.Size - have)} left");
            return L.T($"Wildwerk laden · {WorldInstaller.Gb(TourPackage.Size)}", $"Download Wildwerk · {WorldInstaller.Gb(TourPackage.Size)}");
        }
    }

    /// <summary>Platzbedarf unter dem Knopf, damit niemand mitten im Entpacken auf eine volle Platte läuft.</summary>
    public string TourDownloadHint => L.T(
        $"Braucht während der Installation {WorldInstaller.Gb(WorldInstaller.NeededSpace(TourPackage))} freien Platz, danach {WorldInstaller.Gb(TourPackage.Unpacked)}. Geprüft mit fester Prüfsumme.",
        $"Needs {WorldInstaller.Gb(WorldInstaller.NeededSpace(TourPackage))} free space while installing, {WorldInstaller.Gb(TourPackage.Unpacked)} afterwards. Verified against a fixed checksum.");

    private void RefreshTourDownload()
    {
        OnPropertyChanged(nameof(TourDownloadAvailable));
        OnPropertyChanged(nameof(CanDownloadTour));
        OnPropertyChanged(nameof(CanRemoveTour));
        OnPropertyChanged(nameof(TourDownloadLabel));
        OnPropertyChanged(nameof(TourDownloadHint));
        // Welt aktuell: ein liegengebliebener Download oder eine alte Welt (Absturz zwischen Tausch und Aufräumen) belegt sonst Gigabytes für immer
        // im Hintergrund: alte Welten sind Gigabytes, das Fenster stünde sonst still. Beiseitegeschobene und halb Entpacktes immer
        // (auch nach dem Entfernen oder einem Absturz), den geladenen Teil zum Fortsetzen nur bei aktueller Welt
        if (!Demo && !WorldInstalling)
        {
            var p = TourPackage;
            bool current = !TourDownloadAvailable;
            _ = Task.Run(() =>
            {
                try
                {
                    if (current) WorldInstaller.Cleanup(p);
                    else WorldInstaller.ClearLeftovers(p);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // nur Aufräumen: ein gesperrter Ordner darf weder den Start noch das Entfernen aufhalten
                }
            });
        }
    }

    [RelayCommand]
    private async Task DownloadTour()
    {
        if (Demo || !CanDownloadTour || !CanStart) return;
        WorldInstalling = true;
        KeepAwake.Set(true); // 7 GB dauern bis zu Stunden, ohne Eingaben schliefe der PC mittendrin ein
        _worldCts = new CancellationTokenSource();
        WorldInstallFraction = 0;
        WorldInstallText = L.T("Verbinde …", "Connecting …");
        var progress = new Progress<WorldInstallStatus>(ShowInstall);
        try
        {
            using var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(30) }) { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GimboBench/" + AppVersion);
            // ganz im Hintergrund: schon das Aufräumen alter Reste vor dem ersten Laden kann Gigabytes löschen
            var pkg = TourPackage;
            var token = _worldCts.Token;
            await Task.Run(() => WorldInstaller.InstallAsync(http, pkg, progress, token));
            LoadWorlds(); // lädt über RefreshPrevious auch die Weltenreise neu
            Notice = L.T("Wildwerk ist installiert. „Weltenreise starten“ misst jetzt alle drei Zonen.", "Wildwerk is installed. “Start world tour” now measures all three zones.");
            NoticeIsError = false;
            WorldInstallFinished?.Invoke(true, L.T("Wildwerk ist installiert und bereit.", "Wildwerk is installed and ready."));
        }
        catch (OperationCanceledException)
        {
            Notice = L.T("Angehalten. Beim nächsten Mal geht es mit dem schon Geladenen weiter.", "Paused. Next time it continues with what is already downloaded.");
            NoticeIsError = false;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Notice = L.T("Wildwerk nicht installiert: ", "Wildwerk not installed: ") + e.Message;
            NoticeIsError = true;
            WorldInstallFinished?.Invoke(false, Notice);
        }
        finally
        {
            KeepAwake.Set(false);
            _worldCts.Dispose();
            _worldCts = null;
            WorldInstalling = false;
            WorldInstallText = "";
            RefreshTourDownload();
        }
    }

    [RelayCommand]
    private void CancelTourDownload() => _worldCts?.Cancel();

    /// <summary>Beim Beenden: laufenden Download anhalten (sein Stand ist gesichert).</summary>
    public void StopWorldInstall() => _worldCts?.Cancel();

    [RelayCommand]
    private void RemoveTour()
    {
        if (!CanRemoveTour || IsBusy || TourWorld is not { } w) return;
        if (!Dialog.Confirm(L.T($"Wildwerk entfernen? Das gibt {WorldInstaller.Gb(TourPackage.Unpacked)} frei. Deine Ergebnisse bleiben, laden kannst du die Welt jederzeit wieder.",
                                $"Remove Wildwerk? This frees {WorldInstaller.Gb(TourPackage.Unpacked)}. Your results stay, and you can download the world again at any time."),
                            L.T("Entfernen", "Remove"))) return;
        try
        {
            WorldInstaller.Remove(w.Info);
            _ = Task.Run(WorldInstaller.DeleteOld);
            Notice = L.T("Wildwerk entfernt.", "Wildwerk removed.");
            NoticeIsError = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Notice = L.T("Wildwerk ließ sich nicht ganz entfernen: ", "Wildwerk could not be removed completely: ") + e.Message;
            NoticeIsError = true;
        }
        LoadWorlds();
        RefreshTourDownload();
    }

    private void ShowInstall(WorldInstallStatus s)
    {
        WorldInstallFraction = s.Fraction;
        string pct = (s.Fraction * 100).ToString("0", L.Culture) + " %";
        WorldInstallText = s.Step switch
        {
            WorldInstallStep.Download => L.T($"Lädt {WorldInstaller.Gb(s.Done)} von {WorldInstaller.Gb(s.Total)}", $"Downloading {WorldInstaller.Gb(s.Done)} of {WorldInstaller.Gb(s.Total)}")
                + (s.BytesPerSecond > 0 ? $" · {(s.BytesPerSecond / 1e6).ToString(s.BytesPerSecond < 10e6 ? "0.0" : "0", L.Culture)} MB/s · " + L.T("noch ", "") + Eta((s.Total - s.Done) / s.BytesPerSecond) + L.T("", " left") : ""),
            WorldInstallStep.Check => L.T("Prüft die Datei · ", "Verifying the file · ") + pct,
            _ => L.T("Entpackt · ", "Unpacking · ") + pct,
        };
    }

    private static string Eta(double seconds) => seconds switch
    {
        < 60 => L.T("unter 1 min", "under 1 min"),
        < 3600 => $"{Math.Ceiling(seconds / 60)} min",
        _ => $"{seconds / 3600:0.0} h",
    };
}
