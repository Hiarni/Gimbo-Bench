using System.Globalization;

namespace GimboBench.Core.Online;

/// <summary>
/// Regeln der Wartelisten fürs Teilen und Herausnehmen. Einträge haben die Form „Kennung|Zeit UTC“ (ISO 8601).
/// Die Zeiten hängen an der Prüfung online (tools/accept.py im Ergebnis-Repo): dort gilt ein Herausnehmen erst nach 30 min als erledigt,
/// darum muss <see cref="GoneCheckAfter"/> darunter bleiben.
/// </summary>
public static class OnlineQueue
{
    /// <summary>So lange zeigt ein gesendetes Ergebnis „wird geprüft“. Fällt der Anstoß des Servers aus, nimmt es erst der Zeitplan auf, gemessen bis zu 10 Stunden später.</summary>
    public static readonly TimeSpan PendingFor = TimeSpan.FromHours(24);

    /// <summary>Nie aufgenommene Sendungen fallen danach aus der Liste.</summary>
    public static readonly TimeSpan PendingKeep = TimeSpan.FromDays(14);

    /// <summary>Führt eine Liste, die so lange nach dem Herausnehmen entstand, das Ergebnis noch, ist das Herausnehmen gescheitert.</summary>
    public static readonly TimeSpan GoneCheckAfter = TimeSpan.FromMinutes(20);

    public static string Entry(string id, DateTime utc) => id + "|" + utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

    public static string Id(string entry) => entry.Split('|')[0];

    public static DateTime? Time(string entry)
    {
        var i = entry.IndexOf('|');
        return i > 0 && DateTime.TryParse(entry[(i + 1)..], CultureInfo.InvariantCulture,
                                          DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t) ? t : null;
    }

    /// <summary>Zeitpunkte so weit in der Zukunft stammen von einer vorgehenden Uhr: sie gelten als abgelaufen, sonst hinge „wird geprüft“ bis dahin.</summary>
    private static readonly TimeSpan Skew = TimeSpan.FromDays(1);

    public static bool SentWithin(IEnumerable<string> pending, string id, TimeSpan span, DateTime utcNow) =>
        pending.Any(p => Id(p).Equals(id, StringComparison.OrdinalIgnoreCase) && Time(p) is { } t && utcNow - t < span && t - utcNow < Skew);

    /// <summary>Herausnehmen gescheitert? Nur eine Liste, die deutlich nach dem Herausnehmen erneuert wurde, darf das entscheiden.</summary>
    public static bool GoneFailed(string entry, ISet<string> listed, DateTime listUpdatedUtc) =>
        listed.Contains(Id(entry)) && Time(entry) is { } t && listUpdatedUtc > t + GoneCheckAfter;

    /// <summary>Aufgenommen (geteilt) oder seit <see cref="PendingKeep"/> nie aufgenommen: fällt aus der Warteliste.</summary>
    public static bool PendingDone(string entry, IEnumerable<string> shared, DateTime utcNow) =>
        shared.Contains(Id(entry), StringComparer.OrdinalIgnoreCase) || Time(entry) is not { } t || utcNow - t >= PendingKeep || t - utcNow >= Skew;

    /// <summary>
    /// Nach dem Laden der Online-Liste: welche eigenen Läufe geteilt sind, welche je geteilt waren (Schutz beim Löschen) und welche über GitHub kamen.
    /// <paramref name="partial"/>: Ergebnisdatei gesperrt oder beiseitegelegt, es fehlen eigene Läufe, darum nur dazunehmen, nichts austragen.
    /// </summary>
    public static (HashSet<string> Shared, HashSet<string> Known, HashSet<string> ViaGithub) Bookkeep(
        IEnumerable<(string Id, int Issue)> listed, IEnumerable<string> own, IEnumerable<string> gone, bool partial,
        IEnumerable<string> prevShared, IEnumerable<string> prevKnown, IEnumerable<string> prevGithub)
    {
        var cmp = StringComparer.OrdinalIgnoreCase;
        var ownSet = new HashSet<string>(own, cmp);
        var entries = listed.ToList();
        var shared = new HashSet<string>(entries.Select(e => e.Id), cmp);
        shared.IntersectWith(ownSet);
        shared.ExceptWith(gone); // herausgenommen: die Liste führt es bis zur nächsten Prüfung noch
        // über GitHub geteilte merken: ist die Liste später aus, darf das Löschen kein Entfernen versprechen
        var github = new HashSet<string>(entries.Where(e => e.Issue > 0 && shared.Contains(e.Id)).Select(e => e.Id), cmp);
        if (partial)
        {
            shared.UnionWith(prevShared);
            github.UnionWith(prevGithub);
        }
        // gemerkt wird nur dazu: eine ältere Liste (Zwischenspeicher, Ersatz-Server) darf den Schutz beim Löschen nicht wegnehmen
        var known = new HashSet<string>(prevKnown, cmp);
        if (!partial) known.IntersectWith(ownSet);
        known.UnionWith(shared);
        return (shared, known, github);
    }
}
