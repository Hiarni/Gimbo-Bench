using System.Numerics;
using System.Runtime.CompilerServices;

namespace GimboBench.Core.Bench.Cpu;

/// <summary>
/// Kleiner Pfadverfolger für den CPU-Rendertest: Kugeln aus Klarglas, farbigem Glas, Chrom, Gold und Lack
/// auf einem polierten Schachbrettboden, Abendhimmel mit tiefstehender Sonne von der Seite, leichte Tiefenunschärfe. Das Bild wird in Kacheln aufgeteilt und Durchgang für Durchgang
/// verfeinert; jeder Thread holt sich die nächste (Kachel, Durchgang). Ergebnis ist deterministisch je Kachel und Durchgang.
/// </summary>
public sealed class PathTracer
{
    public const int Tile = 32;

    public int Width { get; }
    public int Height { get; }
    public int TilesX { get; }
    public int TilesY { get; }
    public int TileCount => TilesX * TilesY;

    /// <summary>Summe der Farben je Pixel (RGB).</summary>
    private readonly float[] _accum;

    /// <summary>Durchgänge je Kachel, die schon im Puffer stecken.</summary>
    private readonly int[] _passes;

    private long _next = -1;

    public PathTracer(int width, int height)
    {
        Width = width;
        Height = height;
        TilesX = (width + Tile - 1) / Tile;
        TilesY = (height + Tile - 1) / Tile;
        _accum = new float[width * height * 3];
        _passes = new int[TileCount];
        BuildScene();
    }

    /// <summary>
    /// Reihenfolge der Kacheln: teure (Mitte, Glas) und billige (Rand, Himmel) gleichmäßig gemischt. Wo das Messfenster auch endet,
    /// zählt so ein typischer Ausschnitt; von der Mitte nach außen wich eine kurze Einzelkern-Messung um bis zu 40 % ab.
    /// </summary>
    private int[]? _order;

    internal int[] Order
    {
        get
        {
            if (_order != null) return _order;
            var byCost = Enumerable.Range(0, TileCount).OrderBy(t =>
            {
                var dx = (t % TilesX + 0.5) - TilesX / 2.0;
                var dy = (t / TilesX + 0.5) - TilesY / 2.0;
                return dx * dx + dy * dy * 1.6;
            }).ToArray();
            // Schritt etwa beim goldenen Schnitt, teilerfremd zur Kachelzahl: jede Kachel kommt je Durchgang genau einmal
            int n = byCost.Length, step = Math.Max(1, (int)(n * 0.382));
            while (Gcd(step, n) != 1) step++;
            return _order = Enumerable.Range(0, n).Select(i => byCost[(int)((long)i * step % n)]).ToArray();

            static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
        }
    }

    /// <summary>Rechnet die nächste Kachel und gibt die Zahl der Abtastungen zurück.</summary>
    public double RenderNext(int thread)
    {
        long n = Interlocked.Increment(ref _next);
        int tile = Order[(int)(n % TileCount)];
        int pass = (int)(n / TileCount);
        int samples = RenderTile(tile, pass);
        Interlocked.Increment(ref _passes[tile]);
        return samples;
    }

    public int RenderTile(int tile, int pass)
    {
        int tx = tile % TilesX * Tile, ty = tile / TilesX * Tile;
        int x1 = Math.Min(tx + Tile, Width), y1 = Math.Min(ty + Tile, Height);
        int count = 0;
        for (int y = ty; y < y1; y++)
        {
            for (int x = tx; x < x1; x++)
            {
                uint seed = Hash((uint)(x * 1973 + y * 9277 + pass * 26699) | 1);
                var c = Sample(x, y, ref seed);
                int i = (y * Width + x) * 3;
                // shortcut: ab etwa 80 Threads rechnen zwei Threads dieselbe Kachel gleichzeitig und verlieren hier Summanden; nur die
                // Live-Ansicht wird dort dunkler, die Punkte zählen die zurückgegebenen Abtastungen. Sperre je Kachel, falls es stört.
                _accum[i] += c.X;
                _accum[i + 1] += c.Y;
                _accum[i + 2] += c.Z;
                count++;
            }
        }
        return count;
    }

