using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Cpu;
using GimboBench.Core.Bench.Disk;
using GimboBench.Core.SystemInfo;

namespace GimboBench.App;

/// <summary>Beispielergebnisse für die Bildschirmfotos (README) und den Demo-Modus. Werte nahe am Bezugs-PC, leicht gestreut.</summary>
internal static class DemoData
{
    public static IEnumerable<BenchRun> Runs()
    {
        var m = Machine.Current;
        // älteste zuerst, damit der neueste Lauf oben steht
        double[] scale = [0.93, 0.97, 1.04];
        for (int i = 0; i < scale.Length; i++)
        {
            var run = new BenchRun
            {
                Kind = "all",
                When = DateTime.Today.AddDays(-(scale.Length - i) * 3).AddHours(20).AddMinutes(14 * i),
                AppVersion = "1.0.0",
                Cpu = m.CpuName,
                Gpu = m.GpuSummary,
                Ram = m.RamSummary,
                Os = m.Os,
            };
            var rnd = new Random(42 + i);
            double F() => scale[i] * (0.96 + rnd.NextDouble() * 0.08);
            foreach (var t in CpuBench.Tests)
            {
                foreach (var (suffix, de, en) in new[] { ("1", "ein Kern", "single core"), ("n", "alle Kerne", "all cores") })
                {
                    var id = $"cpu.{t.Id}.{suffix}";
                    var v = Scoring.Reference[id] * F();
                    run.Tests.Add(Make(id, BenchCategory.Cpu, t.De, t.En, v, t.Unit, true, (suffix == "1" ? "Threads 1" : "Threads 16")));
                }
            }
            foreach (var (id, de, en, unit, hib) in new[]
                     {
                         ("mem.read", "Lesen", "Read", "GB/s", true), ("mem.write", "Schreiben", "Write", "GB/s", true),
                         ("mem.copy", "Kopieren", "Copy", "GB/s", true), ("mem.latency", "Latenz", "Latency", "ns", false),
                     })
            {
                var f = F();
                var v = hib ? Scoring.Reference[id] * f : Scoring.Reference[id] / f;
                var t = Make(id, BenchCategory.Memory, de, en, v, unit, hib, null);
                if (id == "mem.latency")
                {
                    t.SeriesX = [];
                    t.Series = [];
                    long[] kb = [8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384, 32768, 65536, 131072];
                    foreach (var k in kb)
                    {
                        t.SeriesX.Add(k * 1024);
                        t.Series.Add(k <= 32 ? 0.9 : k <= 512 ? 2.8 + k / 512.0 : k <= 32768 ? 9 + k / 4096.0 : v * (0.75 + 0.25 * Math.Min(1, k / 131072.0)));
                    }
                }
                run.Tests.Add(t);
            }
            foreach (var d in DiskBench.Tests)
            {
                foreach (var (rw, de, en) in new[] { ("read", "Lesen", "Read"), ("write", "Schreiben", "Write") })
                {
                    var id = $"{d.Id}.{rw}";
                    var v = Scoring.Reference[id] * F();
                    var t = Make(id, BenchCategory.Disk, $"{d.Label} {de}", $"{d.Label} {en}", v, "MB/s", true, null);
                    t.Metrics.Add(Metric.Of("iops", "IOPS", "IOPS", v * 1e6 / d.Block, ""));
                    run.Tests.Add(t);
                }
            }
            run.Tests.Add(Make("gpu.flops", BenchCategory.Gpu, "Rechenleistung FP32", "Compute FP32", Scoring.Reference["gpu.flops"] * F(), "TFLOPS", true, null));
            run.Tests.Add(Make("gpu.bandwidth", BenchCategory.Gpu, "Grafikspeicher", "Video memory", Scoring.Reference["gpu.bandwidth"] * F(), "GB/s", true, null));
            yield return run;
        }
    }

    private static TestResult Make(string id, BenchCategory c, string de, string en, double v, string unit, bool hib, string? extra)
    {
        var t = new TestResult { Id = id, Category = c, De = de, En = en, Seconds = 10 };
        t.Metrics.Add(Metric.Of("value", de, en, v, unit, hib));
        t.Score = Scoring.Points(id, v, hib);
        return t;
    }
}
