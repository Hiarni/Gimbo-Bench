using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace GimboBench.Core.Bench.Stress;

/// <summary>Zustand eines Dauertests, von allen Teilen gemeinsam gezählt.</summary>
public sealed class StressState
{
    private long _cpuErrors, _memErrors, _gpuErrors, _cpuRounds, _memRounds, _gpuRounds;

    public long CpuErrors => Interlocked.Read(ref _cpuErrors);
    public long MemErrors => Interlocked.Read(ref _memErrors);
    public long GpuErrors => Interlocked.Read(ref _gpuErrors);
    public long CpuRounds => Interlocked.Read(ref _cpuRounds);
    public long MemRounds => Interlocked.Read(ref _memRounds);
    public long GpuRounds => Interlocked.Read(ref _gpuRounds);
    public long Errors => CpuErrors + MemErrors + GpuErrors;

    /// <summary>Erster Fehler mit Beschreibung (für die Anzeige).</summary>
    public string? FirstError { get; private set; }

    public void CpuRound() => Interlocked.Increment(ref _cpuRounds);
    public void MemRound() => Interlocked.Increment(ref _memRounds);
    public void GpuRound() => Interlocked.Increment(ref _gpuRounds);

    public void CpuError(string text)
    {
        Interlocked.Increment(ref _cpuErrors);
        FirstError ??= text;
    }

    public void MemError(long count, string text)
    {
        Interlocked.Add(ref _memErrors, count);
        FirstError ??= text;
    }

    public void GpuError(long count, string text)
    {
        Interlocked.Add(ref _gpuErrors, count);
        FirstError ??= text;
    }
}

