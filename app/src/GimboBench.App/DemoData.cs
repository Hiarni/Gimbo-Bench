using GimboBench.Core.Bench;
using GimboBench.Core.Bench.Cpu;
using GimboBench.Core.Bench.Disk;
using GimboBench.Core.Online;
using GimboBench.Core.SystemInfo;
using GimboBench.Core.Util;

namespace GimboBench.App;

/// <summary>Beispielergebnisse für die Bildschirmfotos (README) und den Demo-Modus: ein realistischer Spiele-PC gegen den Referenz-PC.</summary>
internal static class DemoData
{
    /// <summary>Demo-PC (Ryzen 7 7800X3D, RTX 4080 SUPER, DDR5-6000, Samsung 990 PRO) im Verhältnis zum Referenz-PC, je Test geschätzt.</summary>
    private static readonly Dictionary<string, double> ThisPc = new()
    {
        ["cpu.render.1"] = 1.27, ["cpu.lz.1"] = 1.31, ["cpu.nbody.1"] = 1.38, ["cpu.crypto.1"] = 1.24,
        ["cpu.render.n"] = 1.24, ["cpu.lz.n"] = 1.27, ["cpu.nbody.n"] = 1.33, ["cpu.crypto.n"] = 1.21,
        ["mem.read"] = 1.52, ["mem.write"] = 1.46, ["mem.copy"] = 1.44, ["mem.latency"] = 1.19,
        ["disk.seq.q8.read"] = 2.12, ["disk.seq.q8.write"] = 3.95, ["disk.seq.q1.read"] = 1.88, ["disk.seq.q1.write"] = 2.9,
        ["disk.rnd.q32.read"] = 1.74, ["disk.rnd.q32.write"] = 1.62, ["disk.rnd.q1.read"] = 1.71, ["disk.rnd.q1.write"] = 2.6,
        ["gpu.flops"] = 1.45, ["gpu.bandwidth"] = 1.43,
    };

    /// <summary>Eingelesenes Ergebnis eines stärkeren PCs (Ryzen 9 9950X3D, RTX 5090, DDR5-6000, PCIe-5.0-SSD).</summary>
    private static readonly Dictionary<string, double> OtherPc = new()
    {
        ["cpu.render.1"] = 1.52, ["cpu.lz.1"] = 1.55, ["cpu.nbody.1"] = 1.71, ["cpu.crypto.1"] = 1.46,
        ["cpu.render.n"] = 2.55, ["cpu.lz.n"] = 2.62, ["cpu.nbody.n"] = 2.81, ["cpu.crypto.n"] = 2.44,
        ["mem.read"] = 1.84, ["mem.write"] = 1.95, ["mem.copy"] = 1.78, ["mem.latency"] = 1.22,
        ["disk.seq.q8.read"] = 3.85, ["disk.seq.q8.write"] = 7.6, ["disk.seq.q1.read"] = 2.4, ["disk.seq.q1.write"] = 4.1,
        ["disk.rnd.q32.read"] = 2.1, ["disk.rnd.q32.write"] = 1.9, ["disk.rnd.q1.read"] = 1.95, ["disk.rnd.q1.write"] = 2.9,
        ["gpu.flops"] = 2.9, ["gpu.bandwidth"] = 3.05,
    };

