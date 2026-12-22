using CommunityToolkit.Mvvm.ComponentModel;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

public partial class MainViewModel
{
    private CancellationTokenSource? _systemLive;
    private string _systemShape = "";

    /// <summary>Systemseite alle n Sekunden neu lesen, 0 = aus; nur solange die Seite offen ist.</summary>
    public int SystemLiveSeconds
    {
        get => Settings.SystemLiveSeconds;
        set
        {
            if (Settings.SystemLiveSeconds == value) return;
            Settings.SystemLiveSeconds = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SystemLiveOn));
            if (!Demo) Settings.Save();
            RestartSystemLive();
        }
    }

    public bool SystemLiveOn => SystemLiveSeconds > 0;

    [ObservableProperty] private string _systemLiveText = "";

    private void RestartSystemLive()
    {
        _systemLive?.Cancel();
        _systemLive = null;
        if (Page != "system" || SystemLiveSeconds <= 0 || SystemGroups.Count == 0)
        {
            SystemLiveText = "";
            return;
        }
        var cts = _systemLive = new CancellationTokenSource();
        _ = SystemLiveLoop(cts.Token);
    }

    private async Task SystemLiveLoop(CancellationToken ct)
    {
        // beim Öffnen gleich einmal: sonst stünde bis zum ersten Abstand der Stand vom Start da
        var wait = TimeSpan.Zero;
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(wait, ct); }
            catch (OperationCanceledException) { return; }
            wait = TimeSpan.FromSeconds(SystemLiveSeconds);
            // nicht während eines Tests: die Abfragen kosten Rechenzeit und verfälschten die Messung
            if (!CanStart) continue;
            var started = DateTime.Now;
            SystemLiveText = L.T("wird gelesen …", "reading …");
            List<InfoGroup> fresh;
            try { fresh = await Task.Run(Machine.Current.RefreshGroups, ct); }
            catch (OperationCanceledException) { return; }
            catch { SystemLiveText = L.T("Lesen fehlgeschlagen", "Reading failed"); continue; }
            if (ct.IsCancellationRequested) return;
            ApplySystemGroups(fresh);
            SystemLiveText = L.T("aktualisiert ", "updated ") + DateTime.Now.ToString("HH:mm:ss", L.Culture);
            // Abstand von Beginn zu Beginn; ein Durchgang dauert einige Sekunden
            wait = wait - (DateTime.Now - started) is { Ticks: > 0 } rest ? rest : TimeSpan.Zero;
        }
    }

    /// <summary>Nur bei Änderungen neu aufbauen: sonst sprängen Seite und Tooltips bei jedem Durchgang.</summary>
    private void ApplySystemGroups(List<InfoGroup> fresh)
    {
        var shape = SystemShape(fresh);
        if (shape == _systemShape) return;
        _systemShape = shape;
        foreach (var old in SystemGroups.Where(g => !Core.LowLevel.LowLevelStore.IsLowLevelKey(g.Key)).ToList()) SystemGroups.Remove(old);
        int at = 0;
        foreach (var g in fresh) SystemGroups.Insert(at++, g);
        ApplyLowLevel(); // Timings in die Speicher-Gruppe, Übertakter-Gruppen an ihren Platz, Ansicht neu
        OnPropertyChanged(nameof(AdvancedHint));
    }

    private static string SystemShape(IEnumerable<InfoGroup> groups) =>
        string.Join("\n", groups.Select(g => g.Key + "|" + g.Headline + "|" + g.Note + "|" + string.Join("|", g.Rows.Select(r => r.De + "=" + r.Value))));
}
