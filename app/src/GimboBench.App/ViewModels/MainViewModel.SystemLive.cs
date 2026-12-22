using CommunityToolkit.Mvvm.ComponentModel;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

public partial class MainViewModel
{
    private CancellationTokenSource? _systemLive;
    private string _systemShape = "";
    private Task<List<InfoGroup>>? _systemRead;
    private bool _windowShown;
    private TaskCompletionSource _windowSeen = new();

    /// <summary>Fenster sichtbar und nicht minimiert (setzt das Fenster).</summary>
    public bool WindowShown
    {
        get => _windowShown;
        set
        {
            if (_windowShown == value) return;
            _windowShown = value;
            if (value) _windowSeen.TrySetResult();
            else _windowSeen = new();
            RestartSystemLive();
        }
    }

    /// <summary>Systemseite alle n Sekunden neu lesen, 0 = aus; nur solange die Seite zu sehen ist.</summary>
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
        if (!WindowShown || Page != "system" || SystemLiveSeconds <= 0 || SystemGroups.Count == 0)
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
            var took = System.Diagnostics.Stopwatch.StartNew();
            SystemLiveText = L.T("wird gelesen …", "reading …");
            List<InfoGroup> fresh;
            // ein begonnener Durchgang lässt sich nicht abbrechen: nach Seitenwechsel oder neuem Abstand auf ihn warten statt einen zweiten daneben zu starten
            if (_systemRead is not { IsCompleted: false }) _systemRead = Task.Run(Machine.Current.RefreshGroups);
            try { fresh = await _systemRead; }
            catch { SystemLiveText = L.T("Lesen fehlgeschlagen", "Reading failed"); continue; }
            if (ct.IsCancellationRequested) return;
            ApplySystemGroups(fresh);
            SystemLiveText = L.T("aktualisiert ", "updated ") + DateTime.Now.ToString("HH:mm:ss", L.Culture);
            // Abstand von Beginn zu Beginn; ein Durchgang dauert einige Sekunden
            wait = wait - took.Elapsed is { Ticks: > 0 } rest ? rest : TimeSpan.Zero;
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
