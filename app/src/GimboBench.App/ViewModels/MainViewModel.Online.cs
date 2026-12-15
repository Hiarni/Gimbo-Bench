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
    public bool HasIssue => Entry.Issue > 0;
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
    private readonly OrderedDictionary<string, RunItem> _onlineRuns = new(StringComparer.OrdinalIgnoreCase); // geordnet: das älteste fliegt zuerst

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

    // nur die aktuelle Testversion zählt: die Liste zeigt keine anderen
    public bool OnlineEmpty => _online != null && !_online.Results.Any(e => e.TestVersion == Scoring.TestVersion);

    public bool OnlineNoHits => _online != null && !OnlineEmpty && OnlineItems.Count == 0 && !string.IsNullOrWhiteSpace(OnlineSearch);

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
            if (!_online.FromCache && !Store.ReadOnly) ConfirmGone(shared);
            shared.ExceptWith(GoneIds); // herausgenommen: die Liste führt es bis zur nächsten Prüfung noch
            // über GitHub geteilte merken: ist die Liste später aus, darf das Löschen kein Entfernen versprechen
            var github = _online.Results.Where(e => e.Issue > 0 && shared.Contains(e.Id)).Select(e => e.Id).ToList();
            if (Store.ReadOnly)
            {
                // gesperrte Ergebnisdatei = nur die Läufe dieser Sitzung geladen: nur dazunehmen, nichts austragen
                shared.UnionWith(_sharedIds);
                github = [.. github.Union(Settings.OnlineViaGithub, StringComparer.OrdinalIgnoreCase)];
            }
            // gemerkt wird nur dazu: eine ältere Liste (Zwischenspeicher, Ersatz-Server) darf den Schutz beim Löschen nicht wegnehmen
            var known = new HashSet<string>(Settings.OnlineShared, StringComparer.OrdinalIgnoreCase);
            if (!Store.ReadOnly) known.IntersectWith(Store.Own.Select(r => r.Id.ToString("D")));
            known.UnionWith(shared);
            if (!shared.SetEquals(_sharedIds) || !known.SetEquals(Settings.OnlineShared) || !github.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(Settings.OnlineViaGithub))
            {
                _sharedIds = shared;
                Settings.OnlineShared = [.. known];
                Settings.OnlineViaGithub = github;
                Settings.Save();
                LoadHistory();
            }
            // nur gegen eine frische Liste aufräumen: ein alter Zwischenspeicher kennt neue Annahmen nicht
            if (!_online.FromCache) TidyPending();
            else if (AnyPending || Settings.OnlineRemove.Count > 0) WatchPending();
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
        if (DetailTab == 2) DetailTab = 0; // „Ähnliche Systeme“ ist jetzt ausgeblendet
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
            var ranked = OnlineResults.BestPerSystem(_online.Results.Where(e => e.TestVersion == Scoring.TestVersion), e => e.ScoreFor(area))
                .Select(e => (Entry: e, Score: e.ScoreFor(area)))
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
            // nur Läufe, die auch teilbar wären: die Online-Liste hat nur vollständige
            var best = Store.Own.Where(r => OnlineResults.WhyNotShareable(r, Environment.ProcessorCount) == null)
                .Select(r => area == "all" ? (r.Kind == "all" ? r.Total : 0) : r.CategoryScore(AreaCategory(area)))
                .DefaultIfEmpty(0).Max();
            int own = ranked.FindIndex(x => mine.Contains(x.Entry.Id));
            if (own >= 0)
                OnlineMyRank = L.T($"Dein Ergebnis steht auf Platz {own + 1} von {ranked.Count}.", $"Your result is number {own + 1} of {ranked.Count}.");
            else if (best > 0)
            {
                // gerundet wie in der Online-Liste, sonst landet 9 639,6 hinter 9 640
                best = Math.Round(best);
                int place = ranked.Count(x => Math.Round(x.Score) > best) + 1;
                OnlineMyRank = L.T($"Dein bestes Ergebnis ({Fmt.Score(best)} Punkte) stünde auf Platz {place} von {ranked.Count + 1}.",
                                   $"Your best result ({Fmt.Score(best)} points) would be number {place} of {ranked.Count + 1}.");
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
        var latest = Store.Own.FirstOrDefault(r => OnlineResults.WhyNotShareable(r, Environment.ProcessorCount) == null);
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
        if (run.Total <= 0 || !run.Categories.Where(Scoring.AllCategories.Contains).All(c => Scoring.Complete(run, c)))
        {
            // unvollständig (ein Bereich fehlt, nur ein Kern …): online stehen nur vollständige, Punkte wären nicht vergleichbar
            status = L.T("Dieses Ergebnis ist nicht vollständig gemessen; online stehen nur vollständige Ergebnisse.",
                         "This result was not measured completely; the online list only has complete results.");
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
        if (History.FirstOrDefault(h => h.Run.Id.ToString("D").Equals(e.Id, StringComparison.OrdinalIgnoreCase)) is { } own)
        {
            // eigener Eintrag: mit sich selbst vergleicht man nicht, also das Ergebnis öffnen
            if (!Visible().Contains(own))
            {
                HistoryFilter = "";
                HistorySearch = "";
            }
            Page = "results";
            SelectedRun = own;
            return;
        }
        // Gegenpart: das gewählte eigene Ergebnis, sonst das neueste eigene derselben Art (oder ein Komplett-Test)
        // auf der Ergebnisseite das gewählte (die Liste „Ähnliche Systeme“ gilt für es), auf der Übersicht der Lauf, für den die Karte gilt
        var homeRun = Store.Own.FirstOrDefault(r => OnlineResults.WhyNotShareable(r, Environment.ProcessorCount) == null);
        var mine = Page == "results" && SelectedRun is { } s && s.Kind != "ref" ? s
            : Page == "home" && homeRun != null && History.FirstOrDefault(h => h.Run.Id == homeRun.Id) is { } home ? home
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
                if (_onlineRuns.Count >= 20) _onlineRuns.RemoveAt(0); // nicht endlos im Speicher sammeln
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

    /// <summary>So lange gilt ein gesendetes Ergebnis als „wird geprüft“; taucht es bis dahin nicht auf, wurde es abgelehnt.</summary>
    private static readonly TimeSpan PendingFor = TimeSpan.FromHours(6);

    private bool _pendingWatch;

    /// <summary>Solange etwas auf die Prüfung wartet, alle 2 Minuten die Online-Liste neu holen, damit „GETEILT“ von selbst erscheint.</summary>
    private async void WatchPending()
    {
        if (_pendingWatch) return;
        _pendingWatch = true;
        try
        {
            while (AnyPending && OnlineEnabled || Settings.OnlineRemove.Count > 0)
            {
                await Task.Delay(TimeSpan.FromMinutes(2));
                await FlushRemovals();
                if (AnyPending && OnlineEnabled) await EnsureOnline(force: true);
            }
        }
        catch
        {
            // nächster Versuch beim nächsten Öffnen
        }
        finally
        {
            _pendingWatch = false;
        }
    }

    /// <summary>Kennungen aus <see cref="AppSettings.OnlineGone"/> (Einträge „Kennung|Zeit UTC“).</summary>
    private IEnumerable<string> GoneIds => Settings.OnlineGone.Select(g => g.Split('|')[0]);

    private bool IsGone(string id) => GoneIds.Contains(id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Nur gegen eine frische Liste: Der Worker bestätigt jedes Entfernen, der Schlüssel wird erst in der Prüfung verglichen.
    /// Führt eine Liste, die mehr als 20 Minuten nach dem Entfernen entstand, das Ergebnis noch, ist es gescheitert und zählt wieder als geteilt.
    /// Einträge zu lokal gelöschten Ergebnissen fallen weg.
    /// </summary>
    private void ConfirmGone(HashSet<string> listed)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var utc = System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal;
        var updated = DateTime.TryParse(_online?.Updated, inv, utc, out var u) ? u : DateTime.MinValue;
        int before = Settings.OnlineGone.Count;
        Settings.OnlineGone.RemoveAll(g =>
        {
            var p = g.Split('|');
            if (!Store.Own.Any(r => r.Id.ToString("D").Equals(p[0], StringComparison.OrdinalIgnoreCase))) return true;
            return listed.Contains(p[0]) && p.Length > 1 && DateTime.TryParse(p[1], inv, utc, out var t) && updated > t.AddMinutes(20);
        });
        if (Settings.OnlineGone.Count != before) Settings.Save();
    }

    /// <summary>Gesendet, aber noch nicht in der Online-Liste (Einträge „Kennung|Zeit UTC“): Abzeichen „wird geprüft“.</summary>
    private bool IsPending(string id) => !_sharedIds.Contains(id) && SentWithin(id, PendingFor);

    /// <summary>Einmal gesendet: wird beim Löschen immer mitentfernt (der Server übergeht, was er nicht kennt).</summary>
    private bool WasSent(string id) => Settings.OnlinePending.Any(p => p.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase));

    private bool SentWithin(string id, TimeSpan span) => Settings.OnlinePending.Any(p =>
        p.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase)
        && DateTime.TryParse(p[(id.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var t)
        && DateTime.UtcNow - t < span);

    /// <summary>Nach dem Laden der Liste: aufgenommene (jetzt in <see cref="AppSettings.OnlineShared"/>) und nach 14 Tagen nie aufgenommene fallen weg.</summary>
    private void TidyPending()
    {
        int before = Settings.OnlinePending.Count;
        Settings.OnlinePending.RemoveAll(p => Settings.OnlineShared.Contains(p.Split('|')[0], StringComparer.OrdinalIgnoreCase) || !SentWithin(p.Split('|')[0], TimeSpan.FromDays(14)));
        if (Settings.OnlinePending.Count != before)
        {
            Settings.Save();
            LoadHistory();
        }
        if (AnyPending || Settings.OnlineRemove.Count > 0) WatchPending();
    }

    /// <summary>Geteilt oder gesendet: beim Kürzen des Verlaufs nicht wegfallen lassen, nur darüber lässt es sich online wieder entfernen.</summary>
    private bool IsProtected(BenchRun r) => !r.Imported && (_sharedIds.Contains(r.Id.ToString("D"))
        || Settings.OnlineShared.Contains(r.Id.ToString("D"), StringComparer.OrdinalIgnoreCase) || WasSent(r.Id.ToString("D")));

    /// <summary>Wartet noch etwas sichtbar auf die Prüfung? (nur dann alle 2 Minuten die Liste neu holen)</summary>
    private bool AnyPending => Settings.OnlinePending.Any(p => IsPending(p.Split('|')[0]));

    /// <summary>Lässt sich ein geteiltes Ergebnis von hier aus entfernen? (nicht über GitHub geteilt, Schlüssel vorhanden)</summary>
    private bool CanRemoveOnline(BenchRun run) =>
        Settings.OnlineKey.Length >= 32
        && !Settings.OnlineViaGithub.Contains(run.Id.ToString("D"), StringComparer.OrdinalIgnoreCase)
        && _online?.Results.FirstOrDefault(e => e.Id.Equals(run.Id.ToString("D"), StringComparison.OrdinalIgnoreCase)) is not { Issue: > 0 };

    /// <summary>Vor dem lokalen Löschen: ein geteiltes Ergebnis zum Entfernen vormerken und überall austragen.</summary>
    private void ForgetOnline(BenchRun run)
    {
        var id = run.Id.ToString("D");
        // herausgenommen zählt als gesendet: war das Herausnehmen gescheitert, muss das Löschen es noch entfernen
        bool gone = Settings.OnlineGone.RemoveAll(g => g.Split('|')[0].Equals(id, StringComparison.OrdinalIgnoreCase)) > 0;
        if (gone) Settings.Save();
        if (Demo || !(gone || IsProtected(run))) return;
        if (CanRemoveOnline(run) && !Settings.OnlineRemove.Contains(id, StringComparer.OrdinalIgnoreCase)) Settings.OnlineRemove.Add(id);
        _sharedIds.Remove(id);
        Settings.OnlineShared.RemoveAll(s => s.Equals(id, StringComparison.OrdinalIgnoreCase));
        Settings.OnlinePending.RemoveAll(p => p.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase));
        Settings.Save();
    }

    private Task? _flush;

    /// <summary>Vorgemerktes Entfernen senden; was nicht durchgeht (offline, gebremst), bleibt für den nächsten Versuch.</summary>
    private Task FlushRemovals() => _flush is { IsCompleted: false } ? _flush : _flush = SendRemovals();

    private async Task SendRemovals()
    {
        if (Demo || Settings.OnlineRemove.Count == 0) return;
        try
        {
            _onlineHttp ??= OnlineResults.CreateClient();
            // normal laden (Zwischenspeicher bis 10 Minuten); nur der Notfall-Stand fällt aus: seine Adresse kann alt sein,
            // ein „nicht gefunden“ von dort striche den Auftrag. Dann beim nächsten Versuch.
            var index = _online is { FromCache: false } o ? o : await OnlineResults.LoadIndexAsync(_onlineHttp, false);
            if (!index.FromCache && index.Api is { Length: > 0 } api && Settings.OnlineKey.Length >= 32)
            foreach (var id in Settings.OnlineRemove.ToList())
            {
                try
                {
                    if (Guid.TryParse(id, out var g)) await OnlineResults.RemoveAsync(_onlineHttp, api, g, Settings.OnlineKey);
                }
                catch (ShareException ex) when (!ex.Retry)
                {
                    // dauerhaft abgelehnt: aussortieren, sonst hielte es alle folgenden auf
                }
                Settings.OnlineRemove.Remove(id);
                Settings.Save();
            }
        }
        catch
        {
            // offline oder gebremst: der Rest geht beim nächsten Versuch (alle 2 Minuten bzw. beim nächsten Start)
        }
        if (Settings.OnlineRemove.Count > 0) WatchPending();
    }

    [RelayCommand]
    private async Task ShareOnline()
    {
        var run = SelectedRun?.Run;
        if (run == null) return;
        if (Demo)
        {
            Dialog.Info(L.T("In der Vorführung lässt sich nichts teilen.", "Nothing can be shared in the demo."));
            return;
        }
        var id = run.Id.ToString("D");
        if (_sharedIds.Contains(id))
        {
            await UnshareOnline(run);
            return;
        }
        if (IsGone(id))
        {
            Dialog.Info(L.T("Dieses Ergebnis wurde aus der Online-Liste genommen. Die Prüfung nimmt es nicht noch einmal an; teilen lässt sich ein neu gemessenes Ergebnis.",
                            "This result was removed from the online list. The check does not accept it again; you can share a newly measured result."));
            return;
        }
        if (IsPending(id))
        {
            Dialog.Info(L.T("Dieses Ergebnis ist schon gesendet und wartet auf die Prüfung. Sobald es aufgenommen ist, steht es unter Online und bekommt hier das Abzeichen „GETEILT“.",
                            "This result has already been sent and is waiting for the check. Once it has been added, it shows up under Online and gets the “SHARED” badge here."));
            return;
        }
        if (OnlineResults.WhyNotShareable(run, Environment.ProcessorCount) is { } why)
        {
            Dialog.Info(why);
            return;
        }
        if (await OnlineApi() is not { } api) return;
        var shared = OnlineResults.ForSharing(run);
        var groups = string.Join(", ", shared.Setup.Where(g => g.Key != "clock").Select(g => g.Title).Take(8));
        var text = L.T(
            $"Online teilen\n\nGesendet wird:\n• {OnlineResults.Summary(shared)}\n• {shared.Tests.Count} Tests mit Messwerten und Punkten, Testversion {shared.TestVersion}\n• System-Setup: {groups}\n\nNicht gesendet: deine Notiz, PC-Name, Seriennummern, Netzwerk und Pfade.\n\nOhne Anmeldung und ohne Namen: In der Liste stehen nur Hardware und Punkte. Eine automatische Prüfung rechnet die Punkte nach und nimmt das Ergebnis auf, meist innerhalb von 10 Minuten. Entfernen kannst du es jederzeit wieder hier.",
            $"Share online\n\nWhat is sent:\n• {OnlineResults.Summary(shared)}\n• {shared.Tests.Count} tests with measurements and points, test version {shared.TestVersion}\n• System setup: {groups}\n\nNot sent: your note, PC name, serial numbers, network and paths.\n\nNo sign-in and no name: the list only shows hardware and points. An automatic check recalculates the points and adds the result, usually within 10 minutes. You can remove it again here at any time.");
        if (!Dialog.Confirm(text, L.T("Teilen", "Share"))) return;
        if (Settings.OnlineKey.Length < 32)
        {
            Settings.OnlineKey = OnlineResults.NewKey();
            // ohne gespeicherten Schlüssel ließe sich das Ergebnis nach einem Neustart nie mehr entfernen
            if (!Settings.Save())
            {
                Settings.OnlineKey = "";
                Notice = L.T("Teilen nicht möglich: Die Einstellungen lassen sich nicht speichern. Bitte Gimbo Bench neu starten.",
                             "Cannot share: the settings cannot be saved. Please restart Gimbo Bench.");
                return;
            }
        }
        if (!await Send(() => OnlineResults.SubmitAsync(_onlineHttp!, api, shared, Settings.OnlineKey))) return;
        if (!Store.Own.Any(r => r.Id == run.Id))
        {
            // während des Sendens gelöscht: gleich wieder entfernen, sonst bliebe es online stehen
            Settings.OnlineRemove.Add(id);
            Settings.Save();
            _ = FlushRemovals();
            return;
        }
        Settings.OnlinePending.RemoveAll(p => p.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase));
        Settings.OnlinePending.Add(id + "|" + DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        Settings.Save();
        LoadHistory();
        WatchPending();
        Notice = L.T("Gesendet. Nach der Prüfung steht dein Ergebnis unter Online, meist nach ein, zwei Minuten.",
                     "Sent. Once checked, your result shows up under Online, usually within a minute or two.");
        NoticeIsError = false;
    }

    /// <summary>Eigenes Ergebnis wieder aus der Online-Liste nehmen.</summary>
    private async Task UnshareOnline(BenchRun run)
    {
        var entry = _online?.Results.FirstOrDefault(e => e.Id.Equals(run.Id.ToString("D"), StringComparison.OrdinalIgnoreCase));
        if (entry is { Issue: > 0 })
        {
            // vor Version 1.2 über ein GitHub-Formular geteilt: dort entfernen
            if (Dialog.Confirm(L.T("Dieses Ergebnis wurde über GitHub geteilt. Zum Entfernen im Eintrag auf GitHub „/entfernen“ kommentieren.",
                                   "This result was shared via GitHub. To remove it, comment “/remove” on its GitHub entry."), L.T("Auf GitHub öffnen", "Open on GitHub")))
                Open($"{OnlineResults.RepoUrl}/issues/{entry.Issue}");
            return;
        }
        if (Settings.OnlineKey.Length < 32)
        {
            Dialog.Info(L.T("Dieses Ergebnis wurde von einer anderen Installation geteilt und lässt sich hier nicht entfernen.",
                            "This result was shared from another installation and cannot be removed here."));
            return;
        }
        if (!Dialog.Confirm(L.T("Ergebnis aus der Online-Liste nehmen? Es verschwindet nach der nächsten Prüfung, meist innerhalb von 10 Minuten.",
                                "Remove the result from the online list? It disappears after the next check, usually within 10 minutes."), L.T("Entfernen", "Remove"))) return;
        await RemoveFromOnline(run);
    }

    /// <summary>Entfernen ohne Rückfrage (die stellt der Aufrufer); false, wenn es nicht ging (Meldung steht dann schon da).</summary>
    private async Task<bool> RemoveFromOnline(BenchRun run)
    {
        if (!CanRemoveOnline(run)) // kennt auch die gemerkten GitHub-Einträge, wenn die Liste noch nicht geladen ist
        {
            Dialog.Info(L.T("Dieses Ergebnis lässt sich von hier aus nicht aus der Online-Liste nehmen (über GitHub oder von einer anderen Installation geteilt). Auf diesem PC bleibt es erhalten.",
                            "This result cannot be removed from the online list from here (shared via GitHub or from another installation). It stays on this PC."));
            return false;
        }
        if (await OnlineApi() is not { } api) return false;
        DateTimeOffset? at = null;
        if (!await Send(async () => at = await OnlineResults.RemoveAsync(_onlineHttp!, api, run.Id, Settings.OnlineKey))) return false;
        // sofort überall austragen, sonst hielte die dauerhafte Liste geteilter Ergebnisse es für immer als „geteilt“
        var id = run.Id.ToString("D");
        _sharedIds.Remove(id);
        Settings.OnlineShared.RemoveAll(s => s.Equals(id, StringComparison.OrdinalIgnoreCase));
        Settings.OnlinePending.RemoveAll(p => p.StartsWith(id + "|", StringComparison.OrdinalIgnoreCase));
        Settings.OnlineGone.RemoveAll(g => g.Split('|')[0].Equals(id, StringComparison.OrdinalIgnoreCase));
        // Zeit des Servers, wie die der Online-Liste: eine vor- oder nachgehende PC-Uhr hielte ein gelungenes Herausnehmen sonst für gescheitert
        Settings.OnlineGone.Add($"{id}|{at?.UtcDateTime ?? DateTime.UtcNow:o}");
        Settings.Save();
        LoadHistory();
        Notice = L.T("Wird entfernt. Nach der nächsten Prüfung ist es aus der Online-Liste verschwunden.",
                     "Being removed. After the next check it is gone from the online list.");
        NoticeIsError = false;
        return true;
    }

    /// <summary>Adresse des Eingangs aus der Online-Liste; ohne sie geht Teilen gerade nicht.</summary>
    private async Task<string?> OnlineApi()
    {
        await EnsureOnline();
        if (_online?.Api is { Length: > 0 } api) return api;
        Dialog.Info(L.T("Teilen ist gerade nicht möglich: Der Online-Dienst ist nicht erreichbar. Bitte später noch einmal versuchen.",
                        "Sharing is not possible right now: the online service cannot be reached. Please try again later."));
        return null;
    }

    private async Task<bool> Send(Func<Task> send)
    {
        _onlineHttp ??= OnlineResults.CreateClient();
        OnlineBusy = true;
        try
        {
            await send();
            return true;
        }
        catch (ShareException ex)
        {
            Dialog.Error(ex.Message);
            return false;
        }
        finally
        {
            OnlineBusy = false;
        }
    }

    /// <summary>Das gewählte Ergebnis steht schon in der Online-Liste: der Knopf nimmt es wieder heraus.</summary>
    public bool SelectedIsShared => SelectedRun is { IsShared: true };

    /// <summary>Name und Hinweis des Teilen-Knopfs, passend zu dem, was er gerade tut.</summary>
    public string ShareLabel => SelectedIsShared ? L.T("Aus Online-Liste nehmen", "Remove from online list") : L.T("Online teilen", "Share online");

    public string ShareTip => SelectedIsShared
        ? L.T("Ergebnis aus der öffentlichen Online-Liste nehmen; es verschwindet nach der nächsten Prüfung", "Remove the result from the public online list; it disappears after the next check")
        : L.T("Ergebnis mit einem Klick in die öffentliche Online-Liste stellen, ohne Anmeldung (vorher siehst du, was gesendet wird)", "Put the result into the public online list with one click, no sign-in (you see beforehand what is sent)");

    /// <summary>„Online teilen“ für das gewählte Ergebnis möglich? (Knopf ausgrauen; den Grund nennt der Klick.)</summary>
    public bool CanShareSelected => SelectedRun is { IsImported: false } s && s.Kind != "ref";
}
