namespace GimboBench.Core.Bench.Cpu;

/// <summary>Ein CPU-Test, je einmal mit einem Kern und mit allen Kernen.</summary>
public sealed record CpuTest(string Id, string De, string En, string Unit, string DescDe, string DescEn);

/// <summary>Die CPU-Tests: Rendern (Pfadverfolgung), Kompression, Vektor-Physik und Verschlüsselung.</summary>
public sealed class CpuBench
{
    public static readonly CpuTest[] Tests =
    [
        new("render", "Rendern", "Rendering", "MS/s", "Pfadverfolgung mit Glas, Metall und weichen Schatten", "Path tracing with glass, metal and soft shadows"),
        new("lz", "Kompression", "Compression", "MB/s", "Packen und Entpacken mit Prüfung, viel Ganzzahl-Arbeit", "Pack and unpack with verification, integer heavy"),
        new("nbody", "Vektor-Physik", "Vector physics", "GFLOPS", "Gravitation von 1 024 Körpern mit AVX", "Gravity of 1,024 bodies with AVX"),
        new("crypto", "Verschlüsselung", "Encryption", "MB/s", "AES-256-GCM und SHA-256", "AES-256-GCM and SHA-256"),
    ];

    public int Seconds { get; init; } = 10;
    public int Threads { get; init; } = Environment.ProcessorCount;
    public bool Single { get; init; } = true;
    public bool Multi { get; init; } = true;

    /// <summary>Nur diese Tests (Ids aus <see cref="Tests"/>); leer = alle.</summary>
    public IReadOnlyCollection<string>? Only { get; init; }

    /// <summary>Meldet den Renderer, sobald der Rendertest beginnt (für die Live-Ansicht).</summary>
    public Action<PathTracer?>? RenderView { get; init; }

    public const int RenderWidth = 960, RenderHeight = 540;

    public List<TestResult> Run(BenchContext ctx)
    {
        var results = new List<TestResult>();
        var tests = Tests.Where(t => Only is null || Only.Count == 0 || Only.Contains(t.Id)).ToList();
        var modes = new List<bool>();
        if (Single) modes.Add(false);
        if (Multi) modes.Add(true);
        int total = tests.Count * modes.Count, index = 0;
        foreach (var multi in modes)
        {
            foreach (var t in tests)
            {
                ctx.Token.ThrowIfCancellationRequested();
                int threads = multi ? Math.Max(1, Threads) : 1;
                ctx.Status(L(t.De, t.En) + " · " + (multi ? L($"{threads} Threads", $"{threads} threads") : L("1 Kern", "1 core")));
                double from = index / (double)total, to = (index + 1) / (double)total;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var r = new TestResult
                {
                    Id = $"cpu.{t.Id}.{(multi ? "n" : "1")}",
                    Category = BenchCategory.Cpu,
                    De = t.De + (multi ? " · alle Kerne" : " · ein Kern"),
                    En = t.En + (multi ? " · all cores" : " · single core"),
                };
                try
                {
                    double rate = RunOne(t.Id, threads, ctx, from, to, out var unitScale);
                    var value = rate * unitScale;
                    r.Score = Scoring.Points(r.Id, value);
                    r.Metrics.Add(Metric.Of("rate", t.De, t.En, value, t.Unit));
                    r.Metrics.Add(Metric.Of("threads", "Threads", "Threads", threads, ""));
                    if (t.Id == "nbody") r.Metrics.Add(Metric.Of("simd", "Vektorbreite " + NBodyWorker.VectorWidth, "Vector width " + NBodyWorker.VectorWidth, System.Numerics.Vector<float>.Count * 32, "Bit"));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    r.Error = ex.Message;
                }
                r.Seconds = sw.Elapsed.TotalSeconds;
                results.Add(r);
                ctx.Result(r);
                index++;
            }
        }
        RenderView?.Invoke(null);
        return results;
    }

    private static string L(string de, string en) => Util.L.T(de, en);

    private double RunOne(string id, int threads, BenchContext ctx, double from, double to, out double unitScale)
    {
        var warm = TimeSpan.FromSeconds(Math.Min(2, Seconds * 0.2));
        var measure = TimeSpan.FromSeconds(Seconds);
        unitScale = 1;
        void Rate(double v) => ctx.Live("cpu.rate", v);
        switch (id)
        {
            case "render":
            {
                var tracer = new PathTracer(RenderWidth, RenderHeight, threads);
                RenderView?.Invoke(tracer);
                unitScale = 1e-6; // Abtastungen → Millionen
                return TimedRunner.Run(threads, warm, measure, i => new FuncWorker(() => tracer.RenderNext(i)), ctx, from, to, v => Rate(v * 1e-6));
            }
            case "lz":
                return TimedRunner.Run(threads, warm, measure, i => new LzWorker(i), ctx, from, to, Rate);
            case "nbody":
                return TimedRunner.Run(threads, warm, measure, i => new NBodyWorker(i), ctx, from, to, Rate);
            default:
                return TimedRunner.Run(threads, warm, measure, i => new CryptoWorker(i), ctx, from, to, Rate);
        }
    }
}