    public static IEnumerable<BenchRun> Runs()
    {
        var m = Machine.Current;
        var setup = SystemDetails.Snapshot(m.Groups());
        // ein eingelesenes Ergebnis eines stärkeren PCs zum Vergleichen (ganz unten)
        var other = Run(DateTime.Today.AddDays(-12).AddHours(18), id => OtherPc[id], 7,
                        "AMD Ryzen 9 9950X3D 16-Core Processor", "NVIDIA GeForce RTX 5090", "64 GB DDR5-6000 · 2 Module", m.Os, OtherSetup());
        other.Imported = true;
        yield return other;
        // älteste zuerst, damit der neueste Lauf oben steht (vorher ältere Treiber und Standard-Speichertakt)
        double[] scale = [0.94, 0.97, 1.0];
        for (int i = 0; i < scale.Length; i++)
        {
            double k = scale[i];
            var withClocks = new List<SetupGroup> { Clocks(4.62 + 0.06 * i, 5.05, 2715 + 15 * i, 2790, 64 + i, 291 + 2 * i) };
            withClocks.AddRange(setup);
            // Werte für Übertakter (wie nach „Auslesen“), in den Ergebnissen nur mit „Erweitert“
            withClocks.AddRange(GimboBench.Core.SystemInfo.SystemDetails.Snapshot(GimboBench.Core.LowLevel.LowLevelStore.ToGroups(GimboBench.Core.LowLevel.LowLevelStore.Demo())));
            yield return Run(DateTime.Today.AddDays(-(scale.Length - i) * 3).AddHours(20).AddMinutes(14 * i), id => ThisPc[id] * k, 42 + i,
                             m.CpuName, m.GpuSummary, m.RamSummary, m.Os, withClocks);
        }
    }

    private static SetupGroup Clocks(double cpuAvg, double cpuPeak, int gpuAvg, int gpuPeak, int temp, int watt)
    {
        string Ghz(double v) => v.ToString("0.00", GimboBench.Core.Util.L.Culture);
        return new SetupGroup
        {
            Key = "clock", De = "Takt während der Messung", En = "Clocks during the test", Headline = $"{Ghz(cpuAvg)} / {Ghz(cpuPeak)} GHz",
            Rows =
            [
                new SetupRow { De = "Prozessor (Schnitt / Spitze)", En = "Processor (average / peak)", Value = $"{Ghz(cpuAvg)} / {Ghz(cpuPeak)} GHz" },
                new SetupRow { De = "Prozessor-Temperatur (höchste)", En = "Processor temperature (highest)", Value = $"{temp + 9} °C" },
                new SetupRow { De = "Prozessor-Leistung (höchste)", En = "Processor power (highest)", Value = $"{watt / 3} W" },
                new SetupRow { De = "Grafik (Schnitt / Spitze)", En = "Graphics (average / peak)", Value = $"{GimboBench.Core.Util.Fmt.N0(gpuAvg)} / {GimboBench.Core.Util.Fmt.N0(gpuPeak)} MHz" },
                new SetupRow { De = "Grafik-Temperatur (höchste)", En = "Graphics temperature (highest)", Value = $"{temp} °C" },
                new SetupRow { De = "Grafik-Leistung (höchste)", En = "Graphics power (highest)", Value = $"{watt} W", Advanced = true },
            ],
        };
    }

