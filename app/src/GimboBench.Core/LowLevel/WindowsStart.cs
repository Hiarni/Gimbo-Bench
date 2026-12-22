using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace GimboBench.Core.LowLevel;

/// <summary>
/// Letztes Einschalten laut Systemprotokoll (Kernel-Boot, Ereignis 27): Windows schreibt es bei jedem Start, auch beim Schnellstart und nach
/// dem Ruhezustand, wo die Betriebszeit weiterläuft. Ohne Adminrechte lesbar.
/// </summary>
internal static class WindowsStart
{
    /// <summary>UTC; null, wenn das Protokoll nichts hergibt. Einmal je Programmlauf.</summary>
    public static readonly Lazy<DateTime?> Last = new(Read);

    private static DateTime? Read()
    {
        nint query = 0, ev = 0;
        try
        {
            query = EvtQuery(0, "System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27]]", 0x1 | 0x200); // Kanal, neueste zuerst
            if (query == 0 || !EvtNext(query, 1, out ev, 2000, 0, out _)) return null;
            var xml = new char[8192];
            if (!EvtRender(0, ev, 1, xml.Length * 2, xml, out int bytes, out _)) return null;
            var m = Regex.Match(new string(xml, 0, bytes / 2), "SystemTime=['\"]([^'\"]+)['\"]");
            return m.Success && DateTime.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t) ? t : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (ev != 0) EvtClose(ev);
            if (query != 0) EvtClose(query);
        }
    }

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint EvtQuery(nint session, string path, string query, int flags);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtNext(nint results, int size, out nint ev, int timeout, int flags, out int returned);

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EvtRender(nint context, nint ev, int flags, int bufferBytes, [Out] char[] buffer, out int usedBytes, out int properties);

    [DllImport("wevtapi.dll")]
    private static extern bool EvtClose(nint handle);
}
