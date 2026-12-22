using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace GimboBench.Core.Bench.Stress;

/// <summary>Zustand eines Dauertests, von allen Teilen gemeinsam gezählt.</summary>
public sealed class StressState
{
    private long _cpuErrors, _memErrors, _gpuErrors, _vramErrors, _diskErrors;
    private long _cpuRounds, _memRounds, _gpuRounds, _vramRounds, _diskBytes;

    public long CpuErrors => Interlocked.Read(ref _cpuErrors);
    public long MemErrors => Interlocked.Read(ref _memErrors);
    public long GpuErrors => Interlocked.Read(ref _gpuErrors);
    public long VramErrors => Interlocked.Read(ref _vramErrors);
    public long DiskErrors => Interlocked.Read(ref _diskErrors);
    public long CpuRounds => Interlocked.Read(ref _cpuRounds);
    public long MemRounds => Interlocked.Read(ref _memRounds);
    public long GpuRounds => Interlocked.Read(ref _gpuRounds);
    public long VramRounds => Interlocked.Read(ref _vramRounds);

    /// <summary>Geschriebene und wieder geprüfte Bytes auf dem Laufwerk.</summary>
    public long DiskBytes => Interlocked.Read(ref _diskBytes);

    public long Errors => CpuErrors + MemErrors + GpuErrors + VramErrors + DiskErrors;

    /// <summary>Erster Fehler mit Beschreibung (für die Anzeige).</summary>
    public string? FirstError { get; private set; }

    /// <summary>Was der Prozessortest gerade macht (z. B. „Kern 5 von 8“).</summary>
    public string CpuWhere { get; set; } = "";

    /// <summary>„Kern für Kern“: Zahl der Kerne und wie viele davon ihre volle Zeit dran waren.</summary>
    public int CoresTotal { get; set; }
    public int CoresTested => _coresTested.Count;
    private readonly HashSet<int> _coresTested = [];

    /// <summary>Jeder Kern zählt einmal, auch wenn er mehrmals dran war und andere sich nicht binden ließen.</summary>
    public void CoreDone(int core) => _coresTested.Add(core);

    /// <summary>Außer bei „Kern für Kern“ laufen immer alle Kerne.</summary>
    public bool AllCoresTested => CoresTested >= CoresTotal;

    /// <summary>Volllast auf allen Kernen: belastete Threads und alle des PCs (bleibt 0 bei „Kern für Kern“).</summary>
    public int ThreadsUsed { get; set; }
    public int ThreadsTotal { get; set; }

    /// <summary>Der Grafikspeicher-Test lief nicht mit, weil kein Block frei war (Laptop mit sehr kleinem eigenem Grafikspeicher).</summary>
    public bool NoVramFree { get; set; }

    /// <summary>Gewählte Bauteile, von denen noch nichts fertig geprüft ist (z. B. ein sehr langsames Laufwerk): über sie sagt der Test nichts.</summary>
    public string NotChecked(bool cpu, bool mem, bool gpu, bool vram, bool disk) => string.Join(", ", new[]
    {
        cpu && CpuRounds == 0 ? Util.L.T("Prozessor", "processor") : null,
        mem && MemRounds == 0 ? Util.L.T("Arbeitsspeicher", "memory") : null,
        gpu && GpuRounds == 0 ? Util.L.T("Grafik-Rechenkern", "GPU core") : null,
        vram && VramRounds == 0 ? Util.L.T("Grafikspeicher", "video memory") : null,
        disk && DiskBytes == 0 ? Util.L.T("Laufwerk", "drive") : null,
    }.OfType<string>());

    public void CpuRound() => Interlocked.Increment(ref _cpuRounds);
    public void MemRound() => Interlocked.Increment(ref _memRounds);
    public void GpuRound() => Interlocked.Increment(ref _gpuRounds);
    public void VramRound() => Interlocked.Increment(ref _vramRounds);
    public void DiskChecked(long bytes) => Interlocked.Add(ref _diskBytes, bytes);

    private void First(string text)
    {
        lock (this) FirstError ??= text;
    }

    public void CpuError(string text)
    {
        Interlocked.Increment(ref _cpuErrors);
        First(text);
    }

    public void MemError(long count, string text)
    {
        Interlocked.Add(ref _memErrors, count);
        First(text);
    }

    public void GpuError(long count, string text)
    {
        Interlocked.Add(ref _gpuErrors, count);
        First(text);
    }

    public void VramError(long count, string text)
    {
        Interlocked.Add(ref _vramErrors, count);
        First(text);
    }

