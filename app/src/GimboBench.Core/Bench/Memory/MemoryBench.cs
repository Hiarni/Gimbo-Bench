using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace GimboBench.Core.Bench.Memory;

/// <summary>
/// Arbeitsspeicher: Lesen, Schreiben und Kopieren mit allen Kernen (GB/s), Latenz durch zufälliges Springen (ns)
/// und die Latenz je Datenmenge, an der man L1-, L2-, L3-Cache und RAM als Stufen sieht.
/// </summary>
public sealed unsafe class MemoryBench
{
    /// <summary>Datenmengen der Cache-Kurve (8 KB bis 128 MB); die Live-Anzeige kennt sie so schon vor dem ersten Punkt.</summary>
    public static readonly long[] CurveBytes = [.. new long[] { 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384, 32768, 65536, 131072 }.Select(k => k * 1024)];

    public int SizeMb { get; init; } = 1024;
    public int Threads { get; init; } = Environment.ProcessorCount;
    public int Seconds { get; init; } = 4;

    public List<TestResult> Run(BenchContext ctx)
    {
        var results = new List<TestResult>();
        long size = (long)SizeMb * 1024 * 1024;
        int threads = Math.Max(1, Threads);
        long slice = size / threads / 4096 * 4096;
        byte* a = null, b = null;
        try
        {
            a = (byte*)NativeMemory.AlignedAlloc((nuint)(slice * threads), 4096);
            b = (byte*)NativeMemory.AlignedAlloc((nuint)(slice * threads), 4096);
            ctx.Status(Util.L.T("Speicher vorbereiten …", "Preparing memory …"));
            Parallel.For(0, threads, i =>
            {
                new Span<byte>(a + i * slice, (int)Math.Min(slice, int.MaxValue)).Fill(1);
                new Span<byte>(b + i * slice, (int)Math.Min(slice, int.MaxValue)).Fill(2);
            });

            var warm = TimeSpan.FromSeconds(0.6);
            var measure = TimeSpan.FromSeconds(Seconds);
            string[] kinds = ["read", "write", "copy"];
            for (int k = 0; k < kinds.Length; k++)
            {
                ctx.Token.ThrowIfCancellationRequested();
                var kind = kinds[k];
                ctx.Status(kind switch
                {
                    "read" => Util.L.T("Lesen", "Read"),
                    "write" => Util.L.T("Schreiben", "Write"),
                    _ => Util.L.T("Kopieren", "Copy"),
                });
                var sw = Stopwatch.StartNew();
                double from = k * 0.2, to = from + 0.2;
                var r = new TestResult
                {
                    Id = "mem." + kind,
                    Category = BenchCategory.Memory,
                    De = kind switch { "read" => "Lesen", "write" => "Schreiben", _ => "Kopieren" },
                    En = kind switch { "read" => "Read", "write" => "Write", _ => "Copy" },
                };
                // ein Fehler in einem Test kostet nur diesen, nicht die schon gemessenen
                try
                {
                    double rate = TimedRunner.Run(threads, warm, measure, i => new BandwidthWorker(kind, a + i * slice, b + i * slice, slice), ctx, from, to,
                        v => ctx.Live("mem.rate", v));
                    r.Score = Scoring.Points("mem." + kind, rate);
                    r.Metrics.Add(Metric.Of("rate", "Durchsatz", "Throughput", rate, "GB/s"));
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { r.Error = ex.Message; }
                r.Seconds = sw.Elapsed.TotalSeconds;
                results.Add(r);
                ctx.Result(r);
            }
        }
        finally
        {
            NativeMemory.AlignedFree(a);
            NativeMemory.AlignedFree(b);
        }

        // Latenz im RAM (256 MB, weit über jedem Cache)
        ctx.Status(Util.L.T("Latenz", "Latency"));
        var swl = Stopwatch.StartNew();
        var lat = new TestResult { Id = "mem.latency", Category = BenchCategory.Memory, De = "Latenz", En = "Latency" };
        try
        {
            double ns = ChaseLatency(256L * 1024 * 1024, TimeSpan.FromSeconds(Math.Max(2, Seconds * 0.6)), ctx.Token);
            ctx.Progress(0.75);
            lat.Score = Scoring.Points("mem.latency", ns, higherIsBetter: false);
            lat.Metrics.Add(Metric.Of("latency", "Latenz", "Latency", ns, "ns", higherIsBetter: false));

            ctx.Status(Util.L.T("Cache-Stufen", "Cache levels"));
            lat.Series = [];
            lat.SeriesX = [];
            var sizes = CurveBytes;
            for (int i = 0; i < sizes.Length; i++)
            {
                ctx.Token.ThrowIfCancellationRequested();
                var bytes = sizes[i];
                var v = ChaseLatency(bytes, TimeSpan.FromMilliseconds(220), ctx.Token);
                lat.Series.Add(v);
                lat.SeriesX.Add(bytes);
                ctx.Live("mem.curve", v);
                ctx.Progress(0.75 + 0.25 * (i + 1) / sizes.Length);
            }
            // ChaseLatency hört bei Abbruch still auf; ohne diese Prüfung gälte ein im letzten Punkt abgebrochener Lauf als fertig
            ctx.Token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            lat.Error = ex.Message;
            lat.Series = null;
            lat.SeriesX = null;
        }
        lat.Seconds = swl.Elapsed.TotalSeconds;
        results.Add(lat);
        ctx.Result(lat);
        return results;
    }

    /// <summary>Mittlere Zeit je Zugriff, wenn jeder Zugriff vom vorigen abhängt (zufällige Kette über Cache-Zeilen).</summary>
    public static double ChaseLatency(long bytes, TimeSpan time, CancellationToken ct)
    {
        const int Line = 64;
        long lines = Math.Max(16, bytes / Line);
        nint* mem = (nint*)NativeMemory.AlignedAlloc((nuint)(lines * Line), 4096);
        try
        {
            // Sattolo: eine einzige Runde durch alle Zeilen in zufälliger Reihenfolge
            var order = new int[lines];
            for (int i = 0; i < lines; i++) order[i] = i;
            var rnd = new Random(42);
            for (long i = lines - 1; i > 0; i--)
            {
                long j = rnd.NextInt64(i);
                (order[i], order[j]) = (order[j], order[i]);
            }
            const int stride = Line / 8; // nint je Zeile
            for (long i = 0; i < lines; i++)
            {
                long from = order[i], to = order[(i + 1) % lines];
                mem[from * stride] = (nint)(mem + to * stride);
            }
            nint* p = mem;
            // Aufwärmen: einmal ganz durch (füllt Caches und TLB)
            for (long i = 0; i < Math.Min(lines, 4_000_000); i++) p = (nint*)*p;
            const int Batch = 1 << 16;
            long steps = 0;
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < time && !ct.IsCancellationRequested)
            {
                for (int i = 0; i < Batch; i += 8)
                {
                    p = (nint*)*p; p = (nint*)*p; p = (nint*)*p; p = (nint*)*p;
                    p = (nint*)*p; p = (nint*)*p; p = (nint*)*p; p = (nint*)*p;
                }
                steps += Batch;
            }
            var ns = sw.Elapsed.TotalNanoseconds / Math.Max(1, steps);
            GC.KeepAlive((nint)p);
            return p == null ? 0 : ns;
        }
        finally
        {
            NativeMemory.AlignedFree(mem);
        }
    }

