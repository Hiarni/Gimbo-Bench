using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboBench.Core.Bench;
using GimboBench.Core.Online;
using GimboBench.Core.Util;

namespace GimboBench.App.ViewModels;

/// <summary>Eine Zeile der Online-Liste: Platz, System, Punkte im gewählten Bereich.</summary>
public sealed class OnlineItem
{
    public required OnlineEntry Entry { get; init; }
    public int Rank { get; init; }
    public double Score { get; init; }
    public double Fraction { get; init; }
    public bool IsMine { get; init; }
    public Brush Color { get; init; } = Brushes.Gray;

    public string RankText => Rank.ToString(L.Culture);
    public string ScoreText => Fmt.Score(Score);
    public string Title => OnlineText.Short(Entry.Cpu);
    public string Sub => string.Join(" · ", new[] { OnlineText.Short(Entry.Gpu), OnlineText.Ram(Entry.Ram) }.Where(s => s.Length > 0));
    public string Meta => string.Join(" · ", new[] { Entry.User, OnlineText.Date(Entry.WhenTime), Entry.Kind == "all" ? "" : OnlineText.KindName(Entry.Kind) }.Where(s => s.Length > 0));
}

/// <summary>Ein ähnliches System zu einem Lauf, mit Punkten im selben Bereich und dem Unterschied.</summary>
public sealed class SimilarItem
{
    public required OnlineEntry Entry { get; init; }
    public string Why { get; init; } = "";
    public double Score { get; init; }
    public double Mine { get; init; }

    public string Title => OnlineText.Short(Entry.Cpu) + " · " + OnlineText.Short(Entry.Gpu);
    public string Sub => string.Join(" · ", new[] { OnlineText.Ram(Entry.Ram), Entry.User }.Where(s => s.Length > 0));
    public string ScoreText => Fmt.Score(Score);

    /// <summary>Aus Sicht des eigenen Laufs: „12 % schneller“ heißt, das andere System ist schneller.</summary>
    public string DeltaWords
    {
        get
        {
            if (Score <= 0 || Mine <= 0) return "";
            var d = (Score / Mine - 1) * 100;
            if (Math.Abs(d) < 0.5) return L.T("gleich schnell", "equally fast");
            var n = Math.Abs(d).ToString(Math.Abs(d) < 10 ? "0.#" : "0", L.Culture);
            return d > 0 ? L.T($"{n} % schneller", $"{n} % faster") : L.T($"{n} % langsamer", $"{n} % slower");
        }
    }

    /// <summary>1 = das andere System ist schneller, −1 = langsamer.</summary>
    public int Tone => Score <= 0 || Mine <= 0 || Math.Abs(Score / Mine - 1) < 0.005 ? 0 : Score > Mine ? 1 : -1;
}

/// <summary>Kleine Textbausteine für die Online-Anzeige.</summary>
public static class OnlineText
{
    public static string Short(string s) =>
        System.Text.RegularExpressions.Regex.Replace(s.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon "),
            @"\s+\d+-Core Processor|\s+Processor|\s+CPU @.*$", "").Trim();

    /// <summary>„32 GB DDR5-6000 · 2 Module“ in der Sprache der Oberfläche.</summary>
    public static string Ram(string s) => L.German ? s.Replace(" modules", " Module") : s.Replace(" Module", " modules");

    public static string Date(DateTime d) => d == default ? "" : d.ToString(L.T("dd.MM.yyyy", "dd MMM yyyy"), L.Culture);

    public static string KindName(string kind) => kind switch
    {
        "cpu" => L.T("nur Prozessor", "processor only"),
        "gpu" => L.T("nur Grafik", "graphics only"),
        "mem" => L.T("nur Speicher", "memory only"),
        "disk" => L.T("nur Laufwerk", "storage only"),
        _ => "",
    };
}

public sealed partial class MainViewModel
{
    private HttpClient? _onlineHttp;
    private OnlineIndex? _online;
    private Task? _onlineLoad;

