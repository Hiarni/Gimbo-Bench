using GimboBench.Core.Online;

namespace GimboBench.Core.Tests;

public class OnlineQueueTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
    private const string Id = "0b6f2a3e-4c1d-4f8e-9a7b-112233445566";

    [Fact]
    public void FailedRemovalOnlyFromALaterList()
    {
        var entry = OnlineQueue.Entry(Id, Now);
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Id.ToUpperInvariant() };
        // eine Liste kurz nach dem Herausnehmen darf es noch führen
        Assert.False(OnlineQueue.GoneFailed(entry, listed, Now.AddMinutes(10)));
        // eine deutlich spätere, die es noch führt: gescheitert
        Assert.True(OnlineQueue.GoneFailed(entry, listed, Now.AddMinutes(21)));
        // nicht mehr gelistet: erledigt
        Assert.False(OnlineQueue.GoneFailed(entry, new HashSet<string>(), Now.AddHours(2)));
        // die Prüfung online gibt einem abgelehnten Entfernen 30 min: die App muss früher nachsehen
        Assert.True(OnlineQueue.GoneCheckAfter < TimeSpan.FromMinutes(30));
    }

    [Fact]
    public void PendingShowsAndExpires()
    {
        var pending = new List<string> { OnlineQueue.Entry(Id, Now) };
        Assert.True(OnlineQueue.SentWithin(pending, Id, OnlineQueue.PendingFor, Now.AddHours(10)));
        Assert.False(OnlineQueue.SentWithin(pending, Id, OnlineQueue.PendingFor, Now.AddHours(25)));
        Assert.False(OnlineQueue.SentWithin(pending, "andere", OnlineQueue.PendingFor, Now));
        // aufgenommen oder nach 14 Tagen nie aufgenommen: fällt aus der Liste
        Assert.True(OnlineQueue.PendingDone(pending[0], [Id], Now));
        Assert.False(OnlineQueue.PendingDone(pending[0], [], Now.AddDays(13)));
        Assert.True(OnlineQueue.PendingDone(pending[0], [], Now.AddDays(14)));
        // kaputter Eintrag: weg statt ewig
        Assert.True(OnlineQueue.PendingDone(Id, [], Now));
        Assert.Equal(Id, OnlineQueue.Id(pending[0]));
        Assert.Equal(Now, OnlineQueue.Time(pending[0]));
    }

    private const string A = "aaaaaaaa-0000-0000-0000-000000000001", B = "bbbbbbbb-0000-0000-0000-000000000002", C = "cccccccc-0000-0000-0000-000000000003";

    [Fact]
    public void BookkeepSharedOnlyOwnAndNotGone()
    {
        var (shared, known, github) = OnlineQueue.Bookkeep([(A.ToUpperInvariant(), 0), (B, 7), ("fremd", 3)], [A, B], [B], false, [], [], []);
        Assert.Equal([A.ToUpperInvariant()], shared);      // fremde Läufe zählen nicht, herausgenommene auch nicht
        Assert.Contains(A, known);
        Assert.Empty(github);                               // B ist herausgenommen, also auch nicht „über GitHub“
    }

    [Fact]
    public void BookkeepKeepsProtectionFromOlderList()
    {
        // eine ältere Liste kennt A nicht mehr: als geteilt gemerkt bleibt es trotzdem (Schutz beim Löschen)
        var (shared, known, _) = OnlineQueue.Bookkeep([], [A, B], [], false, [A], [A, C], []);
        Assert.Empty(shared);
        Assert.Contains(A, known);
        Assert.DoesNotContain(C, known);                    // lokal gelöscht: fällt weg
    }

    [Fact]
    public void BookkeepPartialStoreOnlyAdds()
    {
        // Ergebnisdatei unvollständig: nichts austragen, auch nicht, was gerade fehlt
        var (shared, known, github) = OnlineQueue.Bookkeep([(B, 5)], [B], [], true, [A], [A, C], [A]);
        Assert.Equal(new HashSet<string> { A, B }, shared);
        Assert.Equal(new HashSet<string> { A, B, C }, known);
        Assert.Equal(new HashSet<string> { A, B }, github);
    }

    [Fact]
    public void TimesFromAClockRunningAheadExpire()
    {
        var now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
        var ahead = OnlineQueue.Entry("a", now.AddYears(1));
        // Uhr beim Teilen ein Jahr vor, inzwischen richtig gestellt: nicht ein Jahr lang „wird geprüft“
        Assert.False(OnlineQueue.SentWithin([ahead], "a", OnlineQueue.PendingFor, now));
        Assert.True(OnlineQueue.PendingDone(ahead, [], now));
        // ein paar Minuten Abweichung bleiben gültig
        var soon = OnlineQueue.Entry("a", now.AddMinutes(5));
        Assert.True(OnlineQueue.SentWithin([soon], "a", OnlineQueue.PendingFor, now));
        Assert.False(OnlineQueue.PendingDone(soon, [], now));
    }
}
