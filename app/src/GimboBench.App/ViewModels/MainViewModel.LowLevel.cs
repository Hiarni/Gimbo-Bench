using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.LowLevel;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Werte für Übertakter (Timings, Fabric-Takt, SoC-Spannungen, Leistungsgrenzen, SPD) über PawnIO in einem Hilfsprozess mit Adminrechten.</summary>
public partial class MainViewModel
{
    private LowLevelReport? _lowLevel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LowLevelLocked), nameof(CanStart))]
    private bool _lowLevelBusy;

    /// <summary>Während eines Tests gesperrt: das Auslesen über PawnIO stört die Messung.</summary>
    public bool LowLevelLocked => LowLevelBusy || IsBusy;

    [ObservableProperty] private string _lowLevelStatus = "";

    [ObservableProperty] private bool _lowLevelStatusIsError;

    /// <summary>Ist der Treiber PawnIO installiert? Ohne ihn gibt es nur, was Windows selbst verrät.</summary>
    public bool PawnIoMissing => !Demo && PawnIo.InstalledVersion() is null;

    /// <summary>Auslesen anbieten: mit PawnIO alles, mit Freigabe ohne PawnIO wenigstens den Laufwerkszustand.</summary>
    public bool CanReadLowLevel => !PawnIoMissing || HelperInstalled;

    /// <summary>PawnIO kann bei laufender App dazukommen oder gehen (Fenster wieder aktiv): Anzeige neu bewerten.</summary>
    public void RefreshPawnIo()
    {
        OnPropertyChanged(nameof(PawnIoMissing));
        OnPropertyChanged(nameof(HelperMissing));
        OnPropertyChanged(nameof(CanReadLowLevel));
    }

    public bool HasLowLevel => _lowLevel is { Groups.Count: > 0 };

    public string LowLevelButtonText => HasLowLevel ? L.T("Neu auslesen", "Read again") : L.T("Auslesen", "Read now");

    /// <summary>Werte für die Ergebnisse: nur, wenn seit dem letzten Windows-Start gelesen (sonst könnten sie veraltet sein).</summary>
    internal IEnumerable<InfoGroup> LowLevelForResults() => CurrentLowLevel is { } r ? LowLevelStore.ToGroups(r) : [];

    /// <summary>Ausgelesene Werte, nur wenn sie noch gelten (kein Neustart, keine BIOS-Änderung seither).</summary>
    private LowLevelReport? CurrentLowLevel => _lowLevel is { } r && (Demo || LowLevelStore.IsCurrent(r)) ? r : null;

    private void LoadLowLevel()
    {
        _lowLevel = Demo ? LowLevelStore.Demo() : LowLevelStore.Load();
        ApplyLowLevel();
        ShowLowLevelTime();
    }

    private void ApplyLowLevel()
    {
        foreach (var old in SystemGroups.Where(g => LowLevelStore.IsLowLevelKey(g.Key)).ToList()) SystemGroups.Remove(old);
        // eingestellte Timings und FCLK auch beim Arbeitsspeicher (dieselbe Gruppe landet im Ergebnis), nur wenn aktuell
        LowLevelStore.MergeIntoRam(SystemGroups, CurrentLowLevel);
        if (_lowLevel is { Groups.Count: > 0 } r)
        {
            int at = SystemGroups.IndexOf(SystemGroups.FirstOrDefault(g => g.Key == "ram")!) + 1;
            if (at <= 0) at = Math.Min(2, SystemGroups.Count);
            var groups = LowLevelStore.ToGroups(r);
            foreach (var g in groups.Where(g => g.Key != "smart")) SystemGroups.Insert(at++, g);
            // Laufwerkszustand direkt hinter die Laufwerke
            if (groups.FirstOrDefault(g => g.Key == "smart") is { } smart)
            {
                int d = SystemGroups.IndexOf(SystemGroups.FirstOrDefault(g => g.Key == "disk")!);
                SystemGroups.Insert(d >= 0 ? d + 1 : SystemGroups.Count, smart);
            }
        }
        OnPropertyChanged(nameof(HasLowLevel));
        OnPropertyChanged(nameof(LowLevelButtonText));
        RefreshSystemShown();
    }

    /// <summary>Von wann die Werte sind. Nicht in ApplyLowLevel: die Live-Aktualisierung überschriebe damit die Meldung eines gescheiterten Auslesens.</summary>
    private void ShowLowLevelTime()
    {
        if (_lowLevel is { Groups.Count: > 0 } r)
        {
            bool current = Demo || LowLevelStore.IsCurrent(r);
            bool otherLang = !Demo && r.Lang != null && r.Lang != (L.German ? "de" : "en");
            LowLevelStatus = L.T("Stand: " + r.Time.ToString("dd.MM.yyyy · HH:mm", L.Culture), "As of " + r.Time.ToString("dd MMM yyyy · HH:mm", L.Culture)) +
                             (current ? "" : L.T(" · vor dem letzten Neustart oder einer BIOS-Änderung gelesen, bitte neu auslesen", " · read before the last restart or a BIOS change, please read again")) +
                             (current && otherLang ? L.T(" · in einer anderen Sprache gelesen, „Neu auslesen“ übersetzt die Werte", " · read in another language, “Read again” translates the values") : "");
            LowLevelStatusIsError = !current;
        }
    }

    [RelayCommand]
    private async Task ReadLowLevel()
    {
        if (LowLevelLocked) return;
        if (Demo)
        {
            LoadLowLevel();
            return;
        }
        LowLevelBusy = true;
        LowLevelStatusIsError = false;
        LowLevelStatus = HelperInstalled ? L.T("Lese aus …", "Reading …") : L.T("Lese aus … (Windows fragt nach Administratorrechten)", "Reading … (Windows asks for administrator rights)");
        var tmp = Path.Combine(Path.GetTempPath(), $"gimbo-lowlevel-{Guid.NewGuid():N}.json");
        try
        {
            // mit Freigabe über den Sensor-Helfer (ohne Rückfrage), sonst einmalig mit Adminrechten
            LowLevelReport? rep = null;
            if (HelperInstalled)
            {
                try { rep = await SensorClient.ReadLowLevelAsync(); } catch { rep = null; }
                // ein Helfer von vor 1.9.8 bricht ohne PawnIO ganz ab: dann einmal mit Adminrechten (liest den Laufwerkszustand)
                if (rep is { Error: "nopawnio", Groups.Count: 0 } && HelperOutdated) rep = null;
            }
            if (rep == null)
            {
                await RunElevated($"--lowlevel \"{tmp}\" --lang {(L.German ? "de" : "en")}");
                rep = File.Exists(tmp) ? JsonSerializer.Deserialize<LowLevelReport>(await File.ReadAllTextAsync(tmp)) : null;
            }
            if (rep == null) throw new InvalidOperationException(L.T("Keine Antwort vom Auslesen.", "No answer from reading."));
            if (rep.Groups.Count == 0)
            {
                LowLevelStatusIsError = true;
                LowLevelStatus = rep.Error switch
                {
                    "nopawnio" => L.T("PawnIO ist nicht installiert.", "PawnIO is not installed."),
                    "intel" => L.T("Timings und Spannungen gibt es bisher nur für AMD Ryzen.", "Timings and voltages are only available for AMD Ryzen so far."),
                    { } e => L.T("Auslesen fehlgeschlagen: ", "Reading failed: ") + e,
                    _ => L.T("Nichts gefunden.", "Nothing found."),
                };
                RefreshPawnIo();
                return;
            }
            _lowLevel = rep;
            LowLevelStore.Save(rep);
            ApplyLowLevel();
            ShowLowLevelTime();
            if (rep.Error == "nopawnio")
                LowLevelStatus += L.T(" · ohne PawnIO nur der Laufwerkszustand", " · without PawnIO only drive health");
            else if (rep.Error is { } partial && partial != "intel")
                LowLevelStatus += L.T(" · teilweise: ", " · partial: ") + partial;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            LowLevelStatus = L.T("Abgebrochen: ohne Administratorrechte geht es nicht.", "Cancelled: this needs administrator rights.");
            LowLevelStatusIsError = true;
        }
        catch (Exception ex)
        {
            LowLevelStatus = L.T("Auslesen fehlgeschlagen: ", "Reading failed: ") + ex.Message;
            LowLevelStatusIsError = true;
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
            LowLevelBusy = false;
        }
    }

    [RelayCommand]
    private static void OpenPawnIo()
    {
        Open("https://pawnio.eu");
    }
}
