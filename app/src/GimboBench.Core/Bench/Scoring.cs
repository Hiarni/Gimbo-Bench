namespace GimboBench.Core.Bench;

/// <summary>
/// Punktzahlen: Jeder Test rechnet seinen Messwert gegen einen festen Referenzwert um (Bezug = 10 000 Punkte),
/// doppelte Leistung gibt doppelte Punkte. Kategorie und Gesamtwert sind geometrische Mittel, damit ein einzelner
/// Ausreißer nicht alles bestimmt. Die Referenzwerte ändern sich nie, sonst wären alte Ergebnisse nicht mehr vergleichbar.
/// </summary>
public static class Scoring
{
    public const double Base = 10_000;

    /// <summary>Stand der Tests und der Referenzwerte. Erhöhen, sobald sich Messung oder Punkte ändern.</summary>
    public const int TestVersion = 3;

    /// <summary>Messwert, bei dem ein Test 10 000 Punkte gibt: Median aus drei Durchläufen mit den Vorgaben des Programms auf dem Referenz-PC
    /// (Ryzen 7 5700X, 2 × 32 GB DDR4-3200, GeForce RTX 4070 SUPER, MSI M450 1 TB NVMe PCIe 4.0 ohne DRAM-Cache).</summary>
    public static readonly IReadOnlyDictionary<string, double> Reference = new Dictionary<string, double>
    {
        ["cpu.render.1"] = 0.875,     // Pfadverfolgung: Millionen Abtastungen/s, ein Kern
        ["cpu.render.n"] = 6.90,      // alle Kerne
        ["cpu.lz.1"] = 123,           // Kompression + Entpacken: MB/s
        ["cpu.lz.n"] = 891,
        ["cpu.nbody.1"] = 59.4,         // Vektor-Physik: GFLOPS
        ["cpu.nbody.n"] = 408,
        ["cpu.crypto.1"] = 3728,      // AES-GCM + SHA-256: MB/s
        ["cpu.crypto.n"] = 41130,
        ["mem.read"] = 41.7,            // GB/s
        ["mem.write"] = 25.4,
        ["mem.copy"] = 39.7,
        ["mem.latency"] = 86.8,         // ns (kleiner ist besser)
        ["disk.seq.q8.read"] = 3151,  // MB/s
        ["disk.seq.q8.write"] = 1297,
        ["disk.seq.q1.read"] = 1696,
        ["disk.seq.q1.write"] = 1276,
        ["disk.rnd.q32.read"] = 788,
        ["disk.rnd.q32.write"] = 1058,
        ["disk.rnd.q1.read"] = 47.0,
        ["disk.rnd.q1.write"] = 85.7,
        // 3D-Welten bringen ihren Referenzwert (Bilder/s) in ihrer Beschreibung mit, siehe WorldInfo.ReferenceFps
        ["gpu.flops"] = 37.5,           // TFLOPS FP32
        ["gpu.bandwidth"] = 496,     // GB/s
    };

    /// <summary>Gewichtung der Kategorien im Gesamtwert.</summary>
    public static double Weight(BenchCategory c) => c switch
    {
        BenchCategory.Cpu => 0.30,
        BenchCategory.Gpu => 0.35,
        BenchCategory.Memory => 0.15,
        _ => 0.20,
    };

    public static readonly BenchCategory[] AllCategories = [BenchCategory.Cpu, BenchCategory.Gpu, BenchCategory.Memory, BenchCategory.Disk];

    /// <summary>Nur mit allen bewerteten Tests ist ein Bereichswert vergleichbar: ohne Mehrkern- oder Schreibtests fiele er niedriger aus.</summary>
    public static bool Complete(BenchRun run, BenchCategory c) =>
        Reference.Keys.Where(k => CategoryOf(k) == c).All(id => run.Tests.Any(t => t.Id == id && t.Ok));

    /// <summary>Punkte eines Bereichs für einen Vergleich: nur vollständig gemessen, gegen den Referenz-PC (er spiegelt die Tests des Laufs)
    /// oder mit genau denselben bewerteten Tests wie das Gegenüber. Ein Lauf nur mit „Ein Kern“ stünde sonst mit großem Minus gegen einen vollen,
    /// obwohl kein Test langsamer war.</summary>
    public static double ComparableScore(BenchRun run, BenchRun other, BenchCategory c)
    {
        if (Complete(run, c) || run.Kind == "ref" || other.Kind == "ref") return run.CategoryScore(c);
        // dieselbe Auswahl wie Category: Welten zählen in keinen Bereich
        static HashSet<string> Rated(BenchRun r, BenchCategory c) =>
            [.. r.Tests.Where(t => t.Category == c && t.Ok && !t.Id.StartsWith("gpu.world.", StringComparison.Ordinal)).Select(t => t.Id)];
        return Rated(run, c).SetEquals(Rated(other, c)) ? run.CategoryScore(c) : 0;
    }

