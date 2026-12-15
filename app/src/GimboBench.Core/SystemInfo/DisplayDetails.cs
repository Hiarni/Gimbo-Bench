using System.Runtime.InteropServices;
using GimboBench.Core.Util;
using Microsoft.Win32;

namespace GimboBench.Core.SystemInfo;

/// <summary>
/// Bildschirme im Detail: was Windows gerade ausgibt (Auflösung, Bildrate, Farbtiefe, HDR, Skalierung) und was der Monitor
/// selbst über seine Kenndaten (EDID) meldet (native Auflösung, HDR-Formate, Helligkeit, Farbraum, Bereich der variablen Bildrate).
/// Seriennummern werden nicht gelesen.
/// </summary>
public static class DisplayDetails
{
    public static List<InfoGroup> Read()
    {
        var list = new List<InfoGroup>();
        var targets = Targets();
        var dd = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        int n = 0;
        for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++, dd.Size = Marshal.SizeOf<DisplayDevice>())
        {
            if ((dd.StateFlags & 1) == 0) continue; // nicht am Desktop
            var mode = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
            if (!EnumDisplaySettings(dd.DeviceName, -1, ref mode)) continue;
            n++;
            var mon = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            string path = EnumDisplayDevices(dd.DeviceName, 0, ref mon, 1) ? mon.DeviceId ?? "" : "";
            var t = targets.FirstOrDefault(x => x.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            var edid = Edid.Parse(ReadEdid(path));
            bool primary = (dd.StateFlags & 4) != 0;

            var name = t?.Name is { Length: > 0 } tn ? tn : edid?.Name is { Length: > 0 } en ? en : mon.DeviceString;
            var g = new InfoGroup
            {
                Key = "display" + n,
                De = $"Bildschirm {n}",
                En = $"Display {n}",
                Headline = string.IsNullOrWhiteSpace(name) ? L.T($"Bildschirm {n}", $"Display {n}") : name.Trim(),
            };

            // --- was Windows ausgibt
            var refresh = t is { RefreshNum: > 0, RefreshDen: > 0 } ? (double)t.RefreshNum / t.RefreshDen : mode.DisplayFrequency;
            g.Add("Auflösung jetzt", "Current resolution", $"{mode.PelsWidth} × {mode.PelsHeight} · {Hz(refresh)}" + (primary ? L.T(" · Hauptbildschirm", " · primary") : ""));
            if (t != null) g.Add("Anschluss", "Connection", Output(t.Output));
            var (maxW, maxH, maxHz, count) = Modes(dd.DeviceName, mode.PelsWidth, mode.PelsHeight);
            if (maxHz > 0) g.Add("Höchste Bildrate bei dieser Auflösung", "Highest refresh rate at this resolution", $"{maxHz} Hz" + (maxHz > mode.DisplayFrequency + 1 ? L.T(" (nicht ausgenutzt)", " (not used)") : ""));
            if (maxW > 0) g.Add("Größte Auflösung", "Largest resolution", $"{maxW} × {maxH}", true);
            if (count > 0) g.Add("Anzeigemodi", "Display modes", L.T($"{count} Auflösungen", $"{count} resolutions"), true);
            if (t is { HasColor: true })
            {
                g.Add("Farbtiefe", "Color depth", L.T($"{t.Bits} Bit je Farbe", $"{t.Bits} bit per color") + (t.Encoding switch { 0 => " · RGB", 1 => " · YCbCr 4:4:4", 2 => " · YCbCr 4:2:2", 3 => " · YCbCr 4:2:0", 4 => " · ICtCp", _ => "" }));
                // ältere Windows melden nur „erweiterte Farbe möglich“, auch ohne HDR; dann zählt zusätzlich, was der Monitor selbst angibt
                bool hdrCapable = t.HdrSupported && (t.HdrExact || edid == null || edid.HdrFormats.Count > 0);
                g.Add("HDR", "HDR", t.HdrOn ? L.T("an", "on") : hdrCapable ? L.T("möglich, aber aus", "supported, but off") : L.T("nicht möglich", "not supported"));
                if (t.HdrOn && t.SdrWhite > 0) g.Add("SDR-Helligkeit im HDR-Betrieb", "SDR brightness in HDR mode", $"{t.SdrWhite:0} cd/m²", true);
            }
            var scale = Scale(mode.PositionX, mode.PositionY);
            if (scale > 0) g.Add("Skalierung", "Scaling", $"{scale} %");

            // --- was der Monitor über sich meldet
            if (edid != null)
            {
                if (edid.NativeW > 0) g.Add("Native Auflösung", "Native resolution", $"{edid.NativeW} × {edid.NativeH}");
                if (edid.VrrMin > 0 && edid.VrrMax > edid.VrrMin)
                    g.Add("Bildratenbereich (laut Monitor)", "Refresh range (as reported)", $"{edid.VrrMin}–{edid.VrrMax} Hz"
                        + (edid.FreeSync ? L.T(" · variable Bildrate (FreeSync)", " · variable refresh (FreeSync)") : "")
                        + (edid.HdmiVrr ? L.T(" · variable Bildrate (HDMI VRR)", " · variable refresh (HDMI VRR)") : ""));
                if (edid.HdrFormats.Count > 0) g.Add("HDR-Formate", "HDR formats", string.Join(" · ", edid.HdrFormats));
                if (edid.MaxNits > 0)
                    g.Add("Helligkeit (laut Monitor)", "Brightness (as reported)",
                        L.T($"bis {edid.MaxNits:0} cd/m²", $"up to {edid.MaxNits:0} cd/m²") + (edid.AvgNits > 0 && Math.Abs(edid.AvgNits - edid.MaxNits) > 1 ? L.T($" · Vollbild {edid.AvgNits:0} cd/m²", $" · full screen {edid.AvgNits:0} cd/m²") : ""));
                if (edid.Gamuts.Count > 0) g.Add("Farbräume", "Color spaces", string.Join(" · ", edid.Gamuts), true);
                if (edid.WidthCm > 0 && edid.HeightCm > 0)
                {
                    double inch = Math.Sqrt(edid.WidthCm * edid.WidthCm + edid.HeightCm * edid.HeightCm) / 2.54;
                    g.Add("Größe", "Size", $"{inch.ToString("0.#", L.Culture)}″ ({edid.WidthCm} × {edid.HeightCm} cm)");
                }
                if (edid.Maker.All(char.IsAsciiLetterUpper) && edid.Maker != "XXX" && edid.Product != 0)
                    g.Add("Hersteller / Modellnummer", "Maker / model code", $"{edid.Maker} · {edid.Product:X4}", true);
                if (edid.Year > 1990) g.Add("Baujahr", "Year of manufacture", edid.Week is > 0 and < 54 ? L.T($"{edid.Year} (KW {edid.Week})", $"{edid.Year} (week {edid.Week})") : edid.Year.ToString(), true);
                g.Add("EDID-Version", "EDID version", edid.Version, true);
            }
            list.Add(g);
        }
        return list;
    }

    /// <summary>Spieleinstellungen von Windows, die Bildrate und HDR betreffen (Einstellungen › Anzeige › Grafik).</summary>
    public static void WindowsGraphics(InfoGroup g)
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", null) is not string s) return;
        var map = s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).Where(p => p.Length == 2).ToDictionary(p => p[0].Trim(), p => p[1].Trim());
        string OnOff(string v) => v == "1" ? L.T("an", "on") : L.T("aus", "off");
        if (map.TryGetValue("SwapEffectUpgradeEnable", out var w)) g.Add("Optimierungen für Spiele im Fenstermodus", "Optimizations for windowed games", OnOff(w));
        if (map.TryGetValue("VRROptimizeEnable", out var v)) g.Add("Variable Aktualisierungsrate (Windows)", "Variable refresh rate (Windows)", OnOff(v));
        if (map.TryGetValue("AutoHDREnable", out var h)) g.Add("Auto HDR", "Auto HDR", OnOff(h));
    }

    private static string Hz(double hz) => (Math.Abs(hz - Math.Round(hz)) < 0.05 ? Math.Round(hz).ToString("0") : hz.ToString("0.00", L.Culture)) + " Hz";

    private static string Output(int tech) => tech switch
    {
        0 => "VGA",
        4 => "DVI",
        5 => "HDMI",
        6 => "LVDS",
        10 => "DisplayPort",
        11 => L.T("DisplayPort (eingebaut)", "DisplayPort (built-in)"),
        15 => "Miracast",
        16 => L.T("indirekt (z. B. USB)", "indirect (e.g. USB)"),
        int.MinValue => L.T("eingebaut", "built-in"),
        _ => L.T("unbekannt", "unknown"),
    };

    private static (int W, int H, int Hz, int Count) Modes(string device, int curW, int curH)
    {
        int maxW = 0, maxH = 0, maxHz = 0;
        var sizes = new HashSet<(int, int)>();
        var m = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        for (int i = 0; EnumDisplaySettings(device, i, ref m); i++)
        {
            sizes.Add((m.PelsWidth, m.PelsHeight));
            if ((long)m.PelsWidth * m.PelsHeight > (long)maxW * maxH)
            {
                maxW = m.PelsWidth;
                maxH = m.PelsHeight;
            }
            if (m.PelsWidth == curW && m.PelsHeight == curH) maxHz = Math.Max(maxHz, m.DisplayFrequency);
        }
        return (maxW, maxH, maxHz, sizes.Count);
    }

    private static int Scale(int x, int y)
    {
        try
        {
            var mon = MonitorFromPoint(new Point { X = x + 1, Y = y + 1 }, 2);
            return mon != 0 && GetDpiForMonitor(mon, 0, out var dpi, out _) == 0 ? (int)Math.Round(dpi * 100 / 96.0) : 0;
        }
        catch
        {
            return 0;
        }
    }

    private static byte[]? ReadEdid(string devicePath)
    {
        // \\?\DISPLAY#MSI3CB1#5&2d4c3a2a&0&UID4357#{e6f07b5f-…} → Enum\DISPLAY\MSI3CB1\5&2d4c3a2a&0&UID4357
        var p = devicePath.Split('#');
        if (p.Length < 3) return null;
        try
        {
            return Registry.GetValue($@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\DISPLAY\{p[1]}\{p[2]}\Device Parameters", "EDID", null) as byte[];
        }
        catch
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- Windows-Anzeigepfade (Bildrate genau, HDR, Farbtiefe)

    private sealed record Target(string Path, string Name, int Output, uint RefreshNum, uint RefreshDen)
    {
        public bool HasColor { get; set; }
        public bool HdrSupported { get; set; }
        public bool HdrOn { get; set; }
        public bool HdrExact { get; set; }
        public int Encoding { get; set; }
        public uint Bits { get; set; }
        public double SdrWhite { get; set; }
    }

    private static List<Target> Targets()
    {
        var list = new List<Target>();
        try
        {
            if (GetDisplayConfigBufferSizes(2, out var np, out var nm) != 0) return list;
            var paths = new PathInfo[np];
            var modes = new byte[nm * 64];
            if (QueryDisplayConfig(2, ref np, paths, ref nm, modes, 0) != 0) return list;
            for (int i = 0; i < np; i++)
            {
                var tg = paths[i].Target;
                var name = new TargetName { Header = new Header { Type = 2, Size = (uint)Marshal.SizeOf<TargetName>(), Adapter = tg.Adapter, Id = tg.Id } };
                if (DisplayConfigGetDeviceInfo(ref name) != 0) continue;
                var t = new Target(name.DevicePath ?? "", name.FriendlyName ?? "", tg.Output, tg.RefreshNum, tg.RefreshDen);
                // Windows 11 24H2 und neuer: HDR-Fähigkeit und aktiver Modus direkt (auch für eingebaute Laptop-Bildschirme ohne HDR-Angabe im EDID)
                var color2 = new ColorInfo2 { Header = new Header { Type = 15, Size = (uint)Marshal.SizeOf<ColorInfo2>(), Adapter = tg.Adapter, Id = tg.Id } };
                var color = new ColorInfo { Header = new Header { Type = 9, Size = (uint)Marshal.SizeOf<ColorInfo>(), Adapter = tg.Adapter, Id = tg.Id } };
                if (DisplayConfigGetDeviceInfo(ref color2) == 0)
                {
                    t.HasColor = t.HdrExact = true;
                    t.HdrSupported = (color2.Value & 0x10) != 0; // highDynamicRangeSupported
                    t.HdrOn = color2.ActiveMode == 2;           // DISPLAYCONFIG_ADVANCED_COLOR_MODE_HDR
                    t.Encoding = color2.Encoding;
                    t.Bits = color2.Bits;
                }
                else if (DisplayConfigGetDeviceInfo(ref color) == 0)
                {
                    t.HasColor = true;
                    t.HdrSupported = (color.Value & 1) != 0;
                    // Bit 2: Windows 11 schaltet „erweiterte Farbe“ auch für die Farbverwaltung von SDR-Bildschirmen ein; das ist kein HDR
                    t.HdrOn = (color.Value & 2) != 0 && (color.Value & 4) == 0;
                    t.Encoding = color.Encoding;
                    t.Bits = color.Bits;
                }
                var white = new SdrWhite { Header = new Header { Type = 11, Size = (uint)Marshal.SizeOf<SdrWhite>(), Adapter = tg.Adapter, Id = tg.Id } };
                if (t.HdrOn && DisplayConfigGetDeviceInfo(ref white) == 0) t.SdrWhite = white.Level / 1000.0 * 80;
                list.Add(t);
            }
        }
        catch
        {
            // ältere Windows-Version oder Fernsitzung
        }
        return list;
    }

    // ---------------------------------------------------------------- EDID (Kenndaten des Monitors)

    internal sealed class Edid
    {
        public string Maker = "";
        public int Product;
        public int Week, Year;
        public string Version = "";
        public int WidthCm, HeightCm;
        public int NativeW, NativeH;
        public int VrrMin, VrrMax;
        public bool FreeSync, HdmiVrr;
        public string Name = "";
        public List<string> HdrFormats = [];
        public double MaxNits, AvgNits;
        public List<string> Gamuts = [];

        public static Edid? Parse(byte[]? b)
        {
            if (b is not { Length: >= 128 } || b[0] != 0 || b[1] != 0xFF || b[7] != 0) return null;
            var e = new Edid();
            int id = b[8] << 8 | b[9];
            e.Maker = new string([(char)('A' - 1 + (id >> 10 & 31)), (char)('A' - 1 + (id >> 5 & 31)), (char)('A' - 1 + (id & 31))]);
            e.Product = b[10] | b[11] << 8;
            e.Week = b[16];
            e.Year = b[17] + 1990;
            e.Version = $"{b[18]}.{b[19]}";
            e.WidthCm = b[21];
            e.HeightCm = b[22];
            for (int d = 54; d <= 108; d += 18)
            {
                if (b[d] != 0 || b[d + 1] != 0)
                {
                    // Detailliertes Timing: das erste ist die bevorzugte (native) Auflösung
                    if (e.NativeW > 0) continue;
                    int ha = b[d + 2] | (b[d + 4] & 0xF0) << 4;
                    int va = b[d + 5] | (b[d + 7] & 0xF0) << 4;
                    e.NativeW = ha;
                    e.NativeH = va;
                    continue;
                }
                switch (b[d + 3])
                {
                    case 0xFD: // Grenzen der Bildrate
                        e.VrrMin = b[d + 5] + ((b[d + 4] & 1) != 0 ? 255 : 0);
                        e.VrrMax = b[d + 6] + ((b[d + 4] & 2) != 0 ? 255 : 0);
                        break;
                    case 0xFC: // Modellname
                        e.Name = System.Text.Encoding.ASCII.GetString(b, d + 5, 13).Split('\n')[0].Trim();
                        break;
                }
            }
            // Erweiterungsblöcke (CTA-861: HDR, Farbräume, Herstellerblöcke)
            for (int x = 1; x <= b[126] && (x + 1) * 128 <= b.Length; x++)
            {
                int o = x * 128;
                if (b[o] != 0x02 || b[o + 2] < 4) continue;
                int end = o + b[o + 2];
                for (int p = o + 4; p < end && p < o + 127;)
                {
                    int tag = b[p] >> 5, len = b[p] & 31;
                    if (p + len >= o + 128) break;
                    if (tag == 7 && len >= 2)
                    {
                        int ext = b[p + 1];
                        if (ext == 6) // HDR-Kenndaten
                        {
                            int eotf = b[p + 2];
                            if ((eotf & 4) != 0) e.HdrFormats.Add("HDR10 (PQ)");
                            if ((eotf & 8) != 0) e.HdrFormats.Add("HLG");
                            if (len >= 4 && b[p + 4] > 0) e.MaxNits = 50 * Math.Pow(2, b[p + 4] / 32.0);
                            if (len >= 5 && b[p + 5] > 0) e.AvgNits = 50 * Math.Pow(2, b[p + 5] / 32.0);
                        }
                        else if (ext == 5) // Farbräume
                        {
                            int c = b[p + 2];
                            if ((c & 0x80) != 0) e.Gamuts.Add("BT.2020 RGB");
                            if ((c & 0x40) != 0) e.Gamuts.Add("BT.2020 YCC");
                            if ((c & 0x10) != 0) e.Gamuts.Add("opRGB");
                            if (len >= 3 && (b[p + 3] & 0x80) != 0) e.Gamuts.Add("DCI-P3");
                        }
                    }
                    else if (tag == 3 && len >= 3)
                    {
                        int oui = b[p + 1] | b[p + 2] << 8 | b[p + 3] << 16;
                        if (oui == 0x00001A)
                        {
                            // AMD-Block (FreeSync): nach der Kennung Version (zwei Byte), dann kleinste und größte Bildrate
                            e.FreeSync = true;
                            if (len >= 7 && e.VrrMin == 0 && b[p + 6] > 0 && b[p + 7] > b[p + 6])
                            {
                                e.VrrMin = b[p + 6];
                                e.VrrMax = b[p + 7];
                            }
                        }
                        else if (oui == 0xC45DD8 && len >= 9)
                        {
                            // HDMI-Forum-Block (ab dem Kopfbyte gezählt): VRRmin in Byte 9, Bits 5–0 (wie drm_edid.c); Byte 8 trägt ALLM und Co.
                            int vmin = b[p + 9] & 0x3F;
                            if (vmin > 0) e.HdmiVrr = true;
                        }
                    }
                    p += len + 1;
                }
            }
            if (e.HdrFormats.Count > 0) e.HdrFormats.Insert(0, "SDR");
            return e;
        }
    }

    // ---------------------------------------------------------------- Windows-Schnittstellen

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields;
        public int PositionX, PositionY, DisplayOrientation, DisplayFixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint Low;
        public int High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SourceInfo
    {
        public Luid Adapter;
        public uint Id, ModeIdx, Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TargetInfo
    {
        public Luid Adapter;
        public uint Id, ModeIdx;
        public int Output, Rotation, Scaling;
        public uint RefreshNum, RefreshDen;
        public int ScanLine;
        public int Available;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public SourceInfo Source;
        public TargetInfo Target;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public int Type;
        public uint Size;
        public Luid Adapter;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public Header Header;
        public uint Flags;
        public int Output;
        public ushort EdidMaker, EdidProduct;
        public uint Connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string FriendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ColorInfo
    {
        public Header Header;
        public uint Value;
        public int Encoding;
        public uint Bits;
    }

    /// <summary>DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2 (wingdi.h, SDK 10.0.26100): Bit 4 HDR möglich, Modus 0 SDR, 1 WCG, 2 HDR.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ColorInfo2
    {
        public Header Header;
        public uint Value;
        public int Encoding;
        public uint Bits;
        public int ActiveMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SdrWhite
    {
        public Header Header;
        public uint Level;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice dd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string device, int mode, ref DevMode dm);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] pathArray, ref uint modes, [Out] byte[] modeArray, nint topology);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetName info);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref ColorInfo info);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref SdrWhite info);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref ColorInfo2 info);
}
