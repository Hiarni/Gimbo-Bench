using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench.Worlds;

/// <summary>
/// Ein ladbares Weltpaket. Die Prüfsumme steht fest in der App (nicht nur als .sha256 neben der ZIP): wer den Webserver übernimmt,
/// kann sonst ZIP und Prüfsumme gemeinsam tauschen, und die Welt ist ein Programm, das gestartet wird.
/// </summary>
public sealed record WorldPackage(string Id, string Name, string Version, string Url, long Size, long Unpacked, string Sha256, string Folder)
{
    public string FileName => $"{Folder}-{Version}.zip";
}

public enum WorldInstallStep { Download, Check, Unpack }

public sealed record WorldInstallStatus(WorldInstallStep Step, long Done, long Total, double BytesPerSecond)
{
    public double Fraction => Total > 0 ? Math.Clamp(Done / (double)Total, 0, 1) : 0;
}

public static class WorldInstaller
{
    /// <summary>Wildwerk 1.0.0: 7,64 GB, gespeichert ohne Kompression, oben der Ordner „Wildwerk“.</summary>
    public static readonly WorldPackage Wildwerk = new("weltenreise", "Wildwerk", "1.0.0",
        "https://www.hiarni.com/Wildwerk-1.0.0.zip", 7_643_751_567, 7_643_740_405,
        "18a93a1516fa689f4024f36a6bf2ab5d9046c41768b1a94f72cc0c1293a5e813", "Wildwerk");

    public static IReadOnlyList<WorldPackage> All { get; } = [Wildwerk];

    /// <summary>Gleichzeitige Verbindungen. Der Webhoster sperrt eine Adresse ab 300 Verbindungen je Minute: wenige Teile, wenige Wiederholungen mit Pause.</summary>
    public const int Parts = 4;

    private const int Retries = 3;

    /// <summary>Pause vor der n-ten Wiederholung (mal n); die Tests setzen sie auf 0.</summary>
    internal static TimeSpan RetryPause = TimeSpan.FromSeconds(5);

    /// <summary>Puffer, der neben ZIP und entpackter Welt frei bleiben muss.</summary>
    private const long Reserve = 512L * 1024 * 1024;

    public static string TempDir => Path.Combine(WorldCatalog.UserRoot, ".download");

    public static string PartFile(WorldPackage p) => Path.Combine(TempDir, p.FileName + ".part");

    private static string StateFile(WorldPackage p) => PartFile(p) + ".json";

    /// <summary>Schon geladene Bytes eines abgebrochenen Downloads (0 = keiner oder unbrauchbar).</summary>
    public static long Resumable(WorldPackage p) => LoadState(p) is { } s ? s.Done : 0;

    /// <summary>Freier Platz, den die Installation noch braucht: Rest der ZIP, die entpackte Welt und ein Puffer.</summary>
    public static long NeededSpace(WorldPackage p) => p.Size - Resumable(p) + p.Unpacked + Reserve;

    public static long FreeSpace()
    {
        var root = Path.GetPathRoot(Path.GetFullPath(WorldCatalog.UserRoot));
        return string.IsNullOrEmpty(root) ? -1 : new DriveInfo(root).AvailableFreeSpace;
    }

    /// <summary>Paket zur installierten Welt, wenn es neuer ist (oder die Welt fehlt); null, wenn sie aktuell ist.</summary>
    public static bool IsNewer(WorldPackage p, WorldInfo? installed) =>
        installed is null || !installed.Installed || Version.TryParse(p.Version, out var a) && Version.TryParse(installed.Version, out var b) && a > b;