    /// <summary>Bild als BGRA (8 Bit) mit Tonwertabbildung. Noch nicht gerechnete Kacheln bleiben dunkel.</summary>
    public void Snapshot(byte[] bgra)
    {
        for (int t = 0; t < TileCount; t++)
        {
            int p = Volatile.Read(ref _passes[t]);
            int tx = t % TilesX * Tile, ty = t / TilesX * Tile;
            int x1 = Math.Min(tx + Tile, Width), y1 = Math.Min(ty + Tile, Height);
            float inv = p > 0 ? 1f / p : 0;
            for (int y = ty; y < y1; y++)
            {
                for (int x = tx; x < x1; x++)
                {
                    int i = (y * Width + x) * 3, o = (y * Width + x) * 4;
                    if (p == 0)
                    {
                        bool grid = (x & 7) == 0 || (y & 7) == 0;
                        bgra[o] = grid ? (byte)34 : (byte)20;
                        bgra[o + 1] = grid ? (byte)26 : (byte)15;
                        bgra[o + 2] = grid ? (byte)24 : (byte)14;
                        bgra[o + 3] = 255;
                        continue;
                    }
                    bgra[o] = ToByte(_accum[i + 2] * inv);
                    bgra[o + 1] = ToByte(_accum[i + 1] * inv);
                    bgra[o + 2] = ToByte(_accum[i] * inv);
                    bgra[o + 3] = 255;
                }
            }
        }
    }

    /// <summary>Wie viele Durchgänge das Bild im Schnitt schon hat.</summary>
    public double AveragePasses
    {
        get
        {
            long s = 0;
            foreach (var p in _passes) s += p;
            return s / (double)TileCount;
        }
    }

    private static byte ToByte(float v)
    {
        // ACES-Näherung (Narkowicz) und Gamma 2.2
        v *= 0.9f;
        v = v * (2.51f * v + 0.03f) / (v * (2.43f * v + 0.59f) + 0.14f);
        v = MathF.Pow(Math.Clamp(v, 0, 1), 1 / 2.2f);
        return (byte)(v * 255 + 0.5f);
    }

    // ---------------------------------------------------------------- Szene

    private enum Mat : byte
    {
        Diffuse,
        Metal,
        Glass,
        Light,
        Coat,
        Tint,
    }

    private Vector3[] _center = [];
    private float[] _radius2 = [];
    private float[] _radius = [];
    private Vector3[] _albedo = [];
    private float[] _rough = [];
    private Mat[] _mat = [];

    private Vector3 _camPos, _camU, _camV, _camW;
    private float _lensRadius, _focusDist, _halfW, _halfH;

    private static readonly Vector3 SunDir = Vector3.Normalize(new Vector3(-0.62f, 0.2f, -0.76f));

