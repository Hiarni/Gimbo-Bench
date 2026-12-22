using System.Globalization;

namespace GimboBench.Core.Util;

public enum UiLanguage
{
    Auto,
    German,
    English,
}

/// <summary>Zweisprachige Texte: <c>L.T("Deutsch", "English")</c>.</summary>
public static class L
{
    private static readonly CultureInfo DeCulture = CultureInfo.GetCultureInfo("de-AT");
    private static readonly CultureInfo EnCulture = CultureInfo.GetCultureInfo("en-GB");

    // Sprache des Systems beim Start merken: das Programm stellt die Thread-Kultur danach selbst um.
    public static readonly bool SystemGerman = DetectSystem();

    // Regionseinstellungen von Windows beim Start (Listentrennzeichen, Dezimalzeichen) für Dateien wie CSV, die Excel öffnet
    public static readonly CultureInfo Region = CultureInfo.CurrentCulture;

    public static bool German { get; private set; } = SystemGerman;

    public static CultureInfo Culture => German ? DeCulture : EnCulture;

    public static string T(string de, string en) => German ? de : en;

    /// <summary>Deutsche Zahl im Text für Englisch umschreiben: Dezimalkomma wird Punkt, Tausender-Leerzeichen wird Komma.</summary>
    public static string Dec(string de) => German ? de : System.Text.RegularExpressions.Regex.Replace(de.Replace(',', '.'), @"(?<=\d)[ \u00A0\u202F](?=\d{3}(?!\d))", ",");

    /// <summary>„de“ oder „en“ aus einem Aufruf (Hilfsprozess, --lang); sonst fallback.</summary>
    public static UiLanguage Parse(string? code, UiLanguage fallback) => code switch { "de" => UiLanguage.German, "en" => UiLanguage.English, _ => fallback };

    public static void Set(UiLanguage lang) => German = lang switch
    {
        UiLanguage.German => true,
        UiLanguage.English => false,
        _ => SystemGerman,
    };

    private static bool DetectSystem()
    {
        try { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("de", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }
}
