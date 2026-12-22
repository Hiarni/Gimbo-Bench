using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.LowLevel;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Sensor-Helfer mit einmaliger Freigabe: Prozessorwerte live, Laufwerkszustand und Übertakter-Werte ohne erneute Adminabfrage (Einrichtung: SensorSetup).</summary>
public partial class MainViewModel
{
    private SensorClient? _helper;

    /// <summary>Freigabe erteilt (Aufgabe und geschützte Kopie vorhanden).</summary>
    [ObservableProperty] private bool _helperInstalled;

    [ObservableProperty] private bool _helperConnected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HelperLocked), nameof(CanStart))]
    private bool _helperBusy;

    /// <summary>Auch während eines Tests gesperrt: Trennen nähme dem Stresstest die CPU-Temperatur und damit die Temperaturgrenze.</summary>
    public bool HelperLocked => HelperBusy || IsBusy;

    [ObservableProperty] private string _helperStatus = "";

    [ObservableProperty] private bool _helperStatusIsError;

    /// <summary>Eingerichtete Kopie stammt von einer älteren Version der App, oder die Aufgabe läuft noch im Benutzerkonto.</summary>
    public bool HelperOutdated => HelperInstalled && SensorSetup.Outdated(AppVersion);

    public bool HelperMissing => !Demo && !HelperInstalled;

    partial void OnHelperInstalledChanged(bool value)
    {
        OnPropertyChanged(nameof(HelperOutdated));
        OnPropertyChanged(nameof(HelperMissing));
        OnPropertyChanged(nameof(CanReadLowLevel));
        UpdateHelperStatus();
    }

    partial void OnHelperConnectedChanged(bool value) => UpdateHelperStatus();

    private void UpdateHelperStatus()
    {
        if (HelperBusy) return;
        HelperStatusIsError = false;
        HelperStatus = !HelperInstalled ? ""
            : HelperConnected ? L.T("Freigegeben · Sensor-Helfer läuft", "Enabled · sensor helper running")
            : L.T("Freigegeben · Sensor-Helfer startet bei Bedarf", "Enabled · sensor helper starts when needed");
        if (SensorSetup.OwnTaskIsOld || SensorSetup.OwnTaskIsUnprotected)
            HelperStatus += L.T(" · bitte einmal auffrischen: schließt eine Sicherheitslücke der älteren Einrichtung",
                                " · please refresh once: closes a security gap of the older setup");
        else if (HelperOutdated) HelperStatus += L.T($" · von Version {SensorSetup.InstalledVersion()}, einmal auffrischen für die neuesten Werte",
                                                $" · from version {SensorSetup.InstalledVersion()}, refresh once for the latest values");
    }

    /// <summary>Beim Start: Freigabe prüfen und den Helfer verbinden (ohne Rückfrage, er startet über die Aufgabe).</summary>
    private async Task StartHelperAsync()
    {
        if (Demo) return;
        HelperInstalled = await Task.Run(SensorSetup.IsInstalled);
        if (HelperInstalled) ConnectHelper();
    }

    private void ConnectHelper()
    {
        if (_helper != null || Sensors == null) return;
        _helper = new SensorClient();
        _helper.StateChanged += () => _ui.BeginInvoke(() => HelperConnected = _helper?.Connected == true);
        Sensors.CpuSource = () => _helper?.Latest ?? CpuReading.Empty;
        _helper.Start();
    }

    private void DisconnectHelper()
    {
        if (Sensors != null) Sensors.CpuSource = null;
        _helper?.Dispose();
        _helper = null;
        HelperConnected = false;
    }

    [RelayCommand]
    private async Task SetupHelper()
    {
        if (HelperLocked || Demo) return;
        HelperBusy = true;
        HelperStatusIsError = false;
        HelperStatus = L.T("Richte ein … (Windows fragt einmal nach Administratorrechten)", "Setting up … (Windows asks once for administrator rights)");
        try
        {
            DisconnectHelper();
            int rc = await RunElevated($"--install-sensors {SensorService.CurrentSid} --user \"{Environment.UserName}\"");
            HelperInstalled = await Task.Run(SensorSetup.IsInstalled);
            if (rc != 0 || !HelperInstalled) throw new InvalidOperationException(L.T("Die Einrichtung hat nicht geklappt.", "Setup did not work."));
            HelperBusy = false;
            ConnectHelper();
            OnPropertyChanged(nameof(HelperOutdated));
            UpdateHelperStatus();
            // gleich alles auslesen, was der Helfer kann
            await ReadLowLevel();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            HelperStatus = L.T("Abgebrochen: ohne Administratorrechte geht es nicht.", "Cancelled: this needs administrator rights.");
            HelperStatusIsError = true;
        }
        catch (Exception ex)
        {
            HelperStatus = ex.Message;
            HelperStatusIsError = true;
        }
        finally
        {
            HelperBusy = false;
            if (HelperInstalled && _helper == null) ConnectHelper();
        }
    }

    [RelayCommand]
    private async Task RemoveHelper()
    {
        if (HelperLocked || Demo || !HelperInstalled) return;
        if (!Dialog.Confirm(L.T("Freigabe entfernen? Gimbo Bench zeigt dann keine Prozessor-Temperatur und -Spannung mehr, und der Laufwerkszustand fehlt. Windows fragt dafür noch einmal nach Administratorrechten.",
                                "Remove the permission? Gimbo Bench then no longer shows processor temperature and voltage, and drive health is missing. Windows asks for administrator rights once more."),
                            L.T("Entfernen", "Remove"))) return;
        HelperBusy = true;
        try
        {
            DisconnectHelper();
            await RunElevated(SensorSetup.UninstallArgs);
            HelperInstalled = await Task.Run(SensorSetup.IsInstalled);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            if (HelperInstalled) ConnectHelper();
        }
        catch
        {
            if (HelperInstalled) ConnectHelper();
        }
        finally
        {
            HelperBusy = false;
            UpdateHelperStatus();
        }
    }

    /// <summary>Startet diese App mit Adminrechten (Windows fragt) und wartet auf ihr Ende.</summary>
    private static async Task<int> RunElevated(string args)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("exe");
        using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, Verb = "runas" });
        if (p == null) return -1;
        await p.WaitForExitAsync();
        return p.ExitCode;
    }
}