    /// <summary>Kennungen der eigenen Läufe, die schon in der Online-Liste stehen.</summary>
    private HashSet<string> _sharedIds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>In dieser Sitzung geladene Online-Ergebnisse: stehen in der Vergleichsauswahl, werden aber nicht gespeichert.</summary>
    private readonly Dictionary<string, RunItem> _onlineRuns = new(StringComparer.OrdinalIgnoreCase);

    public bool OnlineEnabled => Settings.OnlineResults;

    [ObservableProperty] private bool _onlineBusy;
    [ObservableProperty] private string _onlineStatus = "";
    [ObservableProperty] private bool _onlineError;

    /// <summary>Bereich der Rangliste: "all" Gesamtwert, sonst "cpu", "gpu", "mem", "disk".</summary>
    [ObservableProperty] private string _onlineArea = "all";

    [ObservableProperty] private string _onlineSearch = "";
    [ObservableProperty] private string _onlineMyRank = "";

    public ObservableCollection<OnlineItem> OnlineItems { get; } = [];

    public bool OnlineHasItems => OnlineItems.Count > 0;

    public bool OnlineEmpty => _online != null && _online.Results.Count == 0;

    public bool OnlineNoHits => _online != null && _online.Results.Count > 0 && OnlineItems.Count == 0;

    partial void OnOnlineAreaChanged(string value) => RefreshOnlineList();

    partial void OnOnlineSearchChanged(string value) => RefreshOnlineList();

    /// <summary>Liste laden (aus dem Zwischenspeicher, wenn frisch genug). Mehrere Aufrufe teilen sich einen Ladevorgang.</summary>
    private Task EnsureOnline(bool force = false)
    {
        if (!OnlineEnabled) return Task.CompletedTask;
        if (_onlineLoad is { IsCompleted: false }) return _onlineLoad;
        return _onlineLoad = LoadOnline(force);
    }

    private async Task LoadOnline(bool force)
    {
        OnlineBusy = true;
        try
        {
            if (Demo)
                _online = DemoData.Online(Store.Own.FirstOrDefault());
            else
            {
                _onlineHttp ??= OnlineResults.CreateClient();
                _online = await OnlineResults.LoadIndexAsync(_onlineHttp, force);
            }
            var updated = DateTime.TryParse(_online.Updated, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var u)
                ? u.ToLocalTime().ToString(L.T("dd.MM.yyyy · HH:mm", "dd MMM yyyy · HH:mm"), L.Culture) : "";
            int n = _online.Results.Count(e => e.TestVersion == Scoring.TestVersion);
            OnlineStatus = (L.T($"{Fmt.N0(n)} geteilte Ergebnisse", $"{Fmt.N0(n)} shared results") + (updated.Length > 0 ? L.T(" · Stand ", " · as of ") + updated : ""))
                           + (_online.FromCache ? L.T(" · GitHub gerade nicht erreichbar, gespeicherter Stand", " · GitHub not reachable right now, saved copy") : "");
            OnlineError = _online.FromCache;
            var shared = new HashSet<string>(_online.Results.Select(e => e.Id), StringComparer.OrdinalIgnoreCase);
            shared.IntersectWith(Store.Own.Select(r => r.Id.ToString("D")));
            if (!shared.SetEquals(_sharedIds))
            {
                _sharedIds = shared;
                LoadHistory();
            }
        }
        catch (Exception ex)
        {
            OnlineStatus = L.T("Online-Liste nicht erreichbar: ", "Online list not reachable: ") + ex.Message;
            OnlineError = true;
        }
        finally
        {
            OnlineBusy = false;
        }
        RefreshOnlineList();
        RefreshSimilar();
    }

    [RelayCommand]
    private Task RefreshOnline() => EnsureOnline(force: true);

    /// <summary>Nach einer Änderung der Einstellung: einschalten lädt sofort, ausschalten leert die Anzeige.</summary>
    private void OnlineSettingChanged()
    {
        OnPropertyChanged(nameof(OnlineEnabled));
        if (OnlineEnabled)
        {
            if (_online == null) _ = EnsureOnline();
            return;
        }
        OnlineItems.Clear();
        SimilarItems.Clear();
        HomeSimilar.Clear();
        OnlineMyRank = "";
        OnPropertyChanged(nameof(OnlineHasItems));
        OnPropertyChanged(nameof(HasHomeSimilar));
        SimilarStatus = "";
    }

