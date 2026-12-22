using System.Diagnostics;
using System.Runtime.InteropServices;
using GimboBench.Core.Bench.Stress;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace GimboBench.Gpu;

public sealed class GpuCompute : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Params
    {
        public uint Count, Rounds, Seed, Pattern;
    }

    private readonly ID3D11Device _d;
    private readonly ID3D11DeviceContext _c;
    private readonly IDXGIAdapter1 _adapter;
    private readonly IDXGIFactory2 _factory;
    private readonly ID3D11Buffer _cb;
    private readonly ID3D11ComputeShader _flops, _copy, _chain, _compare, _fill, _verify;
    private ID3D11Buffer? _finish;

    public long VramBytes { get; }

    public GpuCompute(int adapter)
    {
        (_d, _c, _adapter, _factory) = GpuDevice.Create(adapter);
        try
        {
            var desc = _adapter.Description1;
            VramBytes = (long)(ulong)(nuint)desc.DedicatedVideoMemory;
            _cb = Gfx.Constants<Params>(_d);
            ID3D11ComputeShader Cs(string entry) => _d.CreateComputeShader(Shaders.Compile("compute", entry, "cs_5_0").Span);
            _flops = Cs("CSFlops");
            _copy = Cs("CSCopy");
            _chain = Cs("CSChain");
            _compare = Cs("CSCompare");
            _fill = Cs("CSFill");
            _verify = Cs("CSVerify");
        }
        catch
        {
            // Shader nicht übersetzbar o. Ä.: was schon angelegt ist, wieder freigeben
            Dispose();
            throw;
        }
    }

    private void Set(uint count, uint rounds, uint seed = 0, uint pattern = 0)
    {
        Gfx.Upload(_c, _cb, new Params { Count = count, Rounds = rounds, Seed = seed, Pattern = pattern });
        _c.CSSetConstantBuffer(0, _cb);
    }

    private ID3D11Buffer Structured(uint elements, uint stride, bool uav, bool srv) =>
        _d.CreateBuffer(new BufferDescription(elements * stride, (uav ? BindFlags.UnorderedAccess : 0) | (srv ? BindFlags.ShaderResource : 0),
            ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, stride));

    /// <summary>Wartet per kleiner Rücklese-Kopie, bis die Grafikkarte alles Aufgetragene erledigt hat.</summary>
    private void Finish(ID3D11Buffer any)
    {
        // einmal anlegen: ein neuer Puffer je Durchgang kostet in der Messschleife Zeit im Treiber
        _finish ??= _d.CreateBuffer(new BufferDescription(16, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        _c.CopySubresourceRegion(_finish, 0, 0, 0, 0, any, 0, new Vortice.Mathematics.Box(0, 0, 0, 16, 1, 1));
        _c.Map(_finish, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        _c.Unmap(_finish, 0);
    }

    private uint[] ReadBack(ID3D11Buffer buffer, uint count)
    {
        using var staging = _d.CreateBuffer(new BufferDescription(count * 4, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        _c.CopyResource(staging, buffer);
        var map = _c.Map(staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        var data = new uint[count];
        Marshal.Copy(map.DataPointer, (int[])(object)data, 0, (int)count);
        _c.Unmap(staging, 0);
        return data;
    }

    /// <summary>FP32-Rechenleistung in TFLOPS.</summary>
    public double MeasureFlops(TimeSpan time, CancellationToken ct, Action<double>? live = null)
    {
        const uint groups = 8192, threads = groups * 256;
        using var outBuf = Structured(1024, 16, true, false);
        using var uav = _d.CreateUnorderedAccessView(outBuf);
        _c.CSSetShader(_flops);
        _c.CSSetUnorderedAccessView(0, uav);
        // ein Auftrag zum Wegwerfen: der erste trägt das Einrichten des Shaders im Treiber und hätte die Schleifenzahl zu klein gewählt
        Set(threads, 16);
        _c.Dispatch(groups, 1, 1);
        Finish(outBuf);
        // Schleifenzahl so wählen, dass ein Auftrag ~40 ms dauert (kein Treiber-Zeitlimit, genaue Messung)
        uint rounds = 16;
        while (true)
        {
            Set(threads, rounds);
            var sw = Stopwatch.StartNew();
            _c.Dispatch(groups, 1, 1);
            Finish(outBuf);
            if (sw.Elapsed.TotalMilliseconds > 25 || rounds >= 1 << 16) break;
            rounds *= 2;
        }
        Set(threads, rounds);
        double flopPerDispatch = (double)threads * rounds * 16 * 8 * 4 * 2;
        long dispatches = 0;
        var total = Stopwatch.StartNew();
        var last = total.Elapsed;
        long lastN = 0;
        while (total.Elapsed < time && !ct.IsCancellationRequested)
        {
            for (int k = 0; k < 4; k++) _c.Dispatch(groups, 1, 1);
            Finish(outBuf);
            dispatches += 4;
            if (live != null && (total.Elapsed - last).TotalSeconds > 0.25)
            {
                live((dispatches - lastN) * flopPerDispatch / (total.Elapsed - last).TotalSeconds / 1e12);
                last = total.Elapsed;
                lastN = dispatches;
            }
        }
        _c.CSSetUnorderedAccessView(0, null!);
        return dispatches * flopPerDispatch / total.Elapsed.TotalSeconds / 1e12;
    }

    /// <summary>Grafikspeicher-Durchsatz beim Kopieren (gelesen + geschrieben) in GB/s.</summary>
    public double MeasureBandwidth(TimeSpan time, CancellationToken ct, Action<double>? live = null)
    {
        const uint count = 16 * 1024 * 1024; // je 256 MB
        using var src = Structured(count, 16, false, true);
        using var dst = Structured(count, 16, true, false);
        using var srv = _d.CreateShaderResourceView(src);
        using var uav = _d.CreateUnorderedAccessView(dst);
        // Quelle mit Zufallsdaten füllen: leerer (genullter) Speicher lässt sich bei manchen Karten komprimiert lesen und misst dann zu viel
        var chunk = new byte[16 << 20];
        Random.Shared.NextBytes(chunk);
        for (uint off = 0; off < count * 16; off += (uint)chunk.Length)
            _c.UpdateSubresource(new ReadOnlySpan<byte>(chunk), src, 0, 0, 0, new Vortice.Mathematics.Box((int)off, 0, 0, (int)off + chunk.Length, 1, 1));
        _c.CSSetShader(_copy);
        _c.CSSetShaderResource(0, srv);
        _c.CSSetUnorderedAccessView(1, uav);
        Set(count, 1);
        uint groups = count / 4 / 256;
        for (int i = 0; i < 4; i++) _c.Dispatch(groups, 1, 1);
        Finish(dst);
        // so viele Aufträge je Warten, dass es mindestens ~20 ms dauert: sonst zählt das Warten bei schnellen Karten spürbar mit
        int batch = 1;
        while (batch < 256)
        {
            var t = Stopwatch.StartNew();
            for (int k = 0; k < batch; k++) _c.Dispatch(groups, 1, 1);
            Finish(dst);
            if (t.Elapsed.TotalMilliseconds >= 20) break;
            batch *= 2;
        }
        double bytes = 2.0 * count * 16;
        long n = 0, lastN = 0;
        var sw = Stopwatch.StartNew();
        var last = sw.Elapsed;
        while (sw.Elapsed < time && !ct.IsCancellationRequested)
        {
            for (int k = 0; k < batch; k++) _c.Dispatch(groups, 1, 1);
            Finish(dst);
            n += batch;
            if (live != null && (sw.Elapsed - last).TotalSeconds > 0.25)
            {
                live((n - lastN) * bytes / (sw.Elapsed - last).TotalSeconds / 1e9);
                last = sw.Elapsed;
                lastN = n;
            }
        }
        _c.CSSetShaderResource(0, null!);
        _c.CSSetUnorderedAccessView(1, null!);
        return n * bytes / sw.Elapsed.TotalSeconds / 1e9;
    }

    /// <summary>Runden je Kette, sodass ein Auftrag 0,1–0,2 s dauert: höchstens 2048 (kürzere Aufträge lassen eine schnelle Karte beim Zurücklesen halb leer
    /// laufen); schwache Grafik bräuchte dafür Sekunden, „Beenden“ hinge, und ab 2 s startet Windows den Treiber neu.</summary>
    private (uint Rounds, double Ms) CalibrateChain(uint count, ID3D11Buffer buf, ID3D11UnorderedAccessView uav)
    {
        _c.CSSetShader(_chain);
        _c.CSSetUnorderedAccessView(2, uav);
        // ein Auftrag zum Wegwerfen: der erste trägt das Einrichten des Shaders im Treiber
        Set(count, 16, 1);
        _c.Dispatch(count / 256, 1, 1);
        Finish(buf);
        uint rounds = 64;
        double ms;
        while (true)
        {
            Set(count, rounds, 1);
            var sw = Stopwatch.StartNew();
            _c.Dispatch(count / 256, 1, 1);
            Finish(buf);
            ms = Math.Max(0.1, sw.Elapsed.TotalMilliseconds);
            if (ms > 100 || rounds >= 2048) break;
            rounds *= 2;
        }
        _c.CSSetUnorderedAccessView(2, null!);
        return (rounds, ms);
    }

    /// <summary>Bis zum Abbruch: je Runde 4 Mio. Ketten zweimal rechnen und vergleichen, Stichproben vom Prozessor nachrechnen; alle 8 Runden ein Grafikspeicher-Durchgang.</summary>
    /// <param name="core">false: nur Grafikspeicher-Durchgänge.</param>
    public void ScanLoop(StressState state, double vramFraction, CancellationToken ct, bool core = true)
    {
        const uint count = 4 * 1024 * 1024;
        using var a = Structured(count, 4, true, true);
        using var b = Structured(count, 4, true, false);
        using var errors = Structured(1, 4, true, false);
        using var aUav = _d.CreateUnorderedAccessView(a);
        using var aSrv = _d.CreateShaderResourceView(a);
        using var bUav = _d.CreateUnorderedAccessView(b);
        using var eUav = _d.CreateUnorderedAccessView(errors);
        uint rounds = 0;
        int batch = 1;

        // Blöcke je 64 MB bis zum gewünschten Anteil des freien Speichers. Frei = Windows-Budget der App minus Belegtes:
        // mit dem ganzen Grafikspeicher lagert Windows den Rest in den Arbeitsspeicher aus
        var blocks = new List<(ID3D11Buffer Buf, ID3D11UnorderedAccessView Uav)>();
        const uint blockCount = 16_000_000;
        long free = VramBytes;
        try
        {
            using var a3 = _adapter.QueryInterface<IDXGIAdapter3>();
            var info = a3.QueryVideoMemoryInfo(0, MemorySegmentGroup.Local);
            free = (long)Math.Min((ulong)VramBytes, info.Budget > info.CurrentUsage ? info.Budget - info.CurrentUsage : 0);
        }
        catch
        {
            // älteres Windows ohne Budget-Abfrage: ganzer Grafikspeicher
        }
        long want = (long)(free * Math.Clamp(vramFraction, 0, 0.85));
        try
        {
            for (long have = 0; have + blockCount * 4L <= want; have += blockCount * 4L)
            {
                var buf = Structured(blockCount, 4, true, false);
                blocks.Add((buf, _d.CreateUnorderedAccessView(buf)));
            }
        }
        catch
        {
            // weniger Grafikspeicher frei als gedacht: mit dem testen, was da ist
        }

        // Rückleseflächen doppelt: Während die CPU das Ergebnis von Durchgang N liest, rechnet die Grafikkarte schon N+1
        using var errStage0 = _d.CreateBuffer(new BufferDescription(4, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        using var errStage1 = _d.CreateBuffer(new BufferDescription(4, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        using var aStage = core ? _d.CreateBuffer(new BufferDescription(count * 4, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)) : null;
        bool pending = false, pendingSample = false;
        uint pendingSeed = 0;
        int pendingRound = 0;
        uint Read(ID3D11Buffer stage)
        {
            var m = _c.Map(stage, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            uint v = (uint)Marshal.ReadInt32(m.DataPointer);
            _c.Unmap(stage, 0);
            return v;
        }
        // Ergebnis des vorigen Durchgangs prüfen (Fehlerzähler und, jeden 4., die Stichprobe vom Prozessor)
        void Check(ID3D11Buffer stage)
        {
            var e = Read(stage);
            if (e > 0) state.GpuError(e, Core.Util.L.T($"{e} falsche Rechenergebnisse auf der Grafikkarte", $"{e} wrong results on the graphics card"));
            if (pendingSample && aStage != null)
            {
                var m = _c.Map(aStage, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
                long wrong = 0;
                for (uint i = (uint)(pendingRound % 997); i < count; i += 4099)
                    if ((uint)Marshal.ReadInt32(m.DataPointer, (int)i * 4) != Chain(i, pendingSeed, rounds)) wrong++;
                _c.Unmap(aStage, 0);
                if (wrong > 0) state.GpuError(wrong, Core.Util.L.T("Grafikkarte rechnet anders als der Prozessor (Stichprobe)", "Graphics card calculates differently than the processor (sample)"));
            }
            for (int k = 0; k < batch; k++) state.GpuRound();
        }

        uint seed = 1;
        int round = 0;
        try
        {
            // im try: der erste Lastsprung kann den Treiber schon abstürzen lassen, auch das zählt als Fehler
            if (core)
            {
                (rounds, double ms) = CalibrateChain(count, a, aUav);
                batch = Math.Clamp((int)(200 / (2 * ms)), 1, 8); // schwache Karte: weniger am Stück, sonst wartete „Beenden“ Sekunden
            }
            while (!ct.IsCancellationRequested)
            {
                seed = seed * 1664525 + 1013904223;
                if (core)
                {
                // bis zu 8 Runden am Stück, erst dann zurücklesen: Warten nach jeder Runde lässt die Karte halb leer laufen.
                // Je Runde Ketten in A, dann in B, dann vergleichen; der Fehlerzähler sammelt über alle
                _c.ClearUnorderedAccessView(eUav, new Vortice.Mathematics.Int4(0, 0, 0, 0));
                for (int k = 0; k < batch; k++)
                {
                    if (k > 0) seed = seed * 1664525 + 1013904223;
                    Set(count, rounds, seed);
                    _c.CSSetShader(_chain);
                    _c.CSSetUnorderedAccessView(2, aUav);
                    _c.Dispatch(count / 256, 1, 1);
                    _c.CSSetUnorderedAccessView(2, bUav);
                    _c.Dispatch(count / 256, 1, 1);
                    _c.CSSetShader(_compare);
                    _c.CSSetShaderResource(1, aSrv);
                    _c.CSSetUnorderedAccessView(3, eUav);
                    _c.Dispatch(count / 256, 1, 1);
                    _c.CSSetShaderResource(1, null!);
                    _c.CSSetUnorderedAccessView(2, null!);
                }
                var stage = round % 2 == 0 ? errStage0 : errStage1;
                _c.CopyResource(stage, errors);
                // Stichprobe: A hält die Ketten der letzten Runde; nie zwei Durchgänge hintereinander, damit aStage frei ist
                bool sample = round % 4 == 0;
                if (sample) _c.CopyResource(aStage!, a);
                _c.Flush();
                if (pending) Check(round % 2 == 0 ? errStage1 : errStage0);
                (pending, pendingSample, pendingSeed, pendingRound) = (true, sample, seed, round);
                }

                if (blocks.Count > 0)
                {
                    uint pattern = (uint)round;
                    _c.ClearUnorderedAccessView(eUav, new Vortice.Mathematics.Int4(0, 0, 0, 0));
                    _c.CSSetUnorderedAccessView(3, eUav);
                    // je Block eigener Seed: sonst fiele ein Adressfehler (Block schreibt in einen anderen) beim Prüfen nicht auf
                    for (int bi = 0; bi < blocks.Count; bi++)
                    {
                        Set(blockCount, 0, BlockSeed(seed, bi), pattern);
                        _c.CSSetUnorderedAccessView(2, blocks[bi].Uav);
                        _c.CSSetShader(_fill);
                        _c.Dispatch((blockCount + 255) / 256, 1, 1);
                    }
                    for (int bi = 0; bi < blocks.Count; bi++)
                    {
                        Set(blockCount, 0, BlockSeed(seed, bi), pattern);
                        _c.CSSetUnorderedAccessView(2, blocks[bi].Uav);
                        _c.CSSetShader(_verify);
                        _c.Dispatch((blockCount + 255) / 256, 1, 1);
                    }
                    _c.CSSetUnorderedAccessView(2, null!);
                    var ve = ReadBack(errors, 1)[0];
                    if (ve > 0) state.VramError(ve, Core.Util.L.T($"{ve} Fehler im Grafikspeicher (Muster {pattern % 4 + 1})", $"{ve} errors in graphics memory (pattern {pattern % 4 + 1})"));
                    state.VramRound();
                }
                else if (vramFraction > 0) // gewählt, aber nichts frei: sonst hieße es am Ende „stabil“, ohne geprüft zu haben
                {
                    state.NoVramFree = true;
                    // mit dem Rechenkern zusammen läuft der weiter, das Urteil nennt den ausgelassenen Speicher
                    if (!core) throw new InvalidOperationException(Core.Util.L.T("Kein Grafikspeicher für den Test frei.", "No graphics memory free for the test."));
                }
                round++;
            }
            if (pending) Check(round % 2 == 1 ? errStage0 : errStage1);
        }
        catch (SharpGen.Runtime.SharpGenException ex) when (DeviceLost(ex.ResultCode.Code))
        {
            // auch nach dem Abbruch: Windows meldet den Absturz erst Sekunden später, oft ist die Testzeit dann schon um
            // Windows hat den Grafiktreiber neu gestartet (Absturz unter Last): das ist ein Stabilitätsfehler, kein Abbruch
            string why;
            try { why = $"0x{_d.DeviceRemovedReason.Code:X8}"; } catch { why = $"0x{ex.ResultCode.Code:X8}"; }
            state.GpuError(1, Core.Util.L.T($"Grafiktreiber unter Last abgestürzt und von Windows neu gestartet ({why})",
                                            $"Graphics driver crashed under load and was restarted by Windows ({why})"));
        }
        finally
        {
            _c.CSSetUnorderedAccessView(2, null!);
            _c.CSSetUnorderedAccessView(3, null!);
            foreach (var (buf, uav) in blocks)
            {
                uav.Dispose();
                buf.Dispose();
            }
        }
    }

    /// <summary>DXGI_ERROR_DEVICE_REMOVED, _HUNG, _RESET, DRIVER_INTERNAL_ERROR.</summary>
    private static bool DeviceLost(int code) => (uint)code is 0x887A0005 or 0x887A0006 or 0x887A0007 or 0x887A0020;

    private static uint Rotl(uint x, int r) => (x << r) | (x >> (32 - r));

    internal static uint BlockSeed(uint seed, int block) => seed ^ (uint)block * 0x9E3779B9u;

    /// <summary>Muss gleich CSChain im Shader bleiben: der Prozessor rechnet damit nach.</summary>
    internal static uint Chain(uint i, uint seed, uint rounds)
    {
        uint a = unchecked(i * 0x9E3779B9u) ^ seed;
        uint b = unchecked(Rotl(a, 7) + 0x7F4A7C15u);
        uint c = a ^ 0x85EBCA6Bu;
        unchecked
        {
            for (uint r = 0; r < rounds; r++)
            {
                a += b; c ^= a; c = Rotl(c, 16);
                b += c * 0x27D4EB2Fu; a ^= b; a = Rotl(a, 12);
                c += a; b ^= c; b = Rotl(b, 8);
                a = a * 0x165667B1u + c; c ^= a >> 15;
            }
        }
        return a ^ b ^ c;
    }

    public void Dispose()
    {
        // auch nach einem halb fertigen Konstruktor: nicht angelegte Teile sind null
        _flops?.Dispose();
        _copy?.Dispose();
        _chain?.Dispose();
        _compare?.Dispose();
        _fill?.Dispose();
        _verify?.Dispose();
        _finish?.Dispose();
        _cb?.Dispose();
        _c?.ClearState();
        _c?.Dispose();
        _d?.Dispose();
        _adapter?.Dispose();
        _factory?.Dispose();
    }
}
