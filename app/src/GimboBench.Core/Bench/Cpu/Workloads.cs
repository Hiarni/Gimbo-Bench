using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;

namespace GimboBench.Core.Bench.Cpu;

/// <summary>Testdaten, die sich wie echte Dateien komprimieren lassen: Wörter, Zahlen, Wiederholungen und etwas Rauschen.</summary>
public static class TestData
{
    // einmal beim ersten Zugriff, threadsicher: sonst baute im Stresstest jeder Thread seine eigenen 4 MB
    public static byte[] Text { get; } = MakeText(4 * 1024 * 1024);

    public static byte[] MakeText(int size)
    {
        string[] words =
        [
            "gimbo", "bench", "frame", "render", "shader", "vertex", "pixel", "cache", "thread", "memory", "latency", "score",
            "the", "and", "with", "for", "data", "value", "result", "test", "speed", "power", "clock", "core", "texture", "light",
            "Leistung", "Speicher", "Kern", "schnell", "Bild", "Welt", "Licht", "Schatten", "Spiegel", "Nebel", "Wert",
        ];
        var b = new byte[size];
        uint s = 2463534242;
        int i = 0;
        while (i < size)
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            var r = s % 100;
            ReadOnlySpan<char> w = r < 80 ? words[s / 100 % (uint)words.Length] : r < 92 ? (s % 100000).ToString() : ((char)('!' + s % 90)).ToString();
            foreach (var ch in w)
            {
                if (i >= size) break;
                b[i++] = (byte)ch;
            }
            if (i < size) b[i++] = (byte)(r % 17 == 0 ? '\n' : ' ');
        }
        return b;
    }
}

/// <summary>
/// Kompression nach LZ77 (Hash-Kette, wie in gängigen Packern) und Entpacken mit Prüfung. Viel Ganzzahl-Arbeit,
/// Sprünge und Speicherzugriffe: zeigt, wie schnell ein Kern „normale“ Programme ausführt.
/// </summary>
public sealed class LzWorker : IWorker
{
    private const int Block = 256 * 1024;
    private const int HashBits = 15;
    private readonly byte[] _src = TestData.Text;
    private readonly byte[] _packed = new byte[Block + Block / 8 + 64];
    private readonly byte[] _unpacked = new byte[Block];
    private readonly int[] _head = new int[1 << HashBits];
    private readonly int[] _prev = new int[Block];
    private int _offset;

    // in long rechnen: seed * 7919 läuft bei langen Stresstests (seed = Thread + Runde) sonst über und würde negativ
    public LzWorker(int seed) => _offset = (int)(((long)seed * 7919 % (_src.Length - Block) + (_src.Length - Block)) % (_src.Length - Block));