    [RelayCommand]
    private void EnableOnline()
    {
        Settings.OnlineResults = true;
        SettingsChanged();
        OnPropertyChanged(nameof(Settings));
    }

    /// <summary>Rangliste neu: Testversion wie diese App, Bereich, Suche; Platz nach Punkten.</summary>
    private void RefreshOnlineList()
    {
        OnlineItems.Clear();
        OnlineMyRank = "";
        if (_online != null && OnlineEnabled)
        {
            var area = OnlineArea;
            var ranked = _online.Results
                .Where(e => e.TestVersion == Scoring.TestVersion)
                .Select(e => (Entry: e, Score: e.ScoreFor(area)))
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ToList();
            var words = OnlineSearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            double max = ranked.Count > 0 ? ranked[0].Score : 1;
            var mine = new HashSet<string>(Store.Own.Select(r => r.Id.ToString("D")), StringComparer.OrdinalIgnoreCase);
            var brush = area switch
            {
                "cpu" => Res("CpuBrush"),
                "gpu" => Res("GpuBrush"),
                "mem" => Res("MemBrush"),
                "disk" => Res("DiskBrush"),
                _ => Res("AccentGrad"),
            };
            for (int i = 0; i < ranked.Count && OnlineItems.Count < 500; i++)
            {
                var e = ranked[i].Entry;
                if (words.Length > 0)
                {
                    var text = string.Join(" ", e.Cpu, e.Gpu, e.Ram, e.Os, e.Board, e.User);
                    if (!words.All(w => text.Contains(w, StringComparison.CurrentCultureIgnoreCase))) continue;
                }
                OnlineItems.Add(new OnlineItem { Entry = e, Rank = i + 1, Score = ranked[i].Score, Fraction = ranked[i].Score / max, IsMine = mine.Contains(e.Id), Color = brush });
            }
            // wo stünde das beste eigene Ergebnis dieses Bereichs, auch wenn es nicht geteilt ist?
            var best = Store.Own.Where(r => r.TestVersion == Scoring.TestVersion)
                .Select(r => area == "all" ? (r.Kind == "all" ? r.Total : 0) : r.CategoryScore(AreaCategory(area)))
                .DefaultIfEmpty(0).Max();
            if (best > 0)
            {
                int place = ranked.Count(x => x.Score > best) + 1;
                int of = ranked.Count + (ranked.Any(x => mine.Contains(x.Entry.Id) && Math.Abs(x.Score - best) < 0.5) ? 0 : 1);
                OnlineMyRank = L.T($"Dein bestes Ergebnis ({Fmt.Score(best)} Punkte) stünde auf Platz {place} von {of}.",
                                   $"Your best result ({Fmt.Score(best)} points) would be number {place} of {of}.");
            }
        }
        OnPropertyChanged(nameof(OnlineHasItems));
        OnPropertyChanged(nameof(OnlineEmpty));
        OnPropertyChanged(nameof(OnlineNoHits));
    }

    private static BenchCategory AreaCategory(string area) => area switch
    {
        "gpu" => BenchCategory.Gpu,
        "mem" => BenchCategory.Memory,
        "disk" => BenchCategory.Disk,
        _ => BenchCategory.Cpu,
    };

    // ------------------------------------------------------------------ ähnliche Systeme

    /// <summary>Zum gewählten Ergebnis (Reiter „Ähnliche Systeme“ der Ergebnisseite).</summary>
    public ObservableCollection<SimilarItem> SimilarItems { get; } = [];

    /// <summary>Zum neuesten eigenen Lauf (Übersicht).</summary>
    public ObservableCollection<SimilarItem> HomeSimilar { get; } = [];

    [ObservableProperty] private string _similarStatus = "";
    [ObservableProperty] private string _homeSimilarTitle = "";

    public bool HasHomeSimilar => HomeSimilar.Count > 0;

    partial void OnDetailTabChanged(int value)
    {
        if (value == 2) _ = EnsureOnline();
    }