    private sealed class BandwidthWorker(string kind, byte* a, byte* b, long size) : IWorker
    {
        private const long Chunk = 32L * 1024 * 1024;
        private long _pos;
        private long _sink;

        public double Step()
        {
            long n = Math.Min(Chunk, size - _pos);
            byte* pa = a + _pos, pb = b + _pos;
            switch (kind)
            {
                case "read":
                    _sink += Read(pa, n);
                    break;
                case "write":
                    Write(pa, n);
                    break;
                default:
                    Buffer.MemoryCopy(pa, pb, n, n);
                    n *= 2; // gelesen und geschrieben
                    break;
            }
            _pos += Chunk;
            if (_pos >= size) _pos = 0;
            return n / 1e9;
        }

        private static long Read(byte* p, long n)
        {
            if (Vector256.IsHardwareAccelerated)
            {
                Vector256<long> s0 = default, s1 = default, s2 = default, s3 = default;
                for (long i = 0; i + 128 <= n; i += 128)
                {
                    s0 += Vector256.Load((long*)(p + i));
                    s1 += Vector256.Load((long*)(p + i + 32));
                    s2 += Vector256.Load((long*)(p + i + 64));
                    s3 += Vector256.Load((long*)(p + i + 96));
                }
                return Vector256.Sum(s0 + s1 + s2 + s3);
            }
            long s = 0;
            for (long i = 0; i + 8 <= n; i += 8) s += *(long*)(p + i);
            return s;
        }

        private static void Write(byte* p, long n)
        {
            if (Avx.IsSupported)
            {
                // Am Cache vorbei schreiben (wie memset großer Blöcke): misst den echten RAM-Durchsatz
                var v = Vector256.Create(0x5A5A5A5A5A5A5A5AL).AsByte();
                for (long i = 0; i + 128 <= n; i += 128)
                {
                    Avx.StoreAlignedNonTemporal(p + i, v);
                    Avx.StoreAlignedNonTemporal(p + i + 32, v);
                    Avx.StoreAlignedNonTemporal(p + i + 64, v);
                    Avx.StoreAlignedNonTemporal(p + i + 96, v);
                }
                Sse.StoreFence();
                return;
            }
            if (Sse2.IsSupported)
            {
                // ohne AVX ebenfalls am Cache vorbei, sonst misst der Fallback mit Fill etwas anderes (Lesen für den Besitz der Zeile)
                var v = Vector128.Create(0x5A5A5A5A5A5A5A5AL).AsByte();
                for (long i = 0; i + 64 <= n; i += 64)
                {
                    Sse2.StoreAlignedNonTemporal(p + i, v);
                    Sse2.StoreAlignedNonTemporal(p + i + 16, v);
                    Sse2.StoreAlignedNonTemporal(p + i + 32, v);
                    Sse2.StoreAlignedNonTemporal(p + i + 48, v);
                }
                Sse.StoreFence();
                return;
            }
            new Span<byte>(p, (int)n).Fill(0x5A);
        }

        public void Dispose() => GC.KeepAlive(_sink);
    }
}
