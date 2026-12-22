namespace GimboBench.Core.Bench;

/// <summary>Beschriftung der Cache-Kurve: welche Messpunkte zu L1, L2, L3 und RAM gehören.</summary>
public static class CacheLevels
{
    /// <param name="latency">Wartezeit je Datenmenge, aufsteigend; darf noch wachsen.</param>
    /// <param name="complete">Kurve fertig: die letzte Stufe ist dann der RAM.</param>
    public static List<(string Name, int From, int To)> Find(IReadOnlyList<double> latency, bool complete)
    {
        // Stufen: wo die Latenz springt
        var steps = new List<(int From, int To)>();
        int start = 0;
        for (int i = 1; i <= latency.Count; i++)
        {
            if (i < latency.Count && latency[i] <= latency[i - 1] * 1.7) continue;
            steps.Add((start, i - 1));
            start = i;
        }
        // mehr als vier Stufen: ein einzelner Punkt zwischen zwei Sprüngen ist ein Übergang (halb im Cache, halb im RAM). Von hinten, denn
        // auch ein kleiner L3 kann aus nur einem Punkt bestehen
        while (steps.Count > 4 && steps.FindLastIndex(steps.Count - 2, steps.Count - 2, s => s.From == s.To) is > 0 and var single) steps.RemoveAt(single);
        string[] caches = ["L1", "L2", "L3"];
        var list = new List<(string, int, int)>();
        for (int s = 0; s < steps.Count; s++)
        {
            bool ram = complete && s > 0 && s == steps.Count - 1;
            if (ram || s < caches.Length) list.Add((ram ? "RAM" : caches[s], steps[s].From, steps[s].To));
        }
        return list;
    }
}