    /// <summary>Laden, prüfen und entpacken. Ein Abbruch lässt den geladenen Teil liegen, der nächste Versuch macht dort weiter.</summary>
    public static async Task InstallAsync(HttpClient http, WorldPackage p, IProgress<WorldInstallStatus>? progress, CancellationToken ct)
    {
        Directory.CreateDirectory(TempDir);
        // Reste eines abgebrochenen Entpackens zuerst weg: sie belegen bis zu 7 GB, und die Platzprüfung scheiterte sonst bei jedem Versuch
        ClearLeftovers(p);
        long free = FreeSpace(), need = NeededSpace(p);
        if (free >= 0 && free < need)
            throw new IOException(L.T($"Zu wenig Platz auf dem Laufwerk: {Gb(free)} frei, {Gb(need)} nötig.", $"Not enough disk space: {Gb(free)} free, {Gb(need)} needed."));
        var zip = PartFile(p);
        try
        {
            await DownloadAsync(http, p, zip, progress, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            // Zeitgrenze beim Verbindungsaufbau: .NET meldet sie als Abbruch, der Nutzer hat aber nicht angehalten
            throw new IOException(L.T("Der Server antwortet nicht. Bitte später noch einmal versuchen.", "The server does not respond. Please try again later."), e);
        }
        await InstallZipAsync(p, zip, progress, ct).ConfigureAwait(false);
        Cleanup(p);
    }

    /// <summary>Prüfsumme der ZIP gegen die feste Prüfsumme, dann entpacken und die Welt austauschen. Öffentlich für die Tests.</summary>
    public static async Task InstallZipAsync(WorldPackage p, string zip, IProgress<WorldInstallStatus>? progress, CancellationToken ct)
    {
        var hash = await HashAsync(zip, progress, ct).ConfigureAwait(false);
        if (!string.Equals(hash, p.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            Cleanup(p);
            throw new InvalidDataException(L.T("Die geladene Datei ist beschädigt oder nicht die erwartete (Prüfsumme stimmt nicht). Bitte noch einmal laden.",
                                               "The downloaded file is damaged or not the expected one (checksum mismatch). Please download again."));
        }
        var staging = Path.Combine(TempDir, "entpacken-" + p.Id);
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        await Task.Run(() => Extract(zip, staging, progress, ct), ct).ConfigureAwait(false);

        var unpacked = Path.Combine(staging, p.Folder);
        var desc = Path.Combine(unpacked, "world.json");
        var w = File.Exists(desc) ? JsonSerializer.Deserialize<WorldInfo>(File.ReadAllText(desc), WorldCatalog.Json) : null;
        if (w is null || !string.Equals(w.Id, p.Id, StringComparison.Ordinal) || !WorldCatalog.Valid(w, unpacked) || !File.Exists(Path.Combine(unpacked, w.Exe)))
            throw new InvalidDataException(L.T("Das Paket enthält keine gültige Welt.", "The package does not contain a valid world."));

        var target = Path.Combine(WorldCatalog.UserRoot, p.Folder);
        if (Directory.Exists(target))
        {
            // erst beiseite, dann löschen: scheitert das Löschen (Datei offen), bleibt die neue Welt trotzdem richtig an ihrem Platz
            var old = Path.Combine(TempDir, "alt-" + p.Id + "-" + DateTime.UtcNow.Ticks);
            Directory.Move(target, old);
            TryDelete(old);
        }
        Directory.Move(unpacked, target);
        TryDelete(staging);
    }

    /// <summary>Installierte Welt löschen; nur innerhalb des Benutzerordners (Welten neben der EXE gehören dem Installer).</summary>
    public static void Remove(WorldInfo w)
    {
        if (!IsUserWorld(w)) throw new InvalidOperationException(L.T("Diese Welt liegt nicht im Benutzerordner.", "This world is not in the user folder."));
        Directory.Delete(w.Folder, true);
    }

    public static bool IsUserWorld(WorldInfo w)
    {
        if (w.Folder.Length == 0) return false;
        var root = Path.GetFullPath(WorldCatalog.UserRoot).TrimEnd('\\') + "\\";
        var dir = Path.GetFullPath(w.Folder).TrimEnd('\\');
        return dir.StartsWith(root, StringComparison.OrdinalIgnoreCase) && dir.Length > root.Length;
    }

    /// <summary>Geladenen Teil, Fortschritt und Reste des Entpackens löschen.</summary>
    public static void Cleanup(WorldPackage p)
    {
        TryDeleteFile(PartFile(p));
        TryDeleteFile(StateFile(p));
        ClearLeftovers(p);
    }

    /// <summary>Reste vom Entpacken und alte Welten löschen; der geladene Teil bleibt.</summary>
    internal static void ClearLeftovers(WorldPackage p)
    {
        TryDelete(Path.Combine(TempDir, "entpacken-" + p.Id));
        foreach (var d in Directory.Exists(TempDir) ? Directory.GetDirectories(TempDir, "alt-*") : []) TryDelete(d);
    }

    public static string Gb(long bytes) => (bytes / 1e9).ToString("0.0", L.Culture) + " GB";

    // ---------- Download ----------

    private sealed class State
    {
        public string Url { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public long Size { get; set; }
        public string? ETag { get; set; }
        public List<long[]> Parts { get; set; } = [];
        public long Done => Parts.Sum(x => Interlocked.Read(ref x[1]) - x[0]);
    }

    private static State? LoadState(WorldPackage p)
    {
        try
        {
            if (!File.Exists(StateFile(p)) || !File.Exists(PartFile(p))) return null;
            var s = JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile(p)));
            // ein anderes Paket (neue Version, andere Adresse) oder eine kaputte Datei: von vorn
            if (s is null || s.Url != p.Url || s.Sha256 != p.Sha256 || s.Size != p.Size || new FileInfo(PartFile(p)).Length != p.Size) return null;
            if (s.Parts.Count == 0 || s.Parts.Any(x => x.Length != 3 || x[0] < 0 || x[1] < x[0] || x[1] > x[2] + 1 || x[2] >= p.Size)) return null;
            return s;
        }
        catch
        {
            return null;
        }
    }

    private static void SaveState(WorldPackage p, State s)
    {
        var tmp = StateFile(p) + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(s));
        File.Move(tmp, StateFile(p), true);
    }