    private void RefreshSimilar()
    {
        Fill(SimilarItems, SelectedRun?.Run, out var status);
        SimilarStatus = !OnlineEnabled ? "" : _online == null ? (OnlineBusy ? L.T("Online-Liste wird geladen …", "Loading the online list …") : OnlineStatus) : status;
        var latest = Store.Own.FirstOrDefault(r => r.TestVersion == Scoring.TestVersion);
        Fill(HomeSimilar, latest, out _);
        while (HomeSimilar.Count > 3) HomeSimilar.RemoveAt(HomeSimilar.Count - 1);
        HomeSimilarTitle = latest == null ? "" : L.T($"Ähnliche Systeme online · zu deinem {RunTitle(latest)} vom {OnlineText.Date(latest.When)}",
                                                     $"Similar systems online · for your {RunTitle(latest)} from {OnlineText.Date(latest.When)}");
        OnPropertyChanged(nameof(HasHomeSimilar));
    }

    private static string RunTitle(BenchRun r) => new RunItem(r).KindName;

    private void Fill(ObservableCollection<SimilarItem> list, BenchRun? run, out string status)
    {
        list.Clear();
        status = "";
        if (run == null || _online == null || !OnlineEnabled || run.Kind == "ref") return;
        if (run.TestVersion != Scoring.TestVersion)
        {
            status = L.T("Dieses Ergebnis stammt aus einer älteren Testversion; online stehen nur Ergebnisse der aktuellen.",
                         "This result comes from an older test version; the online list only has results of the current one.");
            return;
        }
        foreach (var h in OnlineResults.Similar(run, _online.Results))
            list.Add(new SimilarItem { Entry = h.Entry, Why = h.Why, Score = h.Entry.ScoreFor(run.Kind), Mine = run.Total });
        if (list.Count == 0)
            status = _online.Results.Count == 0
                ? L.T("Noch keine Ergebnisse online. Teile als Erstes deins: oben „Online teilen“.", "No results online yet. Be the first to share yours: “Share online” above.")
                : L.T("Online ist noch kein ähnliches System.", "No similar system online yet.");
    }

    // ------------------------------------------------------------------ vergleichen

    /// <summary>Online-Ergebnis laden und auf der Ergebnisseite neben ein eigenes Ergebnis stellen.</summary>
    [RelayCommand]
    private async Task CompareOnline(OnlineEntry? e)
    {
        if (e == null) return;
        // Gegenpart: das gewählte eigene Ergebnis, sonst das neueste eigene derselben Art (oder ein Komplett-Test)
        var mine = Page == "results" && SelectedRun is { IsImported: false } s && s.Kind != "ref" ? s
            : History.FirstOrDefault(h => !h.IsImported && h.Kind == e.Kind)
              ?? History.FirstOrDefault(h => !h.IsImported && h.Kind == "all")
              ?? History.FirstOrDefault(h => !h.IsImported);
        if (mine == null)
        {
            Notice = L.T("Zum Vergleichen fehlt ein eigenes Ergebnis. Starte zuerst einen Test.", "To compare you need a result of your own. Run a test first.");
            NoticeIsError = false;
            return;
        }
        RunItem item;
        try
        {
            OnlineBusy = true;
            if (!_onlineRuns.TryGetValue(e.Id, out item!))
            {
                BenchRun run;
                if (Demo) run = DemoData.OnlineRun(e.Id) ?? throw new InvalidDataException(L.T("In der Vorführung nicht vorhanden.", "Not available in the demo."));
                else
                {
                    _onlineHttp ??= OnlineResults.CreateClient();
                    run = await OnlineResults.LoadRunAsync(_onlineHttp, e.Id);
                }
                item = new RunItem(run) { OnlineUser = e.User };
                _onlineRuns[e.Id] = item;
            }
        }
        catch (Exception ex)
        {
            Notice = L.T("Ergebnis konnte nicht geladen werden: ", "Could not load the result: ") + ex.Message;
            NoticeIsError = true;
            return;
        }
        finally
        {
            OnlineBusy = false;
        }
        if (!Visible().Contains(mine))
        {
            HistoryFilter = "";
            HistorySearch = "";
        }
        Page = "results";
        SelectedRun = mine;
        RefreshCompareChoices();
        CompareRun = CompareChoices.FirstOrDefault(c => c.Run.Id == item.Run.Id) ?? CompareRun;
        DetailTab = 0;
    }