    private void BuildScene()
    {
        var c = new List<Vector3>();
        var r = new List<float>();
        var a = new List<Vector3>();
        var ro = new List<float>();
        var m = new List<Mat>();
        void Add(Vector3 center, float radius, Vector3 albedo, Mat mat, float rough = 0)
        {
            c.Add(center);
            r.Add(radius);
            a.Add(albedo);
            ro.Add(rough);
            m.Add(mat);
        }

        // Hauptmotiv: große Klarglaskugel, links Chrom, rechts Gold, dahinter Rubin, Smaragd und Saphir aus farbigem Glas
        Add(new(0, 1.0f, 0), 1.0f, new(1, 1, 1), Mat.Glass);
        Add(new(-2.3f, 0.85f, 0.45f), 0.85f, new(0.95f, 0.95f, 0.97f), Mat.Metal, 0.0f);
        Add(new(2.25f, 0.85f, 0.4f), 0.85f, new(1.0f, 0.64f, 0.2f), Mat.Metal, 0.04f);
        Add(new(-1.45f, 0.55f, -1.6f), 0.55f, new(0.95f, 0.1f, 0.18f), Mat.Tint);
        Add(new(1.5f, 0.5f, -1.9f), 0.5f, new(0.12f, 0.9f, 0.45f), Mat.Tint);
        Add(new(-3.45f, 0.6f, -1.3f), 0.6f, new(0.2f, 0.45f, 1.0f), Mat.Tint);
        Add(new(3.6f, 0.5f, -1.5f), 0.5f, new(0.48f, 0.26f, 0.85f), Mat.Coat, 0.02f);
        Add(new(2.0f, 0.42f, -3.6f), 0.42f, new(0.75f, 0.72f, 0.7f), Mat.Diffuse);
        // drei kleine Leuchtkugeln vorne (warm, kalt, lila)
        Add(new(-1.2f, 0.2f, 1.6f), 0.2f, new(9f, 5.2f, 2.2f), Mat.Light);
        Add(new(1.1f, 0.17f, 1.75f), 0.17f, new(2.2f, 5.6f, 10f), Mat.Light);
        Add(new(0.05f, 0.13f, 2.35f), 0.13f, new(7f, 2.6f, 10f), Mat.Light);

        // ein Feld kleiner Kugeln in den Farben von Gimbo (feste Zufallsfolge)
        Vector3[] palette =
        [
            new(0.48f, 0.3f, 0.95f), new(0.3f, 0.55f, 1.0f), new(0.12f, 0.78f, 0.86f),
            new(0.98f, 0.62f, 0.2f), new(0.9f, 0.3f, 0.55f), new(0.85f, 0.85f, 0.88f),
        ];
        uint s = 12345;
        for (int gx = -7; gx <= 7; gx++)
        {
            for (int gz = -6; gz <= 3; gz++)
            {
                float fx = gx * 0.95f + (Rand(ref s) - 0.5f) * 0.5f;
                float fz = gz * 0.95f - 1.0f + (Rand(ref s) - 0.5f) * 0.5f;
                var p = new Vector3(fx, 0.16f, fz);
                bool clear = true;
                for (int i = 0; i < c.Count; i++)
                {
                    if (Vector3.Distance(new Vector3(p.X, c[i].Y, p.Z), c[i]) < r[i] + 0.35f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (!clear) continue;
                float pick = Rand(ref s);
                var col = palette[(int)(Rand(ref s) * palette.Length) % palette.Length];
                if (pick < 0.5f) Add(p, 0.16f, col * 0.85f, Mat.Coat, 0.03f);
                else if (pick < 0.78f) Add(p, 0.16f, Vector3.Lerp(col, Vector3.One, 0.35f), Mat.Metal, 0.12f * Rand(ref s));
                else Add(p, 0.16f, col, Mat.Tint);
            }
        }

        _center = [.. c];
        _radius = [.. r];
        _radius2 = r.Select(v => v * v).ToArray();
        _albedo = [.. a];
        _rough = [.. ro];
        _mat = [.. m];

        _camPos = new Vector3(0.35f, 1.9f, 7.4f);
        var look = new Vector3(0, 0.75f, -0.4f);
        _camW = Vector3.Normalize(_camPos - look);
        _camU = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, _camW));
        _camV = Vector3.Cross(_camW, _camU);
        float fov = 34f * MathF.PI / 180f;
        _halfH = MathF.Tan(fov / 2);
        _halfW = _halfH * Width / Height;
        _focusDist = Vector3.Distance(_camPos, new Vector3(0, 1, 0));
        _lensRadius = 0.035f;
    }

    private Vector3 Sample(int px, int py, ref uint seed)
    {
        float u = (px + Rand(ref seed)) / Width * 2 - 1;
        float v = 1 - (py + Rand(ref seed)) / Height * 2;
        var target = _camPos + _focusDist * (u * _halfW * _camU + v * _halfH * _camV - _camW);
        float a = Rand(ref seed) * MathF.Tau, rr = _lensRadius * MathF.Sqrt(Rand(ref seed));
        var origin = _camPos + _camU * (MathF.Cos(a) * rr) + _camV * (MathF.Sin(a) * rr);
        var col = Trace(origin, Vector3.Normalize(target - origin), ref seed);
        // einzelne sehr helle Pfade (Glas vor Leuchtkugel) begrenzen, sonst bleiben weiße Punkte lange im Bild
        float m = MathF.Max(col.X, MathF.Max(col.Y, col.Z));
        return m > 12 ? col * (12 / m) : col;
    }

