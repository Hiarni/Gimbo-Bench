using System.Buffers;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench.Disk;

/// <summary>Eine Disziplin des Datenträgertests: Blockgröße, Warteschlangentiefe, Lesen oder Schreiben, zufällig oder am Stück.</summary>
public sealed record DiskTest(string Id, int Block, int Queue, bool Random, bool Write)
{
    public string Label => (Random ? "RND" : "SEQ") + (Block >= 1 << 20 ? $"{Block >> 20}M" : $"{Block >> 10}K") + $" Q{Queue}";
}

/// <summary>
/// Datenträger: Lesen und Schreiben am Stück (1 MiB) und zufällig (4 KiB), mit 1 bzw. vielen gleichzeitigen Aufträgen.
/// Am Windows-Cache vorbei (ohne Pufferung), mit nicht komprimierbaren Daten, damit die echte
/// Geschwindigkeit des Laufwerks herauskommt. Die Testdatei wird danach gelöscht.
/// </summary>
public sealed class DiskBench
{
    public static readonly DiskTest[] Tests =
    [
        new("disk.seq.q8", 1 << 20, 8, false, false),
        new("disk.seq.q1", 1 << 20, 1, false, false),
        new("disk.rnd.q32", 4096, 32, true, false),
        new("disk.rnd.q1", 4096, 1, true, false),
    ];

    public required string Drive { get; init; }
    public int SizeMb { get; init; } = 1024;
    public int Seconds { get; init; } = 5;
    public bool Write { get; init; } = true;

