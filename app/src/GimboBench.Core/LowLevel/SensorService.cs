using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using GimboBench.Core.Util;
using Microsoft.Win32.SafeHandles;

namespace GimboBench.Core.LowLevel;

/// <summary>Was der Sensor-Helfer je Sekunde meldet (kurze Namen, eine JSON-Zeile).</summary>
public sealed class SensorMessage
{
    public double? T { get; set; }
    public double? P { get; set; }
    public double? V { get; set; }
    public double? S { get; set; }
    public double[]? C { get; set; }

    /// <summary>Nummern der CCDs zu <see cref="C"/>; fehlt bei älteren Helfern, dann der Reihe nach.</summary>
    public int[]? I { get; set; }

    public static SensorMessage From(CpuReading r) => new()
    {
        T = N(r.Temp), P = N(r.Power), V = N(r.Vcore), S = N(r.Vsoc),
        C = r.Ccds.Length > 0 ? r.Ccds.Select(c => c.Temp).ToArray() : null,
        I = r.Ccds.Length > 0 ? r.Ccds.Select(c => c.Index).ToArray() : null,
    };

    public CpuReading ToReading() => new(T ?? double.NaN, P ?? double.NaN, V ?? double.NaN, S ?? double.NaN,
        (C ?? []).Select((t, i) => (I is { } idx && i < idx.Length ? idx[i] : i, t)).ToArray());

    private static double? N(double v) => double.IsFinite(v) ? Math.Round(v, 4) : null;
}

/// <summary>
/// Der Sensor-Helfer: läuft mit Adminrechten (gestartet über die Windows-Aufgabe aus <see cref="SensorSetup"/>) und bedient
/// die App über eine Named Pipe, die nur das eigene Benutzerkonto öffnen darf. Befehle, je eine Zeile:
///   watch                → jede Sekunde eine Zeile <see cref="SensorMessage"/>, bis die App trennt
///   lowlevel de|en [dump] → eine Zeile <see cref="LowLevelReport"/>, dann Ende
/// Ohne verbundene App beendet sich der Helfer nach kurzer Zeit von selbst. Nur lesend.
/// </summary>
public static class SensorService
{
    public static string PipeName(string sid) => "GimboBench.Sensors." + sid;

    public static string CurrentSid => WindowsIdentity.GetCurrent().User?.Value ?? "";

    private static readonly TimeSpan IdleExit = TimeSpan.FromSeconds(30);

    /// <summary>Hauptschleife des Helfers. Kehrt zurück, wenn länger keine App verbunden war.</summary>
    public static void Run(string? userSid)
    {
        // die Aufgabe startet mit niedriger Priorität; unter Volllast (Stresstest, App auf „Hoch“) bekäme der Helfer sonst keine Rechenzeit
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.High; } catch { }
        // SID des Kontos, das verbinden darf (aus der Aufgabe; ältere Aufgaben liefen im Konto selbst). Prüfen, denn sie landet im SDDL.
        var sid = new System.Security.Principal.SecurityIdentifier(userSid ?? CurrentSid).Value;
        // nicht einmalig: PawnIO lässt sich nachinstallieren, während der Helfer läuft (er endet nicht, solange die App verbunden ist)
        var cpu = CpuSensors.TryOpen();
        var retryAt = DateTime.UtcNow;
        var latest = CpuReading.Empty;
        object gate = new();
        int clients = 0;
        var lastActive = DateTime.UtcNow;
        using var stop = new CancellationTokenSource();