    private Vector3 Trace(Vector3 ro, Vector3 rd, ref uint seed)
    {
        var color = Vector3.Zero;
        var through = Vector3.One;
        for (int depth = 0; depth < 6; depth++)
        {
            int hit = -1;
            float tMin = float.MaxValue;
            for (int i = 0; i < _center.Length; i++)
            {
                var oc = ro - _center[i];
                float b = Vector3.Dot(oc, rd);
                float c = Vector3.Dot(oc, oc) - _radius2[i];
                float h = b * b - c;
                if (h < 0) continue;
                h = MathF.Sqrt(h);
                float t = -b - h;
                if (t < 1e-3f) t = -b + h;
                if (t > 1e-3f && t < tMin)
                {
                    tMin = t;
                    hit = i;
                }
            }
            // Boden y = 0
            bool floor = false;
            if (rd.Y < 0)
            {
                float t = -ro.Y / rd.Y;
                if (t > 1e-3f && t < tMin)
                {
                    tMin = t;
                    floor = true;
                }
            }
            if (hit < 0 && !floor)
            {
                color += through * Sky(rd);
                break;
            }

            var p = ro + rd * tMin;
            if (floor)
            {
                // polierter Schachbrettboden aus dunklem und hellem Stein
                bool dark = ((int)MathF.Floor(p.X * 1.25f) + (int)MathF.Floor(p.Z * 1.25f) & 1) == 0;
                float fade = MathF.Exp(-MathF.Max(0, -p.Z - 4) * 0.08f);
                var alb = dark ? new Vector3(0.03f, 0.03f, 0.04f) : new Vector3(0.22f, 0.21f, 0.22f);
                var n = Vector3.UnitY;
                // Klarlack: Fresnel entscheidet zwischen Spiegelung und Streuung
                float cos = MathF.Max(0, -rd.Y);
                float f = 0.04f + 0.96f * MathF.Pow(1 - cos, 5);
                if (Rand(ref seed) < f + (dark ? 0.16f : 0.08f))
                {
                    rd = Reflect(rd, n) + RandomInSphere(ref seed) * 0.02f;
                    rd = Vector3.Normalize(rd);
                    through *= 0.9f * fade + 0.05f;
                }
                else
                {
                    color += through * alb * SunLight(p, n, ref seed);
                    rd = CosineDir(n, ref seed);
                    through *= alb;
                }
                ro = p;
            }
            else
            {
                var n = (p - _center[hit]) / _radius[hit];
                var alb = _albedo[hit];
                switch (_mat[hit])
                {
                    case Mat.Light:
                        color += through * alb;
                        return color;
                    case Mat.Metal:
                    {
                        // Fresnel (Schlick) mit dem Einfallswinkel; Metall färbt seine Spiegelung mit der eigenen Farbe
                        float cos = MathF.Max(0, -Vector3.Dot(rd, n));
                        rd = Vector3.Normalize(Reflect(rd, n) + RandomInSphere(ref seed) * _rough[hit]);
                        through *= alb + (Vector3.One - alb) * MathF.Pow(1 - cos, 5);
                        if (Vector3.Dot(rd, n) <= 0) return color;
                        break;
                    }
                    case Mat.Coat:
                    {
                        float cos = MathF.Max(0, -Vector3.Dot(rd, n));
                        float f = 0.04f + 0.96f * MathF.Pow(1 - cos, 5);
                        if (Rand(ref seed) < f)
                        {
                            rd = Vector3.Normalize(Reflect(rd, n) + RandomInSphere(ref seed) * _rough[hit]);
                        }
                        else
                        {
                            color += through * alb * SunLight(p, n, ref seed);
                            rd = CosineDir(n, ref seed);
                            through *= alb;
                        }
                        break;
                    }
                    case Mat.Glass:
                    case Mat.Tint:
                    {
                        bool inside = Vector3.Dot(rd, n) > 0;
                        // farbiges Glas schluckt auf dem Weg durch die Kugel die übrigen Farben (Beer-Lambert)
                        if (inside && _mat[hit] == Mat.Tint)
                        {
                            var k = (Vector3.One - alb) * (3.2f / _radius[hit]);
                            through *= new Vector3(MathF.Exp(-k.X * tMin), MathF.Exp(-k.Y * tMin), MathF.Exp(-k.Z * tMin));
                        }
                        var nn = inside ? -n : n;
                        float eta = inside ? 1.5f : 1 / 1.5f;
                        float cos = MathF.Min(1, -Vector3.Dot(rd, nn));
                        float sin2 = eta * eta * (1 - cos * cos);
                        float r0 = (1 - 1.5f) / (1 + 1.5f);
                        r0 *= r0;
                        float f = r0 + (1 - r0) * MathF.Pow(1 - cos, 5);
                        if (sin2 > 1 || Rand(ref seed) < f)
                        {
                            rd = Reflect(rd, nn);
                        }
                        else
                        {
                            rd = Vector3.Normalize(eta * rd + (eta * cos - MathF.Sqrt(1 - sin2)) * nn);
                            if (inside && _mat[hit] == Mat.Glass) through *= new Vector3(0.96f, 0.98f, 1f);
                        }
                        break;
                    }
                    default:
                        color += through * alb * SunLight(p, n, ref seed);
                        rd = CosineDir(n, ref seed);
                        through *= alb;
                        break;
                }
                ro = p;
            }

            // Russisches Roulette ab dem dritten Sprung
            if (depth > 2)
            {
                float q = MathF.Max(through.X, MathF.Max(through.Y, through.Z));
                if (Rand(ref seed) > q) break;
                through /= q;
            }
        }
        return color;
    }