    public static string TestFolder(string drive)
    {
        var root = Path.GetPathRoot(drive) ?? drive;
        var sys = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        if (!Same(root, sys)) return Path.Combine(root, "Gimbo Bench Test");
        // Stammverzeichnis des Windows-Laufwerks braucht Adminrechte; TEMP kann woanders liegen (RAM-Disk), darum ein Ordner, der wirklich dort liegt
        foreach (var baseDir in new[] { Path.GetTempPath(), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) })
            if (baseDir.Length > 0 && Same(Path.GetPathRoot(baseDir) ?? "", root))
                return Path.Combine(baseDir, "Gimbo Bench");
        throw new InvalidOperationException(L.T($"Kein beschreibbarer Ordner auf {root} gefunden.", $"No writable folder found on {root}."));
    }

    private static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Testdateien früherer Läufe löschen: nach Bluescreen oder Stromausfall greift DeleteOnClose nicht, sonst blieben bis zu 16 GB liegen.</summary>
    public static void RemoveLeftovers(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir, "gimbo-bench-*.tmp"))
                try { File.Delete(f); } catch { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Beim Start: Testdateien eines Absturzes auf allen Laufwerken löschen, nicht erst, wenn genau dieses Laufwerk wieder getestet wird.</summary>
    public static void RemoveAllLeftovers()
    {
        foreach (var d in Drives())
        {
            try
            {
                var dir = TestFolder(d.Name);
                RemoveLeftovers(dir);
                RemoveIfEmpty(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                // nur Aufräumen
            }
        }
    }

    /// <summary>Testordner entfernen, wenn er leer ist (nach Abbruch, Fehler oder Ende).</summary>
    public static void RemoveIfEmpty(string dir)
    {
        try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { }
    }

    /// <summary>Prüft Platz und Dateisystem, bevor eine Testdatei angelegt wird.</summary>
    public static void CheckRoom(string drive, string dir, long size, long reserve)
    {
        var info = new DriveInfo(Path.GetPathRoot(dir)!);
        if (info.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase) && size >= 4L << 30)
            throw new InvalidOperationException(L.T($"{drive} ist mit FAT32 formatiert: Dateien ab 4 GB sind dort nicht möglich. Bitte eine kleinere Testgröße wählen.",
                                                    $"{drive} is formatted as FAT32, which cannot hold files of 4 GB or more. Please choose a smaller test size."));
        if (info.AvailableFreeSpace < size + reserve)
            throw new InvalidOperationException(L.T($"Zu wenig freier Platz auf {drive} (gebraucht: {Fmt.Bytes(size + reserve)}).",
                                                    $"Not enough free space on {drive} (needed: {Fmt.Bytes(size + reserve)})."));
    }

    public List<TestResult> Run(BenchContext ctx)
    {
        var results = new List<TestResult>();
        var dir = TestFolder(Drive);
        RemoveLeftovers(dir);
        long size = (long)SizeMb * 1024 * 1024;
        CheckRoom(Drive, dir, size, 512L * 1024 * 1024);
        var file = Path.Combine(dir, $"gimbo-bench-{Guid.NewGuid():N}.tmp");
        const FileOptions NoBuffering = (FileOptions)0x20000000;
        try
        {
            Directory.CreateDirectory(dir);
            const FileShare share = FileShare.ReadWrite | FileShare.Delete;
            using var handle = File.OpenHandle(file, FileMode.CreateNew, FileAccess.ReadWrite, share,
                FileOptions.Asynchronous | NoBuffering | FileOptions.DeleteOnClose, size);
            // Für Einzelzugriffe (Q1) ein zweiter, synchroner Zugriff: ohne den Umweg über asynchrone Aufträge
            using var sync = File.OpenHandle(file, FileMode.Open, FileAccess.ReadWrite, share, NoBuffering);
            using var data = new AlignedBuffer(64 << 20);
            System.Random.Shared.NextBytes(data.Span);

            // Testdatei mit Zufallsdaten füllen (sonst lesen manche SSDs leere Bereiche nur aus der Tabelle)
            ctx.Status(L.T("Testdatei anlegen …", "Creating test file …"));
            long pos = 0;
            while (pos < size)
            {
                ctx.Token.ThrowIfCancellationRequested();
                int n = (int)Math.Min(data.Length, size - pos);
                RandomAccess.Write(handle, data.Memory[..n].Span, pos);
                pos += n;
                ctx.Progress(0.1 * pos / size);
            }

            var list = Tests.SelectMany(t => Write ? new[] { t, t with { Write = true } } : new[] { t }).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                ctx.Token.ThrowIfCancellationRequested();
                var t = list[i];
                var id = t.Id + (t.Write ? ".write" : ".read");
                ctx.Status(t.Label + " · " + (t.Write ? L.T("Schreiben", "Write") : L.T("Lesen", "Read")));
                var sw = Stopwatch.StartNew();
                var r = new TestResult
                {
                    Id = id,
                    Category = BenchCategory.Disk,
                    De = t.Label + (t.Write ? " Schreiben" : " Lesen"),
                    En = t.Label + (t.Write ? " write" : " read"),
                };
                // ein Fehler in einem Test kostet nur diesen, nicht die schon gemessenen
                try
                {
                    var (bytesPerSec, iops, latencyUs) = RunOne(t.Queue == 1 ? sync : handle, size, data, t, ctx, 0.1 + 0.9 * i / list.Count, 0.1 + 0.9 * (i + 1) / list.Count);
                    double mb = bytesPerSec / 1e6;
                    r.Score = Scoring.Points(id, mb);
                    r.Metrics.Add(Metric.Of("rate", "Durchsatz", "Throughput", mb, "MB/s"));
                    r.Metrics.Add(Metric.Of("iops", "IOPS", "IOPS", iops, ""));
                    r.Metrics.Add(Metric.Of("latency", "Mittlere Latenz", "Average latency", latencyUs, "µs", higherIsBetter: false));
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { r.Error = ex.Message; }
                r.Seconds = sw.Elapsed.TotalSeconds;
                results.Add(r);
                ctx.Result(r);
                // kurze Pause, damit der Schreib-Cache der SSD zwischen den Tests etwas abbauen kann
                if (t.Write) Thread.Sleep(600);
            }
        }
        finally
        {
            try { File.Delete(file); } catch { }
            RemoveIfEmpty(dir);
        }
        return results;
    }

    private (double BytesPerSec, double Iops, double LatencyUs) RunOne(SafeFileHandle h, long size, AlignedBuffer data, DiskTest t, BenchContext ctx, double from, double to)
    {
        long blocks = size / t.Block;
        long done = 0, ops = 0;
        double latSum = 0;
        var stop = new CancellationTokenSource();
        var measuring = false;
        var lanes = new Task[t.Queue];
        long seqNext = 0;
        if (t.Queue == 1) return RunSync(h, size, data, t, ctx, from, to);
        for (int q = 0; q < t.Queue; q++)
        {
            var mem = data.Memory.Slice((q * t.Block) % (data.Length - t.Block), t.Block);
            uint seed = (uint)(q * 7919 + 17);
            lanes[q] = Task.Run(async () =>
            {
                var tick = Stopwatch.StartNew();
                while (!stop.IsCancellationRequested)
                {
                    long block;
                    if (t.Random)
                    {
                        seed ^= seed << 13;
                        seed ^= seed >> 17;
                        seed ^= seed << 5;
                        block = (long)(seed % (ulong)blocks);
                    }
                    else
                    {
                        block = Interlocked.Increment(ref seqNext) % blocks;
                    }
                    var start = tick.Elapsed;
                    if (t.Write) await RandomAccess.WriteAsync(h, mem, block * t.Block).ConfigureAwait(false);
                    else await RandomAccess.ReadAsync(h, mem, block * t.Block).ConfigureAwait(false);
                    if (Volatile.Read(ref measuring))
                    {
                        Interlocked.Add(ref done, t.Block);
                        Interlocked.Increment(ref ops);
                        var us = (tick.Elapsed - start).TotalMicroseconds;
                        lock (lanes) latSum += us;
                    }
                }
            });
        }
        var warm = TimeSpan.FromSeconds(0.8);
        var measure = TimeSpan.FromSeconds(Seconds);
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < warm && !ctx.Token.IsCancellationRequested) Thread.Sleep(20);
        Volatile.Write(ref measuring, true);
        var m = Stopwatch.StartNew();
        long lastDone = 0;
        var lastT = TimeSpan.Zero;
        while (m.Elapsed < measure && !ctx.Token.IsCancellationRequested && !lanes.Any(l => l.IsFaulted))
        {
            Thread.Sleep(100);
            ctx.Progress(from + (to - from) * m.Elapsed.TotalSeconds / measure.TotalSeconds);
            var d = Interlocked.Read(ref done);
            ctx.Live("disk.rate", (d - lastDone) / 1e6 / (m.Elapsed - lastT).TotalSeconds);
            lastDone = d;
            lastT = m.Elapsed;
        }
        Volatile.Write(ref measuring, false);
        var seconds = m.Elapsed.TotalSeconds;
        stop.Cancel();
        try { Task.WaitAll(lanes); }
        catch (AggregateException ex) { throw ex.InnerExceptions[0]; }
        ctx.Token.ThrowIfCancellationRequested();
        return (done / seconds, ops / seconds, ops > 0 ? latSum / ops : 0);
    }

    private (double, double, double) RunSync(SafeFileHandle h, long size, AlignedBuffer data, DiskTest t, BenchContext ctx, double from, double to)
    {
        long blocks = size / t.Block;
        var mem = data.Memory[..t.Block];
        uint seed = 12345;
        long block = 0, done = 0, ops = 0;
        var warm = TimeSpan.FromSeconds(0.8);
        var measure = TimeSpan.FromSeconds(Seconds);
        var sw = Stopwatch.StartNew();
        bool measuring = false;
        var m = new Stopwatch();
        long lastDone = 0;
        var lastT = TimeSpan.Zero;
        var nextTick = TimeSpan.FromMilliseconds(100);
        while (!ctx.Token.IsCancellationRequested)
        {
            if (!measuring && sw.Elapsed >= warm)
            {
                measuring = true;
                m.Start();
            }
            if (measuring && m.Elapsed >= measure) break;
            if (t.Random)
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                block = (long)(seed % (ulong)blocks);
            }
            else
            {
                block = (block + 1) % blocks;
            }
            if (t.Write) RandomAccess.Write(h, mem.Span, block * t.Block);
            else RandomAccess.Read(h, mem.Span, block * t.Block);
            if (measuring)
            {
                done += t.Block;
                ops++;
                if (m.Elapsed >= nextTick)
                {
                    ctx.Progress(from + (to - from) * m.Elapsed.TotalSeconds / measure.TotalSeconds);
                    ctx.Live("disk.rate", (done - lastDone) / 1e6 / (m.Elapsed - lastT).TotalSeconds);
                    lastDone = done;
                    lastT = m.Elapsed;
                    nextTick = m.Elapsed + TimeSpan.FromMilliseconds(100);
                }
            }
        }
        ctx.Token.ThrowIfCancellationRequested();
        var seconds = m.Elapsed.TotalSeconds;
        return (done / seconds, ops / seconds, ops > 0 ? seconds * 1e6 / ops : 0);
    }

    /// <summary>Laufwerke, die sich testen lassen (fest eingebaut oder Wechselmedien, bereit).</summary>
    public static IEnumerable<DriveInfo> Drives() => DriveInfo.GetDrives()
        .Where(d => (d.DriveType is DriveType.Fixed or DriveType.Removable) && SafeReady(d));

    private static bool SafeReady(DriveInfo d)
    {
        try { return d.IsReady; }
        catch { return false; }
    }
}

/// <summary>An 4 KiB ausgerichteter Speicher (für Zugriffe ohne Windows-Cache Pflicht).</summary>
public sealed unsafe class AlignedBuffer : MemoryManager<byte>
{
    private byte* _p;

    public AlignedBuffer(int length)
    {
        Length = length;
        _p = (byte*)NativeMemory.AlignedAlloc((nuint)length, 4096);
    }

    public int Length { get; }

    public Span<byte> Span => new(_p, Length);

    public override Span<byte> GetSpan() => new(_p, Length);

    public override MemoryHandle Pin(int elementIndex = 0) => new(_p + elementIndex);

    public override void Unpin()
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (_p != null)
        {
            NativeMemory.AlignedFree(_p);
            _p = null;
        }
    }
}
