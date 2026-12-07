using System.Runtime.CompilerServices;
using Vortice.Direct3D11;

namespace GimboBench.Gpu;

/// <summary>Kleine Hilfen für Konstantenpuffer der Rechentests.</summary>
internal static class Gfx
{
    public static ID3D11Buffer Constants<T>(ID3D11Device d) where T : unmanaged =>
        d.CreateBuffer(new BufferDescription((uint)((Unsafe.SizeOf<T>() + 15) / 16 * 16), BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write));

    public static unsafe void Upload<T>(ID3D11DeviceContext c, ID3D11Buffer b, in T value) where T : unmanaged
    {
        var m = c.Map(b, 0, MapMode.WriteDiscard, Vortice.Direct3D11.MapFlags.None);
        Unsafe.Write((void*)m.DataPointer, value);
        c.Unmap(b, 0);
    }
}
