using System.Globalization;

namespace GimboBench.Core.Util;

/// <summary>Zahlen und Größen in der Sprache der Oberfläche (Deutsch: 1 234,5; Englisch: 1,234.5).</summary>
public static class Fmt
{
    public static string N0(double v) => v.ToString("N0", L.Culture);

    /// <summary>a gegenüber b in Worten: „12 % schneller“, „gleich schnell“ (unter 0,5 %); leer ohne zwei Werte.</summary>
    public static string DeltaWords(double a, double b)
    {
        if (a <= 0 || b <= 0) return "";
        var d = (a / b - 1) * 100;
        if (Math.Abs(d) < 0.5) return L.T("gleich schnell", "equally fast");
        var n = Math.Abs(d).ToString(Math.Abs(d) < 10 ? "0.#" : "0", L.Culture);
        return d > 0 ? L.T($"{n} % schneller", $"{n} % faster") : L.T($"{n} % langsamer", $"{n} % slower");
    }

    /// <summary>1 = a besser, −1 = a schlechter, 0 = gleich (unter 0,5 %) oder nicht vergleichbar.</summary>
    public static int Tone(double a, double b) => a <= 0 || b <= 0 || Math.Abs(a / b - 1) < 0.005 ? 0 : a > b ? 1 : -1;

    public static string N1(double v) => v.ToString("N1", L.Culture);

    public static string N2(double v) => v.ToString("N2", L.Culture);

    /// <summary>Datum in der Sprache der App: „22.12.2026“ bzw. „22 Dec 2026“.</summary>
    public static string Day(DateTime d) => d.ToString(L.T("dd.MM.yyyy", "dd MMM yyyy"), L.Culture);

    /// <summary>Datum und Uhrzeit: „22.12.2026 · 14:05“.</summary>
    public static string DayTime(DateTime d) => d.ToString(L.T("dd.MM.yyyy · HH:mm", "dd MMM yyyy · HH:mm"), L.Culture);

    /// <summary>Drei gültige Stellen: 1,23 · 12,3 · 123 · 1 234.</summary>
    public static string Sig(double v)
    {
        var a = Math.Abs(v);
        if (a >= 100) return N0(v);
        if (a >= 10) return N1(v);
        return N2(v);
    }

    public static string Bytes(double bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        int u = 0;
        while (Math.Abs(bytes) >= 1024 && u < units.Length - 1)
        {
            bytes /= 1024;
            u++;
        }
        return (u == 0 ? N0(bytes) : Sig(bytes)) + " " + units[u];
    }

    public static string Duration(TimeSpan t)
    {
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        return $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>Punktzahl mit schmalem Tausendertrenner (12 345).</summary>
    public static string Score(double v) => v <= 0 ? "–" : Math.Round(v).ToString("N0", L.Culture);

    /// <summary>Datum aus WMI („20261014000000.000000+000“) als „ (14.10.2026)“ bzw. „ (14 Oct 2026)“, sonst leer.</summary>
    public static string WmiDate(string wmi) =>
        wmi.Length >= 8 && DateTime.TryParseExact(wmi[..8], "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? " (" + Day(d) + ")"
            : "";
}