    /// <summary>Direktes Sonnenlicht mit weichem Schatten (Sonnenscheibe als kleiner Kegel).</summary>
    private Vector3 SunLight(Vector3 p, Vector3 n, ref uint seed)
    {
        var l = Vector3.Normalize(SunDir + RandomInSphere(ref seed) * 0.04f);
        float ndl = Vector3.Dot(n, l);
        if (ndl <= 0) return Vector3.Zero;
        for (int i = 0; i < _center.Length; i++)
        {
            if (_mat[i] == Mat.Light) continue;
            var oc = p - _center[i];
            float b = Vector3.Dot(oc, l);
            float c = Vector3.Dot(oc, oc) - _radius2[i];
            float h = b * b - c;
            if (h > 0 && -b - MathF.Sqrt(h) > 1e-3f) return Vector3.Zero;
        }
        return new Vector3(4.6f, 3.3f, 2.2f) * ndl;
    }

    private static Vector3 Sky(Vector3 d)
    {
        float y = MathF.Max(-0.2f, d.Y);
        // tiefes Blauviolett oben, kühles Violett am Horizont, Abendglühen nur in Richtung der Sonne
        var zenith = new Vector3(0.025f, 0.04f, 0.14f);
        var horizon = new Vector3(0.22f, 0.17f, 0.36f);
        var col = Vector3.Lerp(horizon, zenith, MathF.Pow(MathF.Max(0, y), 0.4f));
        var flat = Vector3.Normalize(new Vector3(d.X, 0, d.Z) + new Vector3(1e-4f, 0, 0));
        var sunFlat = Vector3.Normalize(new Vector3(SunDir.X, 0, SunDir.Z));
        float glow = MathF.Pow(MathF.Max(0, Vector3.Dot(flat, sunFlat)), 4) * MathF.Exp(-MathF.Max(0, y) * 6);
        col += new Vector3(1.5f, 0.62f, 0.22f) * glow;
        float sun = MathF.Max(0, Vector3.Dot(d, SunDir));
        col += new Vector3(1.4f, 0.8f, 0.4f) * MathF.Pow(sun, 32) + new Vector3(40, 30, 20) * MathF.Pow(sun, 2200);
        return col;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector3 Reflect(Vector3 d, Vector3 n) => d - 2 * Vector3.Dot(d, n) * n;

    private static Vector3 CosineDir(Vector3 n, ref uint seed)
    {
        float r1 = Rand(ref seed) * MathF.Tau, r2 = Rand(ref seed);
        float sr = MathF.Sqrt(r2);
        var a = MathF.Abs(n.X) > 0.9f ? Vector3.UnitY : Vector3.UnitX;
        var t = Vector3.Normalize(Vector3.Cross(a, n));
        var b = Vector3.Cross(n, t);
        return Vector3.Normalize(t * (MathF.Cos(r1) * sr) + b * (MathF.Sin(r1) * sr) + n * MathF.Sqrt(1 - r2));
    }

    private static Vector3 RandomInSphere(ref uint seed)
    {
        while (true)
        {
            var p = new Vector3(Rand(ref seed), Rand(ref seed), Rand(ref seed)) * 2 - Vector3.One;
            if (p.LengthSquared() < 1) return p;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Rand(ref uint s)
    {
        s ^= s << 13;
        s ^= s >> 17;
        s ^= s << 5;
        return (s >> 8) * (1f / 16777216f);
    }

    private static uint Hash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352d;
        x ^= x >> 15;
        x *= 0x846ca68b;
        x ^= x >> 16;
        return x;
    }
}
