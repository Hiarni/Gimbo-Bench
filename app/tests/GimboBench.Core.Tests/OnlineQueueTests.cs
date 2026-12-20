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
        Assert.True(OnlineQueue.SentWithin(pending, Id, OnlineQueue.PendingFor, Now.AddHours(1)));
        Assert.False(OnlineQueue.SentWithin(pending, Id, OnlineQueue.PendingFor, Now.AddHours(7)));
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
}