    public void DiskError(long count, string text)
    {
        Interlocked.Add(ref _diskErrors, count);
        First(text);
    }
}

/// <summary>Art der Prozessorlast im Dauertest.</summary>
public enum CpuStressMode
{
    /// <summary>Vektor-FMA auf allen Threads: höchste Leistungsaufnahme und Hitze.</summary>
    Heat,

    /// <summary>Wechsel aus Fließkomma, Ganzzahl und Kompression: trifft mehr Teile des Kerns und den Cache.</summary>
    Mixed,

    /// <summary>Ein Thread wandert von Kern zu Kern: prüft den höchsten Boost-Takt jedes einzelnen Kerns.</summary>
    SingleCore,
}

/// <summary>
/// Prozessor unter Volllast mit Prüfung: Jeder Thread rechnet dieselbe Kette aus Multiplizieren-Addieren (FMA, AVX)
/// immer wieder und vergleicht mit dem ersten Ergebnis. Ein stabiler Prozessor liefert jedes Mal exakt dasselbe;
/// jede Abweichung ist ein Rechenfehler (zu wenig Spannung, zu hoher Takt, zu heiß).
/// </summary>
public static class CpuStress
{
    public static void Run(int threads, StressState state, CancellationToken ct, CpuStressMode mode = CpuStressMode.Heat)
    {
        if (mode == CpuStressMode.SingleCore)
        {
            RunSingleCore(state, ct);
            return;
        }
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
                ulong intExpected = IntChain((ulong)id + 1);
                var round = 0;
                // einmal je Thread: ein neuer LzWorker legt jedes Mal 1,7 MB an, das zwang alle Threads in häufige Speicherbereinigungen
                Cpu.LzWorker? lz = null;
                try
                {
                    lz = new Cpu.LzWorker(id); // im try: ein Speichermangel hier trifft sonst einen Thread ohne Fehlerbehandlung und beendet die App
                    while (!ct.IsCancellationRequested)
                    {
                        var got = Chain(seed);
                        if (got != expected) state.CpuError(Util.L.T($"Rechenfehler auf Thread {id + 1} (Runde {round})", $"Calculation error on thread {id + 1} (round {round})"));
                        if (mode == CpuStressMode.Mixed && IntChain((ulong)id + 1) != intExpected)
                            state.CpuError(Util.L.T($"Ganzzahl-Rechenfehler auf Thread {id + 1} (Runde {round})", $"Integer calculation error on thread {id + 1} (round {round})"));
                        state.CpuRound();
                        round++;
                        // Ganzzahl-Arbeit (anderer Teil des Kerns, Cache): gemischt oft, bei „Hitze“ nur selten, damit dort die Vektorlast überwiegt
                        if (round % (mode == CpuStressMode.Mixed ? 2 : 256) == 0)
                        {
                            try { lz!.Step(); }
                            catch (InvalidOperationException ex) { state.CpuError(ex.Message); }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // ein Fehler auf einem eigenen Thread würde sonst das ganze Programm beenden
                    state.CpuError(Util.L.T($"Thread {id + 1} abgebrochen: {ex.Message}", $"Thread {id + 1} aborted: {ex.Message}"));
                }
                finally
                {
                    lz?.Dispose();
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

    public const int SecondsPerCore = 20;

    /// <summary>Erster Thread je Kern als Prozessorgruppe und Nummer darin: über 64 Threads teilt Windows in Gruppen, und eine Maske gilt nur in ihrer.</summary>
    internal static List<(ushort Group, int Bit)> SingleCoreTargets(IEnumerable<SystemInfo.CpuDetails.LogicalCpu> topo) =>
        [.. topo.GroupBy(c => c.Core >> 8).OrderBy(g => g.Key).SelectMany(g =>
        {
            int first = g.Min(c => c.Index); // Index zählt über die Gruppen hinweg weiter
            return g.GroupBy(c => c.Core).Select(k => ((ushort)g.Key, k.Min(c => c.Index) - first)).Order();
        })];

    /// <summary>
    /// Ein einzelner Thread, je 20 Sekunden fest auf einem Kern: Nur so erreicht jeder Kern seinen höchsten Einzelkern-Takt,
    /// und gerade dort zeigen sich zu knappe Spannungseinstellungen (Kurvenoptimierung, Untervolten).
    /// </summary>
    private static void RunSingleCore(StressState state, CancellationToken ct)
    {
        // je Kern nur sein erster Thread, so wie Windows die Kerne zählt: Intel mit P- und E-Kernen mischt Kerne mit zwei und mit einem Thread
        var firsts = SingleCoreTargets(SystemInfo.CpuDetails.Topology());
        if (firsts.Count == 0) firsts = [.. Enumerable.Range(0, Math.Min(Environment.ProcessorCount, 64)).Select(i => ((ushort)0, i))];
        int cores = state.CoresTotal = firsts.Count;
        var t = new Thread(() =>
        {
            var seed = new float[Vector<float>.Count * 8];
            var r = new Random(1);
            for (int k = 0; k < seed.Length; k++) seed[k] = 0.5f + r.NextSingle() * 0.25f;
            var expected = Chain(seed);
            ulong intExpected = IntChain(7);
            int core = 0;
            var clock = new Util.AwakeClock();
            GetThreadGroupAffinity(GetCurrentThread(), out var before);
            Thread.BeginThreadAffinity();
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var target = new GroupAffinity { Mask = (nuint)1 << firsts[core].Bit, Group = firsts[core].Group };
                    // 0 = nicht festzuhalten (Process Lasso, feste Kernzuweisung): dann sagt der Test nichts über einzelne Kerne
                    bool bound = SetThreadGroupAffinity(GetCurrentThread(), target, 0);
                    state.CpuWhere = bound
                        ? Util.L.T($"Kern {core + 1} von {cores}", $"core {core + 1} of {cores}")
                        : Util.L.T("nicht an einzelne Kerne zu binden (anderes Programm legt die Kerne fest)", "cannot be bound to single cores (another program sets the cores)");
                    clock.Restart();
                    while (clock.Elapsed.TotalSeconds < SecondsPerCore && !ct.IsCancellationRequested)
                    {
                        if (Chain(seed) != expected) state.CpuError(Util.L.T($"Rechenfehler auf Kern {core + 1} (Einzelkern-Boost)", $"Calculation error on core {core + 1} (single-core boost)"));
                        if (IntChain(7) != intExpected) state.CpuError(Util.L.T($"Ganzzahl-Rechenfehler auf Kern {core + 1} (Einzelkern-Boost)", $"Integer error on core {core + 1} (single-core boost)"));
                        state.CpuRound();
                    }
                    // eine Sekunde Spielraum: die Dauer kann genau mit dem letzten Kern enden
                    if (bound && clock.Elapsed.TotalSeconds >= SecondsPerCore - 1) state.CoreDone(core);
                    core = (core + 1) % cores;
                }
            }
            catch (Exception ex)
            {
                state.CpuError(Util.L.T($"Einzelkern-Test abgebrochen: {ex.Message}", $"Single-core test aborted: {ex.Message}"));
            }
            finally
            {
                SetThreadGroupAffinity(GetCurrentThread(), before, 0);
                Thread.EndThreadAffinity();
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
            Name = "Gimbo Stress CPU single",
        };
        t.Start();
        t.Join();
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentThread();

    [StructLayout(LayoutKind.Sequential)]
    private struct GroupAffinity
    {
        public nuint Mask;
        public ushort Group;
        private readonly ushort _r0, _r1, _r2;
    }

    [DllImport("kernel32.dll")]
    private static extern bool SetThreadGroupAffinity(nint thread, in GroupAffinity affinity, nint previous);

    [DllImport("kernel32.dll")]
    private static extern bool GetThreadGroupAffinity(nint thread, out GroupAffinity affinity);

    /// <summary>Ganzzahl-Kette (Multiplizieren, Verschieben, Rotieren, Teilen): prüft die Ganzzahl-Einheiten.</summary>
    private static ulong IntChain(ulong x)
    {
        ulong a = x * 0x9E3779B97F4A7C15UL + 1, b = x ^ 0xDEADBEEFCAFEBABEUL;
        for (int i = 0; i < 400_000; i++)
        {
            a = BitOperations.RotateLeft(a * 0xff51afd7ed558ccdUL + b, 17);
            b ^= a >> 7;
            b += a / ((b | 1) & 0xFFFF | 1);
        }
        return a ^ b;
    }

    /// <summary>8 unabhängige Vektor-Ketten (füllt die FMA-Einheiten), 200 000 Schritte, Ergebnis als Prüfsumme.</summary>
    private static ulong Chain(float[] seed)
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
        return Digest([a0, a1, a2, a3, a4, a5, a6, a7]);
    }

    /// <summary>Prüfsumme über alle Bits: eine Summe der Kommazahlen rundete Fehler in den untersten Stellen weg.</summary>
    internal static ulong Digest(ReadOnlySpan<Vector<float>> chains)
    {
        ulong h = 0;
        foreach (var x in MemoryMarshal.Cast<Vector<float>, uint>(chains)) h = BitOperations.RotateLeft(h, 7) * 0x9E3779B97F4A7C15UL ^ x;
        return h;
    }
}

/// <summary>
/// Arbeitsspeicher-Test: belegt einen Teil des freien RAMs, schreibt Muster (abhängig von der Adresse, invertiert,
/// wandernde Bits, Zufall) und liest sie zurück. Jede Abweichung ist ein Speicherfehler.
/// </summary>
public static unsafe class MemStress
{
    public static void Run(long bytes, int threads, StressState state, CancellationToken ct)
    {
        const long Chunk = 256L << 20;
        var chunks = new List<nint>();
        try
        {
            long have = 0;
            while (have < bytes && !ct.IsCancellationRequested)
            {
                long n = Math.Min(Chunk, bytes - have);
                nint p;
                // zu wenig Speicher frei: mit dem prüfen, was schon belegt ist
                try { p = (nint)NativeMemory.AlignedAlloc((nuint)n, 4096); }
                catch (OutOfMemoryException) { break; }
                chunks.Add(p);
                have += n;
            }
            if (have == 0 && !ct.IsCancellationRequested)
                throw new InvalidOperationException(Util.L.T("Für den Speichertest ist gerade kein Arbeitsspeicher frei.", "No free memory available for the memory test right now."));
            long chunkLen = Chunk;
            long total = have;
            int pattern = 0;
            while (!ct.IsCancellationRequested)
            {
                ulong key = (ulong)pattern * 0x9E3779B97F4A7C15UL + 0x1234567UL;
                int kind = pattern % 4;
                Parallel.For(0, chunks.Count, new ParallelOptions { MaxDegreeOfParallelism = threads, CancellationToken = ct }, i =>
                {
                    long len = Math.Min(chunkLen, total - i * chunkLen);
                    Fill((ulong*)chunks[i], len / 8, (ulong)i * (ulong)(chunkLen / 8), key, kind);
                });
                long errors = 0;
                // ohne Abbruch: höchstens ein Durchgang, und gefundene Fehler dürfen beim Beenden nicht verloren gehen
                Parallel.For(0, chunks.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
                {
                    long len = Math.Min(chunkLen, total - i * chunkLen);
                    var e = Check((ulong*)chunks[i], len / 8, (ulong)i * (ulong)(chunkLen / 8), key, kind);
                    if (e > 0) Interlocked.Add(ref errors, e);
                });
                if (errors > 0) state.MemError(errors, Util.L.T($"{errors} falsche Werte im Arbeitsspeicher (Muster {kind + 1})", $"{errors} wrong values in memory (pattern {kind + 1})"));
                state.MemRound();
                pattern++;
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

    internal static ulong Mix(ulong x)
    {
        x ^= x >> 33;
        x *= 0xff51afd7ed558ccdUL;
        x ^= x >> 33;
        x *= 0xc4ceb9fe1a85ec53UL;
        x ^= x >> 33;
        return x;
    }

    internal static void Fill(ulong* p, long n, ulong start, ulong key, int kind)
    {
        for (long i = 0; i < n; i++) p[i] = Value(start + (ulong)i, key, kind);
    }

    internal static long Check(ulong* p, long n, ulong start, ulong key, int kind)
    {
        long e = 0;
        for (long i = 0; i < n; i++)
            if (p[i] != Value(start + (ulong)i, key, kind)) e++;
        return e;
    }
}

/// <summary>
/// Laufwerk-Dauertest: schreibt eine Testdatei mit wechselnden Mustern ohne Windows-Cache, liest sie zurück und vergleicht.
/// Findet Lese- und Schreibfehler, Wackelkontakte und Abbrüche unter Dauerlast (Hitze, gedrosselte SSDs).
/// Schreibt viel: belastet die Lebensdauer einer SSD etwas.
/// </summary>
public static unsafe class DiskStress
{
    private const int Block = 16 << 20;
    private const long Segment = 1L << 30;

    /// <summary>Größe der Testdatei: 10 % des freien Platzes, mindestens 1 GB, höchstens 16 GB.</summary>
    public static long SizeFor(string drive)
    {
        var dir = Disk.DiskBench.TestFolder(drive);
        // Reste eines abgestürzten Laufs (Bluescreen: DeleteOnClose greift nicht) zuerst weg, sonst zählten sie als belegter Platz
        Disk.DiskBench.RemoveLeftovers(dir);
        var info = new DriveInfo(Path.GetPathRoot(dir)!);
        long max = info.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase) ? (4L << 30) - Block : 16L << 30;
        long size = Math.Clamp(info.AvailableFreeSpace / 10, 1L << 30, max);
        Disk.DiskBench.CheckRoom(drive, dir, size, 2L << 30);
        return size / Block * Block;
    }

    /// <param name="size">aus <see cref="SizeFor"/>, schon vor dem Start geprüft</param>
    public static void Run(string drive, long size, StressState state, CancellationToken ct)
    {
        var dir = Disk.DiskBench.TestFolder(drive);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"gimbo-bench-stress-{Guid.NewGuid():N}.tmp");
        try
        {
            RunOn(file, size, state, ct);
        }
        finally
        {
            Disk.DiskBench.RemoveIfEmpty(dir);
        }
    }

    private static void RunOn(string file, long size, StressState state, CancellationToken ct)
    {
        const FileOptions NoBuffering = (FileOptions)0x20000000;
        using var handle = File.OpenHandle(file, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            NoBuffering | FileOptions.WriteThrough | FileOptions.DeleteOnClose, size);
        using var buf = new Disk.AlignedBuffer(Block);
        using var check = new Disk.AlignedBuffer(Block);
        ulong pass = 0;
        while (!ct.IsCancellationRequested)
        {
            ulong key = (pass + 1) * 0x9E3779B97F4A7C15UL;
            int kind = (int)(pass % 3);
            // abschnittsweise (1 GB): schreiben, dann zurücklesen; so gibt es schon nach Sekunden geprüfte Daten
            for (long seg = 0; seg < size && !ct.IsCancellationRequested; seg += Segment)
            {
                long end = Math.Min(size, seg + Segment);
                for (long pos = seg; pos < end && !ct.IsCancellationRequested; pos += Block)
                {
                    Fill(buf.Span, pos, key, kind);
                    if (!Io(() => RandomAccess.Write(handle, buf.Span, pos), pos, pass, state)) return;
                }
                for (long pos = seg; pos < end && !ct.IsCancellationRequested; pos += Block)
                {
                    int n = 0;
                    if (!Io(() => n = RandomAccess.Read(handle, check.Span, pos), pos, pass, state)) return;
                    Fill(buf.Span, pos, key, kind);
                    long wrong = n < Block ? Block / 8 : Compare(buf.Span, check.Span);
                    if (wrong > 0)
                        state.DiskError(wrong, Util.L.T($"{wrong} falsche Werte beim Zurücklesen ab {Util.Fmt.Bytes(pos)} (Durchgang {pass + 1})",
                                                        $"{wrong} wrong values when reading back at {Util.Fmt.Bytes(pos)} (pass {pass + 1})"));
                    state.DiskChecked(Block);
                }
            }
            pass++;
        }
    }

    /// <summary>
    /// Ein Lese- oder Schreibfehler (defekter Block, Wackelkontakt) ist genau, was der Test finden soll: als Laufwerksfehler zählen und
    /// den Laufwerksteil beenden, statt den ganzen Test mit einer Windows-Meldung abzubrechen.
    /// </summary>
    internal static bool Io(Action io, long pos, ulong pass, StressState state)
    {
        try
        {
            io();
            return true;
        }
        catch (IOException ex)
        {
            state.DiskError(1, Util.L.T($"Laufwerk meldet einen Fehler bei {Util.Fmt.Bytes(pos)} (Durchgang {pass + 1}): {ex.Message}",
                                        $"Drive reports an error at {Util.Fmt.Bytes(pos)} (pass {pass + 1}): {ex.Message}"));
            return false;
        }
    }

    internal static void Fill(Span<byte> span, long pos, ulong key, int kind)
    {
        var u = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(span);
        ulong start = (ulong)pos / 8;
        for (int i = 0; i < u.Length; i++)
        {
            ulong x = start + (ulong)i;
            u[i] = kind switch
            {
                0 => MemStress.Mix(x ^ key),     // Zufall (nicht komprimierbar)
                1 => ~(x * 0x9E3779B97F4A7C15UL), // adressabhängig, invertiert
                _ => (x & 1) == 0 ? 0xAAAAAAAAAAAAAAAAUL ^ key : 0x5555555555555555UL ^ key, // Wechselbits
            };
        }
    }

    internal static long Compare(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        if (a.SequenceEqual(b)) return 0;
        var ua = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(a);
        var ub = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ulong>(b);
        long e = 0;
        for (int i = 0; i < ua.Length; i++)
            if (ua[i] != ub[i]) e++;
        return e;
    }
}