    private static async Task DownloadAsync(HttpClient http, WorldPackage p, string file, IProgress<WorldInstallStatus>? progress, CancellationToken ct)
    {
        var url = new Uri(p.Url);
        var state = LoadState(p);
        // schon ganz geladen (beim Prüfen angehalten): ohne Server weiter, die feste Prüfsumme entscheidet
        if (state is not null && state.Done == p.Size) return;
        string? etag;
        using (var probe = new HttpRequestMessage(HttpMethod.Get, url))
        {
            probe.Headers.Range = new RangeHeaderValue(0, 0);
            using var resp = await http.SendAsync(probe, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (resp.StatusCode != HttpStatusCode.PartialContent || resp.Content.Headers.ContentRange?.Length != p.Size)
            {
                resp.EnsureSuccessStatusCode();
                throw new IOException(L.T("Der Server liefert die Datei nicht in der erwarteten Größe.", "The server does not deliver the file in the expected size."));
            }
            etag = resp.Headers.ETag?.Tag;
        }
        if (state is not null && state.ETag != etag) state = null; // Datei auf dem Server ersetzt: Teile passen nicht mehr zusammen
        if (state is null)
        {
            long size = (p.Size + Parts - 1) / Parts;
            state = new State { Url = p.Url, Sha256 = p.Sha256, Size = p.Size, ETag = etag };
            for (int i = 0; i < Parts; i++)
            {
                long from = i * size, to = Math.Min(p.Size, from + size) - 1;
                if (from <= to) state.Parts.Add([from, from, to]);
            }
            using (var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                // ohne sparse füllt NTFS beim ersten Schreiben weit hinten alles davor mit Nullen: die hinteren Teile standen minutenlang still
                DeviceIoControl(f.SafeFileHandle, FsctlSetSparse, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
                f.SetLength(p.Size);
            }
            SaveState(p, state);
        }

        using var handle = File.OpenHandle(file, FileMode.Open, FileAccess.Write, FileShare.None, FileOptions.Asynchronous);
        using var all = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long startDone = state.Done, saved = 0;
        var tasks = state.Parts.Where(x => x[1] <= x[2]).Select(part => Task.Run(async () =>
        {
            try { await PartAsync(http, url, handle, part, all.Token).ConfigureAwait(false); }
            catch { all.Cancel(); throw; }
        })).ToList();
        var whenAll = Task.WhenAll(tasks);
        while (!whenAll.IsCompleted)
        {
            await Task.WhenAny(whenAll, Task.Delay(500, CancellationToken.None)).ConfigureAwait(false);
            long done = state.Done;
            double rate = sw.Elapsed.TotalSeconds > 1 ? (done - startDone) / sw.Elapsed.TotalSeconds : 0;
            progress?.Report(new WorldInstallStatus(WorldInstallStep.Download, done, p.Size, rate));
            if (sw.ElapsedMilliseconds - saved >= 3000)
            {
                saved = sw.ElapsedMilliseconds;
                Persist(p, state, handle);
            }
        }
        Persist(p, state, handle);
        try
        {
            await whenAll.ConfigureAwait(false);
        }
        catch when (!ct.IsCancellationRequested)
        {
            var real = tasks.Where(t => t.IsFaulted).SelectMany(t => t.Exception!.InnerExceptions).FirstOrDefault(x => x is not OperationCanceledException);
            if (real is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(real);
            throw;
        }
        if (state.Done != p.Size) throw new IOException(L.T("Der Download ist unvollständig.", "The download is incomplete."));
    }

    private const uint FsctlSetSparse = 0x000900C4;

    // FAT und exFAT kennen kein sparse: dann schlägt der Aufruf fehl und es geht ohne weiter
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, IntPtr inBuf, int inSize, IntPtr outBuf, int outSize, out int returned, IntPtr overlapped);

    /// <summary>
    /// Stand sichern: erst den Stand abschreiben, dann die Daten auf die Platte bringen, dann den Stand speichern.
    /// Umgekehrt liefen die Teile während des Schreibens weiter, und nach einem Absturz stünde mehr im Stand als in der Datei.
    /// </summary>
    private static void Persist(WorldPackage p, State s, Microsoft.Win32.SafeHandles.SafeFileHandle handle)
    {
        try
        {
            var copy = new State { Url = s.Url, Sha256 = s.Sha256, Size = s.Size, ETag = s.ETag, Parts = [.. s.Parts.Select(x => { lock (x) return (long[])x.Clone(); })] };
            RandomAccess.FlushToDisk(handle);
            SaveState(p, copy);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task PartAsync(HttpClient http, Uri url, Microsoft.Win32.SafeHandles.SafeFileHandle handle, long[] part, CancellationToken ct)
    {
        var buf = new byte[1 << 20];
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                long pos = part[1], to = part[2];
                if (pos > to) return;
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Range = new RangeHeaderValue(pos, to);
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if (resp.StatusCode != HttpStatusCode.PartialContent || resp.Content.Headers.ContentRange?.From != pos)
                    throw new IOException(L.T("Der Server liefert keine Teilbereiche.", "The server does not deliver partial ranges."));
                await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                while (pos <= to)
                {
                    int read = await ReadAsync(src, buf.AsMemory(0, (int)Math.Min(buf.Length, to - pos + 1)), ct).ConfigureAwait(false);
                    if (read == 0) throw new IOException(L.T("Verbindung vorzeitig beendet.", "Connection ended early."));
                    await RandomAccess.WriteAsync(handle, buf.AsMemory(0, read), pos, ct).ConfigureAwait(false);
                    pos += read;
                    lock (part) part[1] = pos;
                    if (attempt > 0) attempt = 0; // Daten kommen wieder: Wiederholungen gelten pro Störung
                }
                return;
            }
            // auch die Zeitgrenze beim Verbindungsaufbau (kommt als Abbruch, obwohl niemand abgebrochen hat)
            catch (Exception e) when (e is IOException or HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested && attempt < Retries)
            {
                // Pause vor dem nächsten Versuch, damit Störungen nicht zu einem Verbindungssturm werden
                await Task.Delay(RetryPause * (attempt + 1), ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task<int> ReadAsync(Stream src, Memory<byte> buf, CancellationToken ct)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle.CancelAfter(Download.IdleTimeout);
        try
        {
            return await src.ReadAsync(buf, idle.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new IOException(L.T("Die Verbindung liefert keine Daten mehr.", "The connection stopped delivering data."));
        }
    }

    // ---------- Prüfen und Entpacken ----------

    private static async Task<string> HashAsync(string file, IProgress<WorldInstallStatus>? progress, CancellationToken ct)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buf = new byte[4 << 20];
        long done = 0, total = f.Length;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long last = 0;
        int read;
        while ((read = await f.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            sha.AppendData(buf, 0, read);
            done += read;
            if (sw.ElapsedMilliseconds - last >= 200 || done == total)
            {
                last = sw.ElapsedMilliseconds;
                progress?.Report(new WorldInstallStatus(WorldInstallStep.Check, done, total, sw.Elapsed.TotalSeconds > 0 ? done / sw.Elapsed.TotalSeconds : 0));
            }
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    private static void Extract(string zip, string dir, IProgress<WorldInstallStatus>? progress, CancellationToken ct)
    {
        using var archive = ZipFile.OpenRead(zip);
        var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
        long total = archive.Entries.Sum(e => e.Length), done = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        long last = 0;
        var buf = new byte[4 << 20];
        foreach (var e in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            var path = Path.GetFullPath(Path.Combine(dir, e.FullName));
            // nur innerhalb des Zielordners (ein Eintrag „..\\..\\x.exe“ schriebe sonst irgendwohin)
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(L.T("Das Paket enthält einen ungültigen Pfad.", "The package contains an invalid path."));
            if (e.FullName.EndsWith('/') || e.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(path);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var src = e.Open())
            using (var dst = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.SequentialScan))
            {
                dst.SetLength(e.Length);
                int read;
                while ((read = src.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    dst.Write(buf, 0, read);
                    done += read;
                    if (sw.ElapsedMilliseconds - last >= 200)
                    {
                        last = sw.ElapsedMilliseconds;
                        progress?.Report(new WorldInstallStatus(WorldInstallStep.Unpack, done, total, sw.Elapsed.TotalSeconds > 0 ? done / sw.Elapsed.TotalSeconds : 0));
                    }
                }
            }
        }
        progress?.Report(new WorldInstallStatus(WorldInstallStep.Unpack, total, total, 0));
    }

    private static void TryDelete(string dir)
    {
        try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static void TryDeleteFile(string file)
    {
        try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