        // nur solange jemand zusieht, sonst ruht der Prozessor-Zugriff
        var watchers = 0;
        var measure = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                if (cpu == null && Volatile.Read(ref watchers) > 0 && DateTime.UtcNow >= retryAt)
                {
                    retryAt = DateTime.UtcNow.AddSeconds(10); // ohne PawnIO nur eine Registry-Abfrage
                    cpu = CpuSensors.TryOpen();
                }
                if (cpu != null && Volatile.Read(ref watchers) > 0)
                {
                    try
                    {
                        var r = cpu.Read();
                        lock (gate) latest = r;
                    }
                    catch
                    {
                    }
                }
                try { await Task.Delay(1000, stop.Token); } catch { }
            }
        });

        var serving = new List<Task>();
        while (true)
        {
            SafePipeHandle handle;
            try
            {
                handle = CreatePipe(PipeName(sid), sid, serving.Count == 0);
            }
            catch
            {
                break; // Name schon belegt (zweiter Helfer) oder kein Zugriff
            }
            var server = new NamedPipeServerStream(PipeDirection.InOut, true, false, handle);
            var connect = server.WaitForConnectionAsync(stop.Token);
            while (!connect.IsCompleted)
            {
                connect.Wait(1000);
                if (Volatile.Read(ref clients) > 0) lastActive = DateTime.UtcNow;
                else if (DateTime.UtcNow - lastActive > IdleExit) break;
            }
            if (!connect.IsCompletedSuccessfully)
            {
                server.Dispose();
                break;
            }
            Interlocked.Increment(ref clients);
            serving.RemoveAll(t => t.IsCompleted);
            serving.Add(Task.Run(async () =>
            {
                try
                {
                    await Serve(server, () => { lock (gate) return latest; }, () => Interlocked.Increment(ref watchers), () => Interlocked.Decrement(ref watchers));
                }
                catch
                {
                    // App getrennt
                }
                finally
                {
                    server.Dispose();
                    lastActive = DateTime.UtcNow;
                    Interlocked.Decrement(ref clients);
                }
            }));
        }
        stop.Cancel();
        try { Task.WaitAll([.. serving, measure], 3000); } catch { }
        cpu?.Dispose();
    }

    private static async Task Serve(NamedPipeServerStream pipe, Func<CpuReading> latest, Action watchOn, Action watchOff)
    {
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
        while (pipe.IsConnected)
        {
            var line = await ReadLineLimited(reader);
            if (line == null) return;
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            switch (parts[0])
            {
                case "watch":
                    watchOn();
                    try
                    {
                        while (pipe.IsConnected)
                        {
                            await writer.WriteLineAsync(JsonSerializer.Serialize(SensorMessage.From(latest())));
                            await Task.Delay(1000);
                        }
                    }
                    finally
                    {
                        watchOff();
                    }
                    return;
                case "lowlevel":
                    L.Set(parts.Length > 1 && parts[1] == "en" ? UiLanguage.English : UiLanguage.German);
                    System.Globalization.CultureInfo.CurrentCulture = L.Culture;
                    LowLevelReader.Dump = parts.Length > 2 && parts[2] == "dump";
                    LowLevelReport rep;
                    try
                    {
                        rep = await Task.Run(LowLevelReader.Read);
                    }
                    catch (Exception ex)
                    {
                        rep = new LowLevelReport { Error = ex.Message };
                    }
                    await writer.WriteLineAsync(JsonSerializer.Serialize(rep));
                    return;
                default:
                    return; // unbekannter Befehl: trennen
            }
        }
    }

    /// <summary>Eine Zeile, höchstens 200 Zeichen (die App schickt nur kurze Befehle).</summary>
    private static async Task<string?> ReadLineLimited(StreamReader r)
    {
        var sb = new StringBuilder();
        var buf = new char[1];
        while (await r.ReadAsync(buf, 0, 1) == 1)
        {
            if (buf[0] == '\n') return sb.ToString();
            if (sb.Length >= 200) return null;
            sb.Append(buf[0]);
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    /// <summary>
    /// Pipe nur für das eigene Konto (und Administratoren/System). Die Kennzeichnung „mittlere Integrität“ erlaubt der App
    /// ohne Adminrechte, Befehle zu schreiben; ohne sie dürfte sie nur lesen.
    /// </summary>
    private static SafePipeHandle CreatePipe(string name, string sid, bool first)
    {
        string sddl = $"D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GRGW;;;{sid})S:(ML;;NW;;;ME)";
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(sddl, 1, out var sd, out _))
            throw new System.ComponentModel.Win32Exception();
        try
        {
            var sa = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = sd, Inherit = 0 };
            uint openMode = 0x3 /* DUPLEX */ | 0x40000000 /* OVERLAPPED */ | (first ? 0x80000u /* FIRST_PIPE_INSTANCE */ : 0);
            var h = CreateNamedPipe(@"\\.\pipe\" + name, openMode, 0x8 /* REJECT_REMOTE_CLIENTS */, 8, 4096, 4096, 0, ref sa);
            if (h.IsInvalid) throw new System.ComponentModel.Win32Exception();
            return h;
        }
        finally
        {
            LocalFree(sd);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int Length;
        public nint Descriptor;
        public int Inherit;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string sddl, uint revision, out nint sd, out uint size);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafePipeHandle CreateNamedPipe(string name, uint openMode, uint pipeMode, uint maxInstances, uint outSize, uint inSize, uint timeout, ref SecurityAttributes sa);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint p);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool GetNamedPipeServerSessionId(SafePipeHandle pipe, out uint sessionId);
}

