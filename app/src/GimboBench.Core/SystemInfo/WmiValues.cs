using Microsoft.Win32;

namespace GimboBench.Core.SystemInfo;

/// <summary>Gemeinsam für Machine und SystemDetails: WMI-Werte lesen und den Windows-Namen bilden (sonst liefen die beiden Stellen auseinander).</summary>
internal static class WmiValues
{
    public const string WindowsKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    public static string Str(object? o) => o?.ToString()?.Trim() ?? "";

    public static int Int(object? o) => o is null ? 0 : int.TryParse(o.ToString(), out var v) ? v : 0;

    public static long Long(object? o) => o is null ? 0 : long.TryParse(o.ToString(), out var v) ? v : 0;

    /// <summary>Name und Build aus der Registry; Windows 11 steht dort noch als „Windows 10“, erkennbar erst am Build ab 22000.</summary>
    public static (string Name, string Build) WindowsName()
    {
        var name = Registry.GetValue(WindowsKey, "ProductName", "") as string ?? "Windows";
        var build = Registry.GetValue(WindowsKey, "CurrentBuildNumber", "") as string ?? "";
        if (int.TryParse(build, out var b) && b >= 22000) name = name.Replace("Windows 10", "Windows 11");
        return (name, build);
    }
}