    [RelayCommand]
    private void OpenOnlineIssue(OnlineEntry? e)
    {
        if (e == null || e.Issue <= 0) return;
        Open($"{OnlineResults.RepoUrl}/issues/{e.Issue}");
    }

    [RelayCommand]
    private void OpenOnlineRepo() => Open(OnlineResults.RepoUrl);

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // ------------------------------------------------------------------ teilen

    [RelayCommand]
    private void ShareOnline()
    {
        var run = SelectedRun?.Run;
        if (run == null) return;
        if (Demo)
        {
            Dialog.Info(L.T("In der Vorführung lässt sich nichts teilen.", "Nothing can be shared in the demo."));
            return;
        }
        if (OnlineResults.WhyNotShareable(run, Environment.ProcessorCount) is { } why)
        {
            Dialog.Info(why);
            return;
        }
        if (_sharedIds.Contains(run.Id.ToString("D")))
        {
            Dialog.Info(L.T("Dieses Ergebnis steht schon in der Online-Liste.", "This result is already in the online list."));
            return;
        }
        var shared = OnlineResults.ForSharing(run);
        var data = OnlineResults.Encode(shared);
        var url = OnlineResults.ShareUrl(shared, data, out bool inUrl);
        var groups = string.Join(", ", shared.Setup.Where(g => g.Key != "clock").Select(g => g.Title).Take(8));
        var text = L.T(
            $"Online teilen\n\nGesendet wird:\n• {OnlineResults.Summary(shared)}\n• {shared.Tests.Count} Tests mit Messwerten und Punkten, Testversion {shared.TestVersion}\n• System-Setup: {groups}\n\nNicht gesendet: deine Notiz, PC-Name, Seriennummern, Netzwerk und Pfade.\n\nGitHub öffnet sich mit dem fertig ausgefüllten Formular. Zum Absenden brauchst du ein GitHub-Konto; dein GitHub-Name steht dann öffentlich beim Ergebnis. Eine automatische Prüfung rechnet die Punkte nach und nimmt das Ergebnis in die Online-Liste auf.",
            $"Share online\n\nWhat is sent:\n• {OnlineResults.Summary(shared)}\n• {shared.Tests.Count} tests with measurements and points, test version {shared.TestVersion}\n• System setup: {groups}\n\nNot sent: your note, PC name, serial numbers, network and paths.\n\nGitHub opens with the form already filled in. Submitting needs a GitHub account; your GitHub name will then be shown publicly with the result. An automatic check recalculates the points and adds the result to the online list.");
        if (!inUrl)
            text += L.T("\n\nDie Daten sind zu lang für die Adresse: Sie kommen in die Zwischenablage. Im Formular bei „Daten“ einfügen (Strg+V).",
                        "\n\nThe data is too long for the address: it goes to the clipboard. Paste it into “Data” in the form (Ctrl+V).");
        if (!Dialog.Confirm(text, L.T("Auf GitHub öffnen", "Open on GitHub"))) return;
        if (!inUrl)
        {
            try { Clipboard.SetText(data); }
            catch (Exception ex)
            {
                Dialog.Error(ex.Message);
                return;
            }
        }
        Open(url);
        Notice = L.T("Formular auf GitHub geöffnet. Nach dem Absenden und der Prüfung steht dein Ergebnis unter Online (meist nach ein, zwei Minuten).",
                     "Form opened on GitHub. Once submitted and checked, your result shows up under Online (usually after a minute or two).");
        NoticeIsError = false;
    }

    /// <summary>„Online teilen“ für das gewählte Ergebnis möglich? (Knopf ausgrauen; den Grund nennt der Klick.)</summary>
    public bool CanShareSelected => SelectedRun is { IsImported: false } s && s.Kind != "ref";
}
