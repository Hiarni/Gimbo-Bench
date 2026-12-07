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
        var setup = SystemDetails.Snapshot(m.Groups());
        // ein eingelesenes Ergebnis eines stärkeren PCs zum Vergleichen (ganz unten)
        var other = Run(DateTime.Today.AddDays(-12).AddHours(18), [1.55, 2.3, 1.45, 1.6], 7,
                        "AMD Ryzen 9 9950X3D 16-Core Processor", "NVIDIA GeForce RTX 5090", "64 GB DDR5-6000 · 2 Module", m.Os, OtherSetup());
        other.Imported = true;
        yield return other;
        // älteste zuerst, damit der neueste Lauf oben steht
        double[] scale = [0.93, 0.97, 1.04];
        for (int i = 0; i < scale.Length; i++)
            yield return Run(DateTime.Today.AddDays(-(scale.Length - i) * 3).AddHours(20).AddMinutes(14 * i), [scale[i], scale[i], scale[i], scale[i]], 42 + i,
                             m.CpuName, m.GpuSummary, m.RamSummary, m.Os, setup);
    }

    private static List<SetupGroup> OtherSetup()
    {
        SetupGroup G(string key, string de, string en, string head, params (string De, string En, string V)[] rows) => new()
        {
            Key = key, De = de, En = en, Headline = head,
            Rows = rows.Select(r => new SetupRow { De = r.De, En = r.En, Value = r.V }).ToList(),
        };
        return
        [
            G("cpu", "Prozessor", "Processor", "AMD Ryzen 9 9950X3D 16-Core Processor",
              ("Hersteller", "Maker", "AMD"), ("Kerne / Threads", "Cores / threads", "16 / 32"), ("Grundtakt", "Base clock", "4 300 MHz"),
              ("Sockel", "Socket", "AM5"), ("L3-Cache", "L3 cache", "128 MB"),
              ("Befehlssätze", "Instruction sets", "SSE4.2 · AVX · AVX2 · FMA3 · AVX-512 · AES-NI · SHA")),
            G("ram", "Arbeitsspeicher", "Memory", "64 GB DDR5-6000 · 2 Module",
              ("Gesamt", "Total", "63,9 GB"), ("Steckplätze belegt", "Slots used", "2 / 4"), ("Spannung", "Voltage", "1,350 V")),
            G("gpu", "Grafik", "Graphics", "NVIDIA GeForce RTX 5090",
              ("Grafikkarte", "Graphics card", "NVIDIA GeForce RTX 5090"), ("PCI Express", "PCI Express", "5.0 x16 (gerade 5.0 x16)"),
              ("Leistungsgrenze", "Power limit", "575 W"), ("Resizable BAR", "Resizable BAR", "an")),
            G("board", "Mainboard und Firmware", "Motherboard and firmware", "X870E",
              ("Startmodus", "Boot mode", "UEFI"), ("Secure Boot", "Secure Boot", "an")),
            G("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "",
              ("Energiesparplan", "Power plan", "Ausbalanciert"), ("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", "an"),
              ("Spielmodus", "Game Mode", "an"), ("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", "aus")),
        ];
    }

    /// <summary>Ein Komplett-Test; <paramref name="scale"/> skaliert CPU, GPU, Speicher, Laufwerk.</summary>
    private static BenchRun Run(DateTime when, double[] scale, int seed, string cpu, string gpu, string ram, string os, List<SetupGroup> setup)
    {
        {
            var run = new BenchRun
            {
                Kind = "all",
                When = when,
                AppVersion = "1.0.0",
                TestVersion = Scoring.TestVersion,
                Cpu = cpu,
                Gpu = gpu,
                Ram = ram,
                Os = os,
                Setup = setup,
            };
            var rnd = new Random(seed);
            double scaleNow = scale[0];
            double F() => scaleNow * (0.96 + rnd.NextDouble() * 0.08);
            foreach (var t in CpuBench.Tests)
            {
                foreach (var (suffix, de, en) in new[] { ("1", "ein Kern", "single core"), ("n", "alle Kerne", "all cores") })
                {
                    var id = $"cpu.{t.Id}.{suffix}";
                    var v = Scoring.Reference[id] * F();
                    run.Tests.Add(Make(id, BenchCategory.Cpu, t.De, t.En, v, t.Unit, true, (suffix == "1" ? "Threads 1" : "Threads 16")));
                }
            }
            scaleNow = scale[2];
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
            scaleNow = scale[3];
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
            scaleNow = scale[1];
            run.Tests.Add(Make("gpu.flops", BenchCategory.Gpu, "Rechenleistung FP32", "Compute FP32", Scoring.Reference["gpu.flops"] * F(), "TFLOPS", true, null));
            run.Tests.Add(Make("gpu.bandwidth", BenchCategory.Gpu, "Grafikspeicher", "Video memory", Scoring.Reference["gpu.bandwidth"] * F(), "GB/s", true, null));
            return run;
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
