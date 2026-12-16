using System.Text.RegularExpressions;

namespace GimboBench.Core.Util;

/// <summary>Eine Fehlerbehebung: Bereich (das Abzeichen im Changelog) und Text.</summary>
public sealed record ChangelogFix(string Area, string Text);

/// <summary>Eine Version im Changelog: Hauptpunkte und Fehlerbehebungen.</summary>
public sealed record ChangelogEntry(string Version, string[] Points, ChangelogFix[] Fixes)
{
    public string Teaser => Points.Length > 0 ? Points[0] : "";
    public bool HasFixes => Fixes.Length > 0;
    public string FixesTitle => L.T(Fixes.Length == 1 ? "1 Fehlerbehebung" : $"{Fixes.Length} Fehlerbehebungen", Fixes.Length == 1 ? "1 fix" : $"{Fixes.Length} fixes");
}

/// <summary>Liest CHANGELOG.md (in die App eingebaut, damit jede Version auch offline lesbar bleibt) und die Punkte aus Release-Notizen. Wie Gimbo Wall ChangelogNotes.</summary>
public static partial class Changelog
{
    public static List<ChangelogEntry> Parse(string markdown)
    {
        var entries = new List<ChangelogEntry>();
        string? version = null;
        List<string> points = [];
        List<ChangelogFix> fixes = [];
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                version = line[3..].Trim();
            }
            else if (version is null) continue;
            else if (line.StartsWith("- ", StringComparison.Ordinal))
                points.Add(Clean(line[2..]));
            // Fehlerzeilen: „| <picture>…alt="Bereich"…</picture> | Text |“; Kopf- und Trennzeile haben kein Abzeichen.
            else if (FixRow().Match(line) is { Success: true } row)
                fixes.Add(new ChangelogFix(row.Groups["area"].Value, Clean(row.Groups["text"].Value)));
        }
        Flush();
        return entries;

        void Flush()
        {
            if (version is not null) entries.Add(new ChangelogEntry(version, [.. points], [.. fixes]));
            points = [];
            fixes = [];
        }
    }

    /// <summary>Hauptpunkte („* “) aus dem deutschen oder englischen Teil der Release-Notizen.</summary>
    public static string[] ReleasePoints(string? body, bool german)
    {
        if (string.IsNullOrWhiteSpace(body)) return [];
        var (wanted, other) = german ? ("Deutsch", "English") : ("English", "Deutsch");
        var section = Regex.Match(body, $@"^#{{1,6}}[^\r\n]*\b{wanted}\b[^\r\n]*\r?\n(?<notes>.*?)(?=^#{{1,6}}[^\r\n]*\b{other}\b|\z)",
            RegexOptions.Singleline | RegexOptions.Multiline);
        var text = section.Success ? section.Groups["notes"].Value : body;
        return [.. text.Split('\n').Where(l => l.StartsWith("* ", StringComparison.Ordinal)).Select(l => Clean(l[2..])).Where(l => l.Length > 0)];
    }

    /// <summary>Markdown-Reste weg: Links, Fett, Code.</summary>
    public static string Clean(string line) =>
        Regex.Replace(line, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "").Trim();

    [GeneratedRegex(@"^\|\s*<picture>.*?alt=""(?<area>[^""]*)"".*?</picture>\s*\|(?<text>.*)\|\s*$")]
    private static partial Regex FixRow();
}
