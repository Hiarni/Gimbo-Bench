using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using GimboBench.Core.Util;

namespace GimboBench.Core.LowLevel;

/// <summary>
/// Zugang zum Treiber PawnIO (pawnio.eu): lädt ein signiertes Modul und ruft dessen Funktionen auf.
/// Spricht den Treiber direkt über DeviceIoControl an (keine fremde DLL nötig). Braucht Administratorrechte.
/// Gelesen wird fast nur; geschrieben wird allein, was das Lesen braucht: die Seitenwahl auf dem Speicher-Bus (Spd, danach wieder
/// zurück) und der Befehl an den Steuerchip, seine Werte-Tabelle aufzufrischen (AmdZen). Keine Register des Prozessors.
/// </summary>
public sealed class PawnIo : IDisposable
{
    private const uint IoctlLoad = (41394u << 16) | (0x821 << 2);
    private const uint IoctlExecute = (41394u << 16) | (0x841 << 2);

    private readonly SafeFileHandle _h;

    private PawnIo(SafeFileHandle h) => _h = h;

    /// <summary>Installierte Version (z. B. „2.2.0“) oder null, wenn PawnIO fehlt.</summary>
    public static string? InstalledVersion()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var k = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
                if (k?.GetValue("DisplayVersion") is string v && v.Length > 0) return v.EndsWith(".0") && v.Count(c => c == '.') == 3 ? v[..^2] : v;
            }
            catch
            {
                // nächste Ansicht
            }
        }
        return null;
    }

    /// <summary>Öffnet den Treiber und lädt das eingebettete Modul (z. B. „AMDFamily17“).</summary>
    public static PawnIo Open(string module)
    {
        SafeFileHandle? h = null;
        int err = 0;
        foreach (var path in new[] { @"\\?\GLOBALROOT\Device\PawnIO", @"\\.\PawnIO" })
        {
            h = CreateFile(path, 0xC0000000, 3, 0, 3, 0, 0);
            if (!h.IsInvalid) break;
            err = Marshal.GetLastWin32Error();
            h.Dispose();
            h = null;
        }
        if (h is null) throw new Win32Exception(err, $"PawnIO: {new Win32Exception(err).Message} ({err})");
        var io = new PawnIo(h);
        try
        {
            using var s = typeof(PawnIo).Assembly.GetManifestResourceStream($"PawnIO.{module}.bin")
                          ?? throw new FileNotFoundException(module);
            var blob = new byte[s.Length];
            s.ReadExactly(blob);
            if (!DeviceIoControl(h, IoctlLoad, blob, blob.Length, null, 0, out _, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"PawnIO {module}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
            return io;
        }
        catch
        {
            io.Dispose();
            throw;
        }
    }

    /// <summary>Ruft eine Modulfunktion auf (z. B. „ioctl_read_smn“) und gibt <paramref name="outCount"/> Werte zurück.</summary>
    public ulong[] Execute(string name, ulong[] input, int outCount)
    {
        var inBuf = new byte[32 + input.Length * 8];
        var nameBytes = System.Text.Encoding.ASCII.GetBytes(name);
        if (nameBytes.Length > 31) throw new ArgumentException(name);
        nameBytes.CopyTo(inBuf, 0);
        for (int i = 0; i < input.Length; i++) BitConverter.TryWriteBytes(inBuf.AsSpan(32 + i * 8), input[i]);
        // Die Module prüfen die Größen genau: ohne Ausgabe auch keinen Puffer übergeben
        var outBuf = outCount > 0 ? new byte[outCount * 8] : null;
        if (!DeviceIoControl(_h, IoctlExecute, inBuf, inBuf.Length, outBuf, outBuf?.Length ?? 0, out int got, 0))
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"{name}: {new Win32Exception(Marshal.GetLastWin32Error()).Message}");
        var res = new ulong[Math.Min(outCount, got / 8)];
        for (int i = 0; i < res.Length; i++) res[i] = BitConverter.ToUInt64(outBuf!, i * 8);
        return res;
    }

    public void Dispose() => _h.Dispose();

    /// <summary>
    /// Gemeinsame Sperre mit anderen Hardware-Programmen (gleicher Name, den sie auch nutzen), damit nie zwei gleichzeitig
    /// über denselben Bus oder dasselbe Postfach sprechen.
    /// </summary>
    public static T Locked<T>(string mutexName, Func<T> work)
    {
        using var m = new Mutex(false, mutexName);
        bool own = false;
        try
        {
            try
            {
                own = m.WaitOne(TimeSpan.FromSeconds(5));
            }
            catch (AbandonedMutexException)
            {
                own = true;
            }
            if (!own) throw new TimeoutException(L.T("Ein anderes Hardware-Programm hält den Zugriff gerade fest.", "Another hardware tool is holding the access right now."));
            return work();
        }
        finally
        {
            if (own) m.ReleaseMutex();
        }
    }

    public const string PciMutex = @"Global\Access_PCI";

    /// <summary>AMD-SMN-Register lesen (Modul AMDFamily17), unter der gemeinsamen PCI-Sperre.</summary>
    public uint Smn(uint addr) => Locked(PciMutex, () => (uint)Execute("ioctl_read_smn", [addr], 1)[0]);
    public const string SmbusMutex = @"Global\Access_SMBUS.HTP.Method";

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[]? inBuf, int inSize, byte[]? outBuf, int outSize, out int returned, nint overlapped);
}
