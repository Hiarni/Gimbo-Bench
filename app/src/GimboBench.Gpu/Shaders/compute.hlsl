// Gimbo Bench · Rechentests auf der Grafikkarte

cbuffer Params : register(b0)
{
    uint Count;      // Anzahl Elemente
    uint Rounds;     // Schleifen je Thread
    uint Seed;
    uint Pattern;
};

RWStructuredBuffer<float4> OutF : register(u0);
RWStructuredBuffer<uint4> Dst : register(u1);
StructuredBuffer<uint4> Src : register(t0);
RWStructuredBuffer<uint> OutU : register(u2);
RWStructuredBuffer<uint> Errors : register(u3);
StructuredBuffer<uint> Ref : register(t1);

// ---------------------------------------------------------------- Rechenleistung (FP32, Multiplizieren-Addieren)
// 8 unabhängige Ketten je Thread (genug, um die Rechenwerke auszulasten), je Schritt 8 × 4 FMA = 64 FLOP

[numthreads(256, 1, 1)]
void CSFlops(uint3 id : SV_DispatchThreadID)
{
    float4 a0 = id.x * 1e-7 + float4(0.1, 0.2, 0.3, 0.4);
    float4 a1 = a0 + 0.01, a2 = a0 + 0.02, a3 = a0 + 0.03, a4 = a0 + 0.04, a5 = a0 + 0.05, a6 = a0 + 0.06, a7 = a0 + 0.07;
    const float4 m = 0.9999;
    const float4 c = 0.0001;
    [loop]
    for (uint i = 0; i < Rounds; i++)
    {
        [unroll]
        for (uint k = 0; k < 16; k++)
        {
            a0 = mad(a0, m, c); a1 = mad(a1, m, c); a2 = mad(a2, m, c); a3 = mad(a3, m, c);
            a4 = mad(a4, m, c); a5 = mad(a5, m, c); a6 = mad(a6, m, c); a7 = mad(a7, m, c);
        }
    }
    float4 s = a0 + a1 + a2 + a3 + a4 + a5 + a6 + a7;
    // fast nie wahr; verhindert, dass der Übersetzer die Rechnung weglässt
    if (s.x == 12345.678) OutF[id.x & 1023] = s;
}

// ---------------------------------------------------------------- Grafikspeicher: Kopieren (lesen + schreiben)

[numthreads(256, 1, 1)]
void CSCopy(uint3 id : SV_DispatchThreadID)
{
    uint i = id.x;
    [loop]
    for (uint k = 0; k < 4; k++, i += Count / 4)
        if (i < Count) Dst[i] = Src[i];
}

// ---------------------------------------------------------------- Fehler-Scan: prüfbare Ganzzahl-Ketten

uint Rotl(uint x, uint r) { return (x << r) | (x >> (32u - r)); }

uint Chain(uint i, uint seed, uint rounds)
{
    uint a = i * 0x9E3779B9u ^ seed;
    uint b = Rotl(a, 7) + 0x7F4A7C15u;
    uint c = a ^ 0x85EBCA6Bu;
    [loop]
    for (uint r = 0; r < rounds; r++)
    {
        a += b; c ^= a; c = Rotl(c, 16);
        b += c * 0x27D4EB2Fu; a ^= b; a = Rotl(a, 12);
        c += a; b ^= c; b = Rotl(b, 8);
        a = a * 0x165667B1u + c; c ^= a >> 15;
    }
    return a ^ b ^ c;
}

[numthreads(256, 1, 1)]
void CSChain(uint3 id : SV_DispatchThreadID)
{
    if (id.x < Count) OutU[id.x] = Chain(id.x, Seed, Rounds);
}

// zweiten Durchgang mit dem ersten vergleichen
[numthreads(256, 1, 1)]
void CSCompare(uint3 id : SV_DispatchThreadID)
{
    if (id.x < Count && OutU[id.x] != Ref[id.x]) InterlockedAdd(Errors[0], 1);
}

// ---------------------------------------------------------------- Grafikspeicher-Test: Muster schreiben und prüfen

uint PatternAt(uint i)
{
    switch (Pattern & 3)
    {
        case 0: return i * 0x9E3779B9u ^ Seed;
        case 1: return ~(i * 0x9E3779B9u ^ Seed);
        case 2: return 1u << ((i + Seed) & 31u);
        default:
        {
            uint x = i ^ Seed;
            x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
            return x;
        }
    }
}

[numthreads(256, 1, 1)]
void CSFill(uint3 id : SV_DispatchThreadID)
{
    if (id.x < Count) OutU[id.x] = PatternAt(id.x);
}

[numthreads(256, 1, 1)]
void CSVerify(uint3 id : SV_DispatchThreadID)
{
    if (id.x < Count && OutU[id.x] != PatternAt(id.x)) InterlockedAdd(Errors[0], 1);
}
