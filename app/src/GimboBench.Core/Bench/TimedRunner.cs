using System.Diagnostics;

namespace GimboBench.Core.Bench;

/// <summary>Ein Arbeiter je Thread: <see cref="Step"/> erledigt ein kleines Arbeitspaket (wenige Millisekunden) und gibt die geleistete Menge zurück.</summary>
public interface IWorker : IDisposable
{
    double Step();
}

/// <summary>
/// Lässt Arbeiter auf eigenen Threads laufen: erst Aufwärmen (Turbo, JIT, Caches), dann eine feste Messzeit.
/// Gezählt wird nur, was in der Messzeit fertig wird. Eigene Threads statt Threadpool, damit nichts anderes dazwischen kommt.
/// </summary>
public static class TimedRunner
{
    public static double Run(int threads, TimeSpan warmup, TimeSpan measure, Func<int, IWorker> make, BenchContext ctx,
                             double progressFrom = 0, double progressTo = 1, Action<double>? onRate = null)
    {
        threads = Math.Max(1, threads);
        var workers = new IWorker[threads];
        for (int i = 0; i < threads; i++) workers[i] = make(i);
        var done = new double[threads * 16]; // Abstand je Thread: keine gemeinsame Cache-Zeile
        int phase = 0; // 0 aufwärmen, 1 messen, 2 Ende
        var ready = new CountdownEvent(threads);
        var go = new ManualResetEventSlim(false);
        Exception? error = null;
        var list = new Thread[threads];
        for (int i = 0; i < threads; i++)
        {
            int id = i;
            list[i] = new Thread(() =>
            {
                try
                {
                    var w = workers[id];
                    ready.Signal();
                    go.Wait();
                    while (true)
                    {
                        int p = Volatile.Read(ref phase);
                        if (p == 2) break;
                        var amount = w.Step();
                        if (p == 1 && Volatile.Read(ref phase) == 1) done[id * 16] += amount;
                    }
                }
                catch (Exception ex)
                {
                    error ??= ex;
                    Volatile.Write(ref phase, 2);
                }
            })
            {
                IsBackground = true,
                Priority = ThreadPriority.AboveNormal,
                Name = "Gimbo Bench " + id,
            };
            list[i].Start();
        }
        ready.Wait();
        go.Set();
        var sw = Stopwatch.StartNew();
        double total = warmup.TotalSeconds + measure.TotalSeconds;
        try
        {
            while (sw.Elapsed < warmup && !ctx.Token.IsCancellationRequested && Volatile.Read(ref phase) != 2)
            {
                Thread.Sleep(20);
                ctx.Progress(progressFrom + (progressTo - progressFrom) * sw.Elapsed.TotalSeconds / total);
            }
            if (Volatile.Read(ref phase) != 2) Volatile.Write(ref phase, 1);
            var m = Stopwatch.StartNew();
            double lastAmount = 0;
            var lastT = TimeSpan.Zero;
            while (m.Elapsed < measure && !ctx.Token.IsCancellationRequested && Volatile.Read(ref phase) != 2)
            {
                Thread.Sleep(50);
                ctx.Progress(progressFrom + (progressTo - progressFrom) * (warmup.TotalSeconds + m.Elapsed.TotalSeconds) / total);
                if (onRate != null && m.Elapsed - lastT >= TimeSpan.FromMilliseconds(250))
                {
                    double sum = 0;
                    for (int i = 0; i < threads; i++) sum += Volatile.Read(ref done[i * 16]);
                    var dt = (m.Elapsed - lastT).TotalSeconds;
                    onRate((sum - lastAmount) / dt);
                    lastAmount = sum;
                    lastT = m.Elapsed;
                }
            }
            var seconds = m.Elapsed.TotalSeconds;
            Volatile.Write(ref phase, 2);
            foreach (var t in list) t.Join();
            ctx.Token.ThrowIfCancellationRequested();
            if (error != null) throw new InvalidOperationException(error.Message, error);
            double amountTotal = 0;
            for (int i = 0; i < threads; i++) amountTotal += done[i * 16];
            return amountTotal / seconds;
        }
        finally
        {
            Volatile.Write(ref phase, 2);
            go.Set();
            foreach (var t in list) t.Join();
            foreach (var w in workers) w.Dispose();
            ready.Dispose();
            go.Dispose();
        }
    }
}

/// <summary>Arbeiter aus einer Funktion (für einfache Tests ohne eigenen Zustand zum Aufräumen).</summary>
public sealed class FuncWorker(Func<double> step, Action? dispose = null) : IWorker
{
    public double Step() => step();

    public void Dispose() => dispose?.Invoke();
}