    public double Step()
    {
        var input = _src.AsSpan(_offset, Block);
        _offset = (_offset + 65537) % (_src.Length - Block);
        int m;
        try
        {
            int n = Compress(input, _packed, _head, _prev);
            m = Decompress(_packed.AsSpan(0, n), _unpacked);
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            m = -1; // falsch gerechnete Daten laufen aus dem Puffer: derselbe Rechenfehler wie unten, nicht „Thread abgebrochen“
        }
        if (m != Block || !input.SequenceEqual(_unpacked)) throw new InvalidOperationException(Util.L.T("LZ: Rechenfehler beim Entpacken (Prozessor instabil?)", "LZ: calculation error while unpacking (processor unstable?)"));
        return Block * 2 / 1e6; // MB verarbeitet (packen + entpacken)
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int HashAt(ReadOnlySpan<byte> s, int i) =>
        (int)(((uint)(s[i] | s[i + 1] << 8 | s[i + 2] << 16 | s[i + 3] << 24) * 2654435761u) >> (32 - HashBits));

    internal static int Compress(ReadOnlySpan<byte> src, Span<byte> dst, int[] head, int[] prev)
    {
        Array.Fill(head, -1);
        int ip = 0, op = 0, lit = 0;
        int end = src.Length - 4;
        // Format: Steuerbyte je 8 Elemente (Bit = Treffer), Literal = 1 Byte, Treffer = 3 Byte (Abstand 16 Bit, Länge-4 8 Bit)
        int ctrlPos = op++;
        int ctrlBit = 0;
        byte ctrl = 0;
        void Flush(Span<byte> d, ref int o, ref int cp, ref int cb, ref byte c)
        {
            if (cb == 8)
            {
                d[cp] = c;
                cp = o++;
                cb = 0;
                c = 0;
            }
        }
        while (ip < src.Length)
        {
            int bestLen = 0, bestDist = 0;
            if (ip < end)
            {
                int h = HashAt(src, ip);
                int cand = head[h];
                int chain = 16;
                while (cand >= 0 && ip - cand < 65535 && chain-- > 0)
                {
                    int len = 0, max = Math.Min(259, src.Length - ip);
                    while (len < max && src[cand + len] == src[ip + len]) len++;
                    if (len > bestLen)
                    {
                        bestLen = len;
                        bestDist = ip - cand;
                        if (len == max) break;
                    }
                    cand = prev[cand];
                }
                prev[ip] = head[h];
                head[h] = ip;
            }
            if (bestLen >= 4)
            {
                ctrl |= (byte)(1 << ctrlBit);
                dst[op++] = (byte)bestDist;
                dst[op++] = (byte)(bestDist >> 8);
                dst[op++] = (byte)(bestLen - 4);
                // Hash-Einträge für die übersprungenen Stellen nachtragen (bessere Treffer später)
                int stop = Math.Min(ip + bestLen, end);
                for (int k = ip + 1; k < stop; k++)
                {
                    int h2 = HashAt(src, k);
                    prev[k] = head[h2];
                    head[h2] = k;
                }
                ip += bestLen;
            }
            else
            {
                dst[op++] = src[ip++];
                lit++;
            }
            ctrlBit++;
            Flush(dst, ref op, ref ctrlPos, ref ctrlBit, ref ctrl);
        }
        dst[ctrlPos] = ctrl;
        return op;
    }

    internal static int Decompress(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        int ip = 0, op = 0;
        while (ip < src.Length)
        {
            byte ctrl = src[ip++];
            for (int b = 0; b < 8 && ip < src.Length; b++)
            {
                if ((ctrl & (1 << b)) != 0)
                {
                    int dist = src[ip] | src[ip + 1] << 8;
                    int len = src[ip + 2] + 4;
                    ip += 3;
                    int from = op - dist;
                    for (int k = 0; k < len; k++) dst[op + k] = dst[from + k];
                    op += len;
                }
                else
                {
                    dst[op++] = src[ip++];
                }
            }
        }
        return op;
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// Gravitations-Simulation (n Körper) mit Vektor-Befehlen (AVX2/AVX-512, je nach Prozessor): reine Gleitkomma-Leistung.
/// Je Paar 20 Rechenoperationen; zurückgegeben werden GFLOP.
/// </summary>
public sealed class NBodyWorker : IWorker
{
    private const int N = 1024;
    private readonly float[] _x = new float[N], _y = new float[N], _z = new float[N], _m = new float[N];
    private readonly float[] _vx = new float[N], _vy = new float[N], _vz = new float[N];

    public NBodyWorker(int seed)
    {
        var r = new Random(seed + 7);
        for (int i = 0; i < N; i++)
        {
            _x[i] = r.NextSingle() * 2 - 1;
            _y[i] = r.NextSingle() * 2 - 1;
            _z[i] = r.NextSingle() * 2 - 1;
            _m[i] = 0.5f + r.NextSingle();
        }
    }

    public double Step()
    {
        const float dt = 1e-4f, soft = 1e-3f;
        int w = Vector<float>.Count;
        var vSoft = new Vector<float>(soft);
        // 64 Körper je Schritt gegen alle anderen: ~64k Paare, etwa 1 ms
        int start = Environment.TickCount & (N - 64) & ~63;
        for (int i = start; i < start + 64; i++)
        {
            var xi = new Vector<float>(_x[i]);
            var yi = new Vector<float>(_y[i]);
            var zi = new Vector<float>(_z[i]);
            Vector<float> ax = default, ay = default, az = default;
            for (int j = 0; j < N; j += w)
            {
                var dx = new Vector<float>(_x, j) - xi;
                var dy = new Vector<float>(_y, j) - yi;
                var dz = new Vector<float>(_z, j) - zi;
                var d2 = dx * dx + dy * dy + dz * dz + vSoft;
                var inv = Vector.SquareRoot(d2);
                var inv3 = new Vector<float>(_m, j) / (d2 * inv);
                ax += dx * inv3;
                ay += dy * inv3;
                az += dz * inv3;
            }
            _vx[i] += Vector.Sum(ax) * dt;
            _vy[i] += Vector.Sum(ay) * dt;
            _vz[i] += Vector.Sum(az) * dt;
        }
        for (int i = start; i < start + 64; i++)
        {
            _x[i] += _vx[i] * dt;
            _y[i] += _vy[i] * dt;
            _z[i] += _vz[i] * dt;
        }
        return 64.0 * N * 20 / 1e9;
    }

    public static string VectorWidth => Vector512.IsHardwareAccelerated && Vector<float>.Count == 16 ? "AVX-512"
        : Vector256.IsHardwareAccelerated ? "AVX2" : "SSE";

    public void Dispose()
    {
    }
}

/// <summary>Verschlüsseln (AES-256-GCM) und Prüfsummen (SHA-256), wie beim Kopieren über Netzwerk oder in verschlüsselte Archive.</summary>
public sealed class CryptoWorker : IWorker
{
    private const int Size = 256 * 1024;
    private readonly AesGcm _aes;
    private readonly byte[] _plain;
    private readonly byte[] _cipher = new byte[Size];
    private readonly byte[] _tag = new byte[16];
    private readonly byte[] _nonce = new byte[12];
    private readonly byte[] _hash = new byte[32];
    private ulong _counter;

    public CryptoWorker(int seed)
    {
        var key = new byte[32];
        new Random(seed).NextBytes(key);
        _aes = new AesGcm(key, 16);
        _plain = TestData.Text.AsSpan(seed * 4099 % (TestData.Text.Length - Size), Size).ToArray();
    }

    public double Step()
    {
        BitConverter.TryWriteBytes(_nonce, ++_counter);
        _aes.Encrypt(_nonce, _plain, _cipher, _tag);
        SHA256.HashData(_cipher, _hash);
        return Size * 2 / 1e6;
    }

    public void Dispose() => _aes.Dispose();
}