    private static SetupGroup Adv(SetupGroup g)
    {
        foreach (var r in g.Rows) r.Advanced = true;
        return g;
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
            Clocks(5.28, 5.74, 2605, 2810, 71, 548),
            G("cpu", "Prozessor", "Processor", "AMD Ryzen 9 9950X3D 16-Core Processor",
              ("Hersteller", "Maker", "AMD"), ("Kerne / Threads", "Cores / threads", "16 / 32"), ("Grundtakt", "Base clock", L.Dec("4 300 MHz")),
              ("Sockel", "Socket", "AM5"), ("Generation", "Generation", "Zen 5 (Granite Ridge)"), ("L2-Cache", "L2 cache", L.Dec("16,0 MB")), ("L3-Cache", "L3 cache", "128 MB"),
              ("Befehlssätze", "Instruction sets", "SSE4.2 · AVX · AVX2 · FMA3 · AVX-512 · AES-NI · SHA")),
            G("ram", "Arbeitsspeicher", "Memory", "64 GB DDR5-6000 · 2 Module",
              ("Gesamt", "Total", L.Dec("63,6 GB")), ("Steckplätze belegt", "Slots used", "2 / 4"), ("Speichertakt", "Memory speed", "DDR5-6000 · 3 000 MHz"),
              ("Betriebsart", "Channel mode", "Dual-Channel"), ("Spannung (laut BIOS)", "Voltage (as reported by BIOS)", L.Dec("1,350 V"))),
            Adv(G("timings", "Speicher-Timings", "Memory timings", "28-36-36-76 · 1T",
              ("tCL", "tCL", "28"), ("tRCDRD", "tRCDRD", "36"), ("tRCDWR", "tRCDWR", "36"), ("tRP", "tRP", "36"), ("tRAS", "tRAS", "76"),
              ("tRC", "tRC", "112"), ("tRFC", "tRFC", "500 (167 ns)"), ("tRRDS", "tRRDS", "8"), ("tRRDL", "tRRDL", "8"), ("tFAW", "tFAW", "20"),
              ("tWR", "tWR", "48"), ("tREFI", "tREFI", "65535"), ("Command Rate", "Command rate", "1T"))),
            Adv(G("oc", "Takte, Spannungen und Grenzen", "Clocks, voltages and limits", "FCLK 2 100 MHz",
              ("Speichertakt (MCLK)", "Memory clock (MCLK)", L.Dec("3 000 MHz")), ("Speichercontroller (UCLK)", "Memory controller (UCLK)", L.Dec("3 000 MHz · 1:1")),
              ("Infinity Fabric (FCLK)", "Infinity Fabric (FCLK)", L.Dec("2 100 MHz")), ("SoC-Spannung (VSOC)", "SoC voltage (VSOC)", L.Dec("1,2000 V")),
              ("VDDP", "VDDP", L.Dec("1,0500 V")))),
            G("gpu", "Grafik", "Graphics", "NVIDIA GeForce RTX 5090",
              ("Grafikkarte", "Graphics card", "NVIDIA GeForce RTX 5090"), ("Grafikspeicher", "Video memory", L.Dec("32,0 GB · 512 Bit")),
              ("PCI Express", "PCI Express", "5.0 x16 (gerade 5.0 x16)"), ("Leistungsgrenze", "Power limit", "575 W"),
              ("Basistakt", "Base clock", L.Dec("2 017 MHz")), ("Boost-Takt", "Boost clock", L.Dec("2 407 MHz")),
              ("Höchsttakt Grafik", "Max graphics clock", L.Dec("3 090 MHz")), ("Resizable BAR", "Resizable BAR", "an"),
              ("Architektur", "Architecture", "Blackwell"), ("Shader (CUDA-Kerne)", "Shaders (CUDA cores)", L.Dec("21 760 · 170 SM")),
              ("RT-Kerne / Tensor-Kerne", "RT cores / Tensor cores", "170 / 680")),
            G("board", "Mainboard und Firmware", "Motherboard and firmware", "X870E",
              ("Startmodus", "Boot mode", "UEFI"), ("Secure Boot", "Secure Boot", "an")),
            G("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "",
              ("Energiesparplan", "Power plan", "Ausbalanciert"), ("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", "an"),
              ("Spielmodus", "Game Mode", "an"), ("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", "aus")),
        ];
    }

    /// <summary>Ein Komplett-Test; <paramref name="factor"/> gibt je Test das Verhältnis zum Referenzwert.</summary>
    private static BenchRun Run(DateTime when, Func<string, double> factor, int seed, string cpu, string gpu, string ram, string os, List<SetupGroup> setup)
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
            double F(string id) => factor(id) * (0.98 + rnd.NextDouble() * 0.04);
            foreach (var t in CpuBench.Tests)
            {
                foreach (var (suffix, de, en) in new[] { ("1", "ein Kern", "single core"), ("n", "alle Kerne", "all cores") })
                {
                    var id = $"cpu.{t.Id}.{suffix}";
                    var v = Scoring.Reference[id] * F(id);
                    run.Tests.Add(Make(id, BenchCategory.Cpu, t.De, t.En, v, t.Unit, true, (suffix == "1" ? "Threads 1" : "Threads 16")));
                }
            }
            foreach (var (id, de, en, unit, hib) in new[]
                     {
                         ("mem.read", "Lesen", "Read", "GB/s", true), ("mem.write", "Schreiben", "Write", "GB/s", true),
                         ("mem.copy", "Kopieren", "Copy", "GB/s", true), ("mem.latency", "Latenz", "Latency", "ns", false),
                     })
            {
                var f = F(id);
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
                    var v = Scoring.Reference[id] * F(id);
                    var t = Make(id, BenchCategory.Disk, $"{d.Label} {de}", $"{d.Label} {en}", v, "MB/s", true, null);
                    t.Metrics.Add(Metric.Of("iops", "IOPS", "IOPS", v * 1e6 / d.Block, ""));
                    run.Tests.Add(t);
                }
            }
            run.Tests.Add(Make("gpu.flops", BenchCategory.Gpu, "Rechenleistung FP32", "Compute FP32", Scoring.Reference["gpu.flops"] * F("gpu.flops"), "TFLOPS", true, null));
            run.Tests.Add(Make("gpu.bandwidth", BenchCategory.Gpu, "Grafikspeicher", "Video memory", Scoring.Reference["gpu.bandwidth"] * F("gpu.bandwidth"), "GB/s", true, null));
            return run;
        }
    }

    // ------------------------------------------------------------------ Online-Liste (Vorführung und Bildschirmfotos)

    /// <summary>Beispiel-Systeme der Online-Liste: Faktoren gegen den Referenz-PC für einen Kern, alle Kerne, Speicher, Laufwerk, Grafik.</summary>
    private static readonly (string User, string Cpu, string Gpu, string Ram, string Board, double C1, double Cn, double Mem, double Disk, double G, int Threads)[] OnlinePcs =
    [
        ("nachtfalke", "AMD Ryzen 9 9950X3D 16-Core Processor", "NVIDIA GeForce RTX 5090", "64 GB DDR5-6000 · 2 Module", "X870E", 1.56, 2.6, 1.85, 3.2, 2.95, 32),
        ("pixelschmied", "Intel(R) Core(TM) Ultra 9 285K", "NVIDIA GeForce RTX 5080", "48 GB DDR5-8000 · 2 Module", "Z890", 1.58, 2.4, 2.05, 2.7, 1.95, 24),
        ("kuehlkopf", "AMD Ryzen 7 9800X3D 8-Core Processor", "NVIDIA GeForce RTX 4090", "32 GB DDR5-6000 · 2 Module", "X870", 1.45, 1.42, 1.62, 2.4, 2.35, 16),
        ("fjordbyte", "AMD Ryzen 7 7800X3D 8-Core Processor", "AMD Radeon RX 7900 XTX", "32 GB DDR5-6400 · 2 Module", "B650", 1.29, 1.27, 1.58, 2.2, 1.62, 16),
        ("blaulicht", "AMD Ryzen 7 7800X3D 8-Core Processor", "NVIDIA GeForce RTX 4070 SUPER", "32 GB DDR5-6000 · 2 Module", "B650", 1.28, 1.25, 1.49, 1.9, 1.05, 16),
        ("taktgeber", "13th Gen Intel(R) Core(TM) i9-13900K", "NVIDIA GeForce RTX 4080 SUPER", "32 GB DDR5-7200 · 2 Module", "Z790", 1.49, 2.15, 1.78, 2.5, 1.47, 32),
        ("moosbuckel", "AMD Ryzen 5 7600X 6-Core Processor", "NVIDIA GeForce RTX 4080 SUPER", "32 GB DDR5-6000 · 2 Module", "B650", 1.31, 0.98, 1.47, 1.8, 1.44, 12),
        ("drehzahl", "13th Gen Intel(R) Core(TM) i5-13600K", "NVIDIA GeForce RTX 4070", "32 GB DDR5-5600 · 2 Module", "Z790", 1.36, 1.32, 1.38, 1.7, 0.92, 20),
        ("feldlerche", "AMD Ryzen 7 5800X3D 8-Core Processor", "NVIDIA GeForce RTX 3080", "32 GB DDR4-3600 · 2 Module", "X570", 1.05, 1.02, 1.12, 1.4, 0.98, 16),
        ("eisbach", "AMD Ryzen 5 5600 6-Core Processor", "NVIDIA GeForce RTX 3060", "16 GB DDR4-3200 · 2 Module", "B550", 0.98, 0.76, 1.0, 1.0, 0.52, 12),
        ("lochkarte", "Intel(R) Core(TM) i3-12100F", "AMD Radeon RX 6600", "16 GB DDR4-3200 · 2 Module", "B660", 1.08, 0.55, 0.98, 0.85, 0.48, 8),
    ];

    private static BenchRun OnlinePcRun(int i)
    {
        var p = OnlinePcs[i];
        double Factor(string id) => id.StartsWith("cpu.") ? (id.EndsWith(".1") ? p.C1 : p.Cn) : id.StartsWith("mem.") ? p.Mem : id.StartsWith("disk.") ? p.Disk : p.G;
        var setup = new List<SetupGroup>
        {
            new() { Key = "cpu", De = "Prozessor", En = "Processor", Headline = p.Cpu, Rows = [new SetupRow { De = "Kerne / Threads", En = "Cores / threads", Value = $"{p.Threads / 2} / {p.Threads}" }] },
            new() { Key = "ram", De = "Arbeitsspeicher", En = "Memory", Headline = p.Ram, Rows = [] },
            new() { Key = "gpu", De = "Grafik", En = "Graphics", Headline = p.Gpu, Rows = [] },
            new() { Key = "board", De = "Mainboard und Firmware", En = "Motherboard and firmware", Headline = p.Board, Rows = [] },
        };
        var run = Run(DateTime.Today.AddDays(-1 - i * 2).AddHours(19 + i % 4), Factor, 100 + i, p.Cpu, p.Gpu, p.Ram, "Windows 11 Pro 25H2", setup);
        run.Id = new Guid($"00000000-0000-4000-8000-{i + 1:D12}");
        run.Imported = true;
        return run;
    }

    private static OnlineEntry Entry(BenchRun run, string user, int issue, string board) => new()
    {
        Id = run.Id.ToString("D"), When = run.When.ToString("s"), Kind = run.Kind, TestVersion = run.TestVersion, App = run.AppVersion,
        Cpu = run.Cpu, Gpu = run.Gpu, Ram = run.Ram, Os = run.Os, Board = board, Total = Math.Round(run.Total, 1),
        Cat = run.Categories.ToDictionary(c => c.ToString(), c => Math.Round(run.CategoryScore(c), 1)),
        User = user, Issue = issue, Added = run.When.AddMinutes(3).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"),
    };

    /// <summary>Online-Liste der Vorführung; der neueste eigene Lauf steht mit drin (als geteilt).</summary>
    public static OnlineIndex Online(BenchRun? own)
    {
        var list = new List<OnlineEntry>();
        for (int i = 0; i < OnlinePcs.Length; i++) list.Add(Entry(OnlinePcRun(i), OnlinePcs[i].User, 40 + i, OnlinePcs[i].Board));
        if (own != null) list.Add(Entry(own, "gimbo-fan", 52, "X670E"));
        return new OnlineIndex { Version = 1, Updated = DateTime.UtcNow.AddMinutes(-7).ToString("yyyy-MM-ddTHH:mm:ssZ"), Results = list };
    }

    /// <summary>Ein Ergebnis der Vorführungs-Liste vollständig (zum Vergleichen).</summary>
    public static BenchRun? OnlineRun(string id)
    {
        for (int i = 0; i < OnlinePcs.Length; i++)
            if (string.Equals(id, $"00000000-0000-4000-8000-{i + 1:D12}", StringComparison.OrdinalIgnoreCase)) return OnlinePcRun(i);
        return null;
    }

    private static TestResult Make(string id, BenchCategory c, string de, string en, double v, string unit, bool hib, string? extra)
    {
        var t = new TestResult { Id = id, Category = c, De = de, En = en, Seconds = 10 };
        t.Metrics.Add(Metric.Of("value", de, en, v, unit, hib));
        t.Score = Scoring.Points(id, v, hib);
        return t;
    }

    /// <summary>Beispiel einer Weltenreise auf dem Demo-PC (RTX 4080 SUPER, 1440p, Ultra, Raytracing an): Bildzeiten je Welt mit Einbrüchen und einzelnen Rucklern an festen Stellen.</summary>
    public static ViewModels.TourResult Tour(IEnumerable<ViewModels.WorldCard> chapters)
    {
        // je Welt: Referenz-FPS, Grund-FPS, Szenen, Einbrüche (Mitte s, Breite s, Anteil), Ruckler (s, ms)
        var plan = new Dictionary<string, (double Ref, double Fps, (double, string, string)[] Scenes, (double, double, double)[] Dips, (double, double)[] Hitches)>
        {
            ["wildnis"] = (55, 82, [(0, "Waldrand", "Forest edge"), (14, "Flusslauf", "River"), (32, "Wasserfall", "Waterfall"), (46, "Gewitter", "Thunderstorm")],
                [(24, 5, 0.12), (42, 3.5, 0.40), (53, 4, 0.22)], [(13.4, 44), (52.8, 41)]),
            ["giesserei"] = (66, 100, [(0, "Werkstor", "Gate"), (15, "Schmelzofen", "Furnace"), (30, "Funkenregen", "Spark shower"), (45, "Roboterstraße", "Robot line")],
                [(21, 4, 0.18), (36, 4, 0.30)], [(31.2, 33)]),
            ["neon"] = (66, 93, [(0, "Hochbahn", "Skytrain"), (16, "Marktgasse", "Market alley"), (33, "Kreuzung im Regen", "Rainy crossing"), (48, "Dachterrasse", "Rooftop")],
                [(37, 5, 0.34), (50, 3, 0.15)], [(16.3, 38), (36.6, 47), (49.1, 29)]),
            ["pfad"] = (24, 43, [(0, "Atelier", "Studio"), (20, "Glasvitrine", "Glass cabinet"), (40, "Spiegelsaal", "Hall of mirrors")],
                [(27, 5, 0.18), (47, 6, 0.30)], [(40.2, 68)]),
        };
        var inputs = new List<ViewModels.TourInput>();
        int seed = 7;
        foreach (var c in chapters)
        {
            var p = plan[c.Info.Id];
            var rnd = new Random(seed++);
            var ms = new List<double>();
            double t = 0;
            var hitches = p.Hitches.ToList();
            while (t < 60)
            {
                double f = p.Fps * (1 + 0.05 * Math.Sin(t * 0.7) + 0.03 * Math.Sin(t * 2.3));
                foreach (var (mid, w, depth) in p.Dips)
                    f *= 1 - depth * Math.Exp(-Math.Pow((t - mid) / (w / 2), 2));
                double frame = 1000 / f * (1 + (rnd.NextDouble() - 0.5) * 0.14);
                if (rnd.NextDouble() < 0.004) frame *= 1.6;
                var h = hitches.FindIndex(x => x.Item1 <= t);
                if (h >= 0)
                {
                    frame = hitches[h].Item2;
                    hitches.RemoveAt(h);
                }
                ms.Add(frame);
                t += frame / 1000;
            }
            inputs.Add(new ViewModels.TourInput(c, p.Ref, [.. ms], [.. p.Scenes.Select(x => (x.Item1, L.T(x.Item2, x.Item3)))]));
        }
        return ViewModels.TourMath.Build(inputs, L.T("2560 × 1440 · Ultra · Raytracing an · DLSS Qualität", "2560 × 1440 · Ultra · ray tracing on · DLSS Quality"), new DateTime(2026, 12, 8, 20, 14, 0), true);
    }
}