/// <summary>Die App-Seite: verbindet sich mit dem Sensor-Helfer, startet ihn bei Bedarf über die Windows-Aufgabe.</summary>
public sealed class SensorClient : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly object _gate = new();
    private CpuReading _latest = CpuReading.Empty;
    private DateTime _at;

    public bool Connected { get; private set; }

    /// <summary>Letzter Messpunkt, wenn er jünger als 3 Sekunden ist, sonst leer.</summary>
    public CpuReading Latest
    {
        get
        {
            lock (_gate) return DateTime.UtcNow - _at < TimeSpan.FromSeconds(3) ? _latest : CpuReading.Empty;
        }
    }

    public event Action? StateChanged;

    public void Start() => _ = Task.Run(Loop);

    public void Dispose() => _stop.Cancel();

    private async Task Loop()
    {
        int failures = 0;
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = await Connect(_stop.Token, startHelper: true);
                if (pipe == null) throw new IOException("no helper");
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                await writer.WriteLineAsync("watch");
                failures = 0;
                SetConnected(true);
                while (!_stop.IsCancellationRequested && await reader.ReadLineAsync(_stop.Token) is { } line)
                {
                    if (JsonSerializer.Deserialize<SensorMessage>(line) is { } m)
                        lock (_gate)
                        {
                            _latest = m.ToReading();
                            _at = DateTime.UtcNow;
                        }
                }
            }
            catch
            {
                // gleich erneut versuchen, bei wiederholtem Scheitern seltener
            }
            SetConnected(false);
            failures++;
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Min(60, 2 * failures)), _stop.Token); } catch { }
        }
    }

    private void SetConnected(bool on)
    {
        if (Connected == on) return;
        Connected = on;
        StateChanged?.Invoke();
    }

    /// <summary>Verbindet mit dem Helfer; läuft er nicht, startet ihn die Windows-Aufgabe (ohne Rückfrage).</summary>
    public static async Task<NamedPipeClientStream?> Connect(CancellationToken ct, bool startHelper)
    {
        var name = SensorService.PipeName(SensorService.CurrentSid);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                // ohne Oberflächen-Thread weiter: StartHelper wartet auf schtasks und ließe sonst das Fenster stehen
                await pipe.ConnectAsync(attempt == 0 ? 300 : 8000, ct).ConfigureAwait(false);
                // Der echte Helfer läuft als SYSTEM in Sitzung 0, wohin kein normales Konto kommt: ein gleichnamiger Kanal eines
                // anderen Kontos (falsche Werte) fällt so auf. Alte Aufgaben liefen noch in der Sitzung des Kontos.
                if (!SensorSetup.OwnTaskIsOld && (!SensorService.GetNamedPipeServerSessionId(pipe.SafePipeHandle, out uint session) || session != 0))
                {
                    pipe.Dispose();
                    return null;
                }
                return pipe;
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                pipe.Dispose();
                if (attempt == 0 && startHelper && !SensorSetup.StartHelper()) return null;
            }
        }
        return null;
    }

    /// <summary>Werte für Übertakter über den Helfer lesen (ohne Rückfrage nach Adminrechten); null, wenn er nicht erreichbar ist.</summary>
    public static async Task<LowLevelReport?> ReadLowLevelAsync(bool dump = false, CancellationToken ct = default)
    {
        using var pipe = await Connect(ct, startHelper: true);
        if (pipe == null) return null;
        using var reader = new StreamReader(pipe, Encoding.UTF8);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        await writer.WriteLineAsync($"lowlevel {(L.German ? "de" : "en")}{(dump ? " dump" : "")}");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        var line = await reader.ReadLineAsync(timeout.Token);
        return line == null ? null : JsonSerializer.Deserialize<LowLevelReport>(line);
    }
}
