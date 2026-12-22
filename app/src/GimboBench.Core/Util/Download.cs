using System.Diagnostics;

namespace GimboBench.Core.Util;

public sealed record DownloadStatus(long Done, long Total)
{
    public double Fraction => Total > 0 ? Math.Min(1, Done / (double)Total) : -1;
}

public static class Download
{
    /// <summary>So lange darf eine Verbindung ohne neue Daten bleiben, bevor sie als hängend gilt.</summary>
    public static TimeSpan IdleTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Eine Datei in einem Stück laden (App-Update, einige MB); bricht die Verbindung ab, bis zu zweimal neu.</summary>
    public static async Task DownloadAsync(HttpClient http, Uri url, string file, Action<DownloadStatus>? onProgress = null, CancellationToken ct = default)
    {
        for (int attempt = 0; ; attempt++)
        {
            var meter = new Meter(onProgress);
            try
            {
                await SingleAsync(http, url, file, meter, ct).ConfigureAwait(false);
                meter.Finish();
                return;
            }
            catch (Exception e) when (e is IOException or HttpRequestException && !ct.IsCancellationRequested && attempt < 2)
            {
                await Task.Delay(1000 * (attempt + 1), ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task SingleAsync(HttpClient http, Uri url, string file, Meter meter, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await SendAsync(http, req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var expected = resp.Content.Headers.ContentLength;
        if (expected is long len) meter.SetTotal(len);
        await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buf = new byte[1 << 20];
        long written = 0;
        int read;
        while ((read = await ReadAsync(src, buf, ct).ConfigureAwait(false)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, read), ct).ConfigureAwait(false);
            written += read;
            meter.Add(read);
        }
        // Bricht die Verbindung ohne Fehler ab, endet der Strom einfach früher: ohne diese Prüfung gälte der Rest als fertig.
        if (expected is long want && written != want)
            throw new IOException(L.T("Der Download ist unvollständig.", "The download is incomplete."));
    }

    /// <summary>Anfrage bis zum Antwortkopf mit Zeitgrenze: ein Server, der die Verbindung annimmt, aber nicht antwortet, hielte sonst ewig fest.</summary>
    internal static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpRequestMessage req, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(IdleTimeout);
        try
        {
            return await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
        {
            // auch die Zeitgrenze beim Verbindungsaufbau: .NET meldet sie als Abbruch, angehalten hat aber niemand
            throw new IOException(L.T("Der Server antwortet nicht. Bitte später noch einmal versuchen.", "The server does not respond. Please try again later."), e);
        }
    }

    internal static async Task<int> ReadAsync(Stream src, Memory<byte> buf, CancellationToken ct)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
        idle.CancelAfter(IdleTimeout);
        try
        {
            return await src.ReadAsync(buf, idle.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new IOException(L.T("Die Verbindung liefert keine Daten mehr.", "The connection stopped delivering data."));
        }
    }

    private sealed class Meter(Action<DownloadStatus>? onProgress)
    {
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private long _total = -1; // unbekannt, bis der Server die Größe nennt
        private long _done;
        private long _lastReport = -1000;

        public void SetTotal(long t) => Interlocked.Exchange(ref _total, t);

        public void Add(long n)
        {
            var done = Interlocked.Add(ref _done, n);
            var now = _sw.ElapsedMilliseconds;
            var last = Interlocked.Read(ref _lastReport);
            if (now - last < 100 || Interlocked.CompareExchange(ref _lastReport, now, last) != last) return;
            onProgress?.Invoke(new DownloadStatus(done, Interlocked.Read(ref _total)));
        }

        public void Finish()
        {
            var done = Interlocked.Read(ref _done);
            onProgress?.Invoke(new DownloadStatus(done, Math.Max(done, Interlocked.Read(ref _total))));
        }
    }
}
