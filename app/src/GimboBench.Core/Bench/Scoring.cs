namespace GimboBench.Core.Bench;

/// <summary>
/// Punktzahlen: Jeder Test rechnet seinen Messwert gegen einen festen Bezugswert um (Bezug = 10 000 Punkte),
/// doppelte Leistung gibt doppelte Punkte. Kategorie und Gesamtwert sind geometrische Mittel, damit ein einzelner
/// Ausreißer nicht alles bestimmt. Die Bezugswerte ändern sich nie, sonst wären alte Ergebnisse nicht mehr vergleichbar.
/// </summary>
public static class Scoring
{
    public const double Base = 10_000;

    /// <summary>Stand der Tests und der Bezugswerte. Erhöhen, sobald sich Messung oder Punkte ändern.</summary>
    public const int TestVersion = 1;

    /// <summary>Messwert, bei dem ein Test 10 000 Punkte gibt. Bezugs-PC: Ryzen 7 5700X (8 Kerne, 16 Threads), 2 × 32 GB DDR4-3200,
    /// GeForce RTX 4070 SUPER, NVMe-SSD (PCIe 4.0, ohne DRAM-Cache).</summary>
    public static readonly IReadOnlyDictionary<string, double> Reference = new Dictionary<string, double>
    {
        // CPU (Arbeit je Sekunde)
        ["cpu.render.1"] = 0.9,     // Pfadverfolgung: Millionen Abtastungen/s, ein Kern
        ["cpu.render.n"] = 7.0,      // alle Kerne
        ["cpu.lz.1"] = 115,           // Kompression + Entpacken: MB/s
        ["cpu.lz.n"] = 850,
        ["cpu.nbody.1"] = 50,         // Vektor-Physik: GFLOPS
        ["cpu.nbody.n"] = 350,
        ["cpu.crypto.1"] = 3600,      // AES-GCM + SHA-256: MB/s
        ["cpu.crypto.n"] = 36000,
        // Arbeitsspeicher
        ["mem.read"] = 40,            // GB/s
        ["mem.write"] = 25,
        ["mem.copy"] = 38,
        ["mem.latency"] = 90,         // ns (kleiner ist besser)
        // Datenträger (MB/s)
        ["disk.seq.q8.read"] = 3300,
        ["disk.seq.q8.write"] = 2800,
        ["disk.seq.q1.read"] = 1700,
        ["disk.seq.q1.write"] = 1800,
        ["disk.rnd.q32.read"] = 850,
        ["disk.rnd.q32.write"] = 1100,
        ["disk.rnd.q1.read"] = 46,
        ["disk.rnd.q1.write"] = 90,
        // Grafik
        // 3D-Welten bringen ihren Bezugswert (Bilder/s) in ihrer Beschreibung mit, siehe WorldInfo.ReferenceFps
        ["gpu.flops"] = 37,           // TFLOPS FP32
        ["gpu.bandwidth"] = 430,     // GB/s
    };

    /// <summary>Gewichtung der Kategorien im Gesamtwert.</summary>
    public static double Weight(BenchCategory c) => c switch
    {
        BenchCategory.Cpu => 0.30,
        BenchCategory.Gpu => 0.35,
        BenchCategory.Memory => 0.15,
        _ => 0.20,
    };

    public static double Points(string key, double value, bool higherIsBetter = true)
    {
        if (value <= 0 || !double.IsFinite(value) || !Reference.TryGetValue(key, out var r)) return 0;
        return higherIsBetter ? Base * value / r : Base * r / value;
    }

    /// <summary>Punkte gegen einen ausdrücklich angegebenen Bezugswert (3D-Welten).</summary>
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

    public static double Category(IEnumerable<TestResult> tests) => GeoMean(tests.Where(t => t.Ok).Select(t => t.Score));

    /// <summary>Gesamtwert: gewichtetes geometrisches Mittel der vorhandenen Kategorien.</summary>
    public static double Total(BenchRun run)
    {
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

    /// <summary>Einstufung für die Anzeige (Farbe und Wort), bezogen auf 10 000 = Bezugs-PC.</summary>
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