    /// <summary>Hauptwert für einen Vergleich, 0 = nicht vergleichbar: gleiche Art, Bereiche wie in <see cref="ComparableScore"/>, und eine 3D-Welt nur gegen dieselbe Welt
    /// (nicht gegen die Punkte des Rechentests).</summary>
    public static double ComparableMain(BenchRun run, BenchRun other)
    {
        if (run.Kind != other.Kind && run.Kind != "ref" && other.Kind != "ref") return 0;
        if (run.Kind == "all" || other.Kind == "all") return run.Total;
        static bool Rated(BenchRun r) => r.Categories.Any(c => r.CategoryScore(c) > 0);
        if (Rated(run) || Rated(other)) return run.Categories.Select(c => ComparableScore(run, other, c)).DefaultIfEmpty(0).Max();
        return run.Tests.Where(t => t.Ok && !Worlds.WorldRunner.IsPart(t.Id) && other.Tests.Any(o => o.Id == t.Id && o.Ok)).Select(t => t.Score).DefaultIfEmpty(0).Max();
    }

    /// <summary>Mindestens ein Test gelang in beiden Läufen; sonst stünde im Vergleich lauter „–“.</summary>
    public static bool ShareTest(BenchRun a, BenchRun b) => a.Tests.Any(t => t.Ok && b.Tests.Any(o => o.Id == t.Id && o.Ok));

    private static BenchCategory? CategoryOf(string id) =>
        id.StartsWith("cpu.", StringComparison.Ordinal) ? BenchCategory.Cpu
        : id.StartsWith("gpu.", StringComparison.Ordinal) ? BenchCategory.Gpu
        : id.StartsWith("mem.", StringComparison.Ordinal) ? BenchCategory.Memory
        : id.StartsWith("disk.", StringComparison.Ordinal) ? BenchCategory.Disk
        : null;

    /// <summary>Tests, bei denen weniger besser ist (Latenz).</summary>
    public static bool LowerIsBetter(string key) => key == "mem.latency";

    public static double Points(string key, double value, bool higherIsBetter = true)
    {
        if (value <= 0 || !double.IsFinite(value) || !Reference.TryGetValue(key, out var r)) return 0;
        return higherIsBetter ? Base * value / r : Base * r / value;
    }

    /// <summary>Punkte gegen einen ausdrücklich angegebenen Referenzwert (3D-Welten).</summary>
    public static double PointsFor(double reference, double value) =>
        value <= 0 || reference <= 0 || !double.IsFinite(value) ? 0 : Base * value / reference;

    public static double GeoMean(IEnumerable<double> values)
    {
        double sum = 0;
        int n = 0;
        foreach (var v in values)
        {
            if (v <= 0 || !double.IsFinite(v)) continue;
            sum += Math.Log(v);
            n++;
        }
        return n == 0 ? 0 : Math.Exp(sum / n);
    }

    // 3D-Welten zählen nicht im Bereich: geteilt wird er ohne sie, sonst wichen beide Werte ab
    public static double Category(IEnumerable<TestResult> tests) =>
        GeoMean(tests.Where(t => t.Ok && !t.Id.StartsWith("gpu.world.", StringComparison.Ordinal)).Select(t => t.Score));

    /// <summary>Gesamtwert: gewichtetes geometrisches Mittel der vorhandenen Kategorien.</summary>
    public static double Total(BenchRun run)
    {
        // Komplett-Test nur mit allen vier Bereichen vollständig wie in der Übersicht, sonst zeigte dieselbe Messung zwei Gesamtwerte
        if (run.Kind == "all" && !AllCategories.All(c => Complete(run, c))) return 0;
        double sum = 0, w = 0;
        foreach (var c in run.Categories)
        {
            var s = run.CategoryScore(c);
            if (s <= 0) continue;
            sum += Weight(c) * Math.Log(s);
            w += Weight(c);
        }
        return w == 0 ? 0 : Math.Exp(sum / w);
    }

    /// <summary>Einstufung für die Anzeige (Farbe und Wort), bezogen auf 10 000 = Referenz-PC.</summary>
    public static int Tier(double score) => score switch
    {
        <= 0 => 0,
        < 3_000 => 1,
        < 7_000 => 2,
        < 13_000 => 3,
        < 22_000 => 4,
        _ => 5,
    };
}