/// <summary>
/// Prozessor unter Volllast mit Prüfung: Jeder Thread rechnet dieselbe Kette aus Multiplizieren-Addieren (FMA, AVX)
/// immer wieder und vergleicht mit dem ersten Ergebnis. Ein stabiler Prozessor liefert jedes Mal exakt dasselbe;
/// jede Abweichung ist ein Rechenfehler (zu wenig Spannung, zu hoher Takt, zu heiß).
/// </summary>
public static class CpuStress
{
    public static void Run(int threads, StressState state, CancellationToken ct)
    {
        var list = new Thread[Math.Max(1, threads)];
        for (int i = 0; i < list.Length; i++)
        {
            int id = i;
            list[i] = new Thread(() =>
            {
                var seed = new float[Vector<float>.Count * 8];
                var r = new Random(id + 1);
                for (int k = 0; k < seed.Length; k++) seed[k] = 0.5f + r.NextSingle() * 0.25f;
                var expected = Chain(seed);
                var round = 0;
                while (!ct.IsCancellationRequested)
                {
                    var got = Chain(seed);
                    if (got != expected) state.CpuError(Util.L.T($"Rechenfehler auf Thread {id + 1} (Runde {round})", $"Calculation error on thread {id + 1} (round {round})"));
                    state.CpuRound();
                    round++;
                    // ab und zu Ganzzahl-Arbeit mit eigener Prüfung dazwischen (anderer Teil des Kerns)
                    if (round % 16 == 0)
                    {
                        using var lz = new Cpu.LzWorker(id + round);
                        try { lz.Step(); }
                        catch (InvalidOperationException ex) { state.CpuError(ex.Message); }
                    }
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
                Name = "Gimbo Stress CPU " + id,
            };
            list[i].Start();
        }
        foreach (var t in list) t.Join();
    }

    /// <summary>8 unabhängige Vektor-Ketten (füllt die FMA-Einheiten), 200 000 Schritte, Ergebnis als Prüfsumme.</summary>
    private static double Chain(float[] seed)
    {
        int w = Vector<float>.Count;
        var a0 = new Vector<float>(seed, 0);
        var a1 = new Vector<float>(seed, w);
        var a2 = new Vector<float>(seed, 2 * w);
        var a3 = new Vector<float>(seed, 3 * w);
        var a4 = new Vector<float>(seed, 4 * w);
        var a5 = new Vector<float>(seed, 5 * w);
        var a6 = new Vector<float>(seed, 6 * w);
        var a7 = new Vector<float>(seed, 7 * w);
        var m = new Vector<float>(0.999991f);
        var c = new Vector<float>(0.000013f);
        for (int i = 0; i < 200_000; i++)
        {
            a0 = Vector.FusedMultiplyAdd(a0, m, c);
            a1 = Vector.FusedMultiplyAdd(a1, m, c);
            a2 = Vector.FusedMultiplyAdd(a2, m, c);
            a3 = Vector.FusedMultiplyAdd(a3, m, c);
            a4 = Vector.FusedMultiplyAdd(a4, m, c);
            a5 = Vector.FusedMultiplyAdd(a5, m, c);
            a6 = Vector.FusedMultiplyAdd(a6, m, c);
            a7 = Vector.FusedMultiplyAdd(a7, m, c);
        }
        var s = a0 + a1 + a2 + a3 + a4 + a5 + a6 + a7;
        double sum = 0;
        for (int i = 0; i < w; i++) sum += s[i] * (i + 1);
        return sum;
    }
}

/// <summary>
/// Arbeitsspeicher-Test: belegt einen Teil des freien RAMs, schreibt Muster (abhängig von der Adresse, invertiert,
/// wandernde Bits, Zufall) und liest sie zurück. Jede Abweichung ist ein Speicherfehler.
/// </summary>
public static unsafe class MemStress
{
    public static void Run(long bytes, int threads, StressState state, Action<double>? progress, CancellationToken ct)
    {
        const long Chunk = 256L << 20;
        var chunks = new List<nint>();
        try
        {
            long have = 0;
            while (have < bytes && !ct.IsCancellationRequested)
            {
                long n = Math.Min(Chunk, bytes - have);
                var p = (nint)NativeMemory.AlignedAlloc((nuint)n, 4096);
                if (p == 0) break;
                chunks.Add(p);
                have += n;
            }
            long chunkLen = Chunk;
            long total = have;
            int pattern = 0;
            while (!ct.IsCancellationRequested)
            {
                ulong key = (ulong)pattern * 0x9E3779B97F4A7C15UL + 0x1234567UL;
                int kind = pattern % 4;
                // schreiben
                Parallel.For(0, chunks.Count, new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = ct }, i =>
                {
                    long len = Math.Min(chunkLen, total - i * chunkLen);
                    Fill((ulong*)chunks[i], len / 8, (ulong)i * (ulong)(chunkLen / 8), key, kind);
                });
                // prüfen
                long errors = 0;
                Parallel.For(0, chunks.Count, new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = ct }, i =>
                {
                    long len = Math.Min(chunkLen, total - i * chunkLen);
                    var e = Check((ulong*)chunks[i], len / 8, (ulong)i * (ulong)(chunkLen / 8), key, kind);
                    if (e > 0) Interlocked.Add(ref errors, e);
                });
                if (errors > 0) state.MemError(errors, Util.L.T($"{errors} falsche Werte im Arbeitsspeicher (Muster {kind + 1})", $"{errors} wrong values in memory (pattern {kind + 1})"));
                state.MemRound();
                pattern++;
                progress?.Invoke(total / 1073741824.0);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            foreach (var p in chunks) NativeMemory.AlignedFree((void*)p);
        }
    }

    private static ulong Value(ulong index, ulong key, int kind) => kind switch
    {
        0 => index * 0x9E3779B97F4A7C15UL ^ key,       // adressabhängig
        1 => ~(index * 0x9E3779B97F4A7C15UL ^ key),    // invertiert
        2 => 1UL << (int)((index + key) & 63),          // wanderndes Bit
        _ => Mix(index ^ key),                          // Zufall
    };

    private static ulong Mix(ulong x)
    {
        x ^= x >> 33;
        x *= 0xff51afd7ed558ccdUL;
        x ^= x >> 33;
        x *= 0xc4ceb9fe1a85ec53UL;
        x ^= x >> 33;
        return x;
    }

    private static void Fill(ulong* p, long n, ulong start, ulong key, int kind)
    {
        for (long i = 0; i < n; i++) p[i] = Value(start + (ulong)i, key, kind);
    }

    private static long Check(ulong* p, long n, ulong start, ulong key, int kind)
    {
        long e = 0;
        for (long i = 0; i < n; i++)
            if (p[i] != Value(start + (ulong)i, key, kind)) e++;
        return e;
    }
}
