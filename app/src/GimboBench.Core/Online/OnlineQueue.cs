using System.Globalization;

namespace GimboBench.Core.Online;

/// <summary>
/// Regeln der Wartelisten fürs Teilen und Herausnehmen. Einträge haben die Form „Kennung|Zeit UTC“ (ISO 8601).
/// Die Zeiten hängen an der Prüfung online (tools/accept.py im Ergebnis-Repo): dort gilt ein Herausnehmen erst nach 30 min als erledigt,
/// darum muss <see cref="GoneCheckAfter"/> darunter bleiben.
/// </summary>
public static class OnlineQueue
{
    /// <summary>So lange zeigt ein gesendetes Ergebnis „wird geprüft“.</summary>
    public static readonly TimeSpan PendingFor = TimeSpan.FromHours(6);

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

    public static bool SentWithin(IEnumerable<string> pending, string id, TimeSpan span, DateTime utcNow) =>
        pending.Any(p => Id(p).Equals(id, StringComparison.OrdinalIgnoreCase) && Time(p) is { } t && utcNow - t < span);

    /// <summary>Herausnehmen gescheitert? Nur eine Liste, die deutlich nach dem Herausnehmen erneuert wurde, darf das entscheiden.</summary>
    public static bool GoneFailed(string entry, ISet<string> listed, DateTime listUpdatedUtc) =>
        listed.Contains(Id(entry)) && Time(entry) is { } t && listUpdatedUtc > t + GoneCheckAfter;

    /// <summary>Aufgenommen (geteilt) oder seit <see cref="PendingKeep"/> nie aufgenommen: fällt aus der Warteliste.</summary>
    public static bool PendingDone(string entry, IEnumerable<string> shared, DateTime utcNow) =>
        shared.Contains(Id(entry), StringComparer.OrdinalIgnoreCase) || Time(entry) is not { } t || utcNow - t >= PendingKeep;
}
