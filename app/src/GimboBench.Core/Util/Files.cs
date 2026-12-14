namespace GimboBench.Core.Util;

public static class Files
{
    /// <summary>Ersetzt eine Datei so, dass nach Stromausfall oder Bluescreen entweder die alte oder die neue ganz da ist:
    /// erst vollständig auf die Platte schreiben (Flush), dann umbenennen. Ohne Flush kann NTFS die Umbenennung vor den Daten sichern.</summary>
    public static void ReplaceDurably(string file, string text)
    {
        var tmp = file + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(System.Text.Encoding.UTF8.GetBytes(text));
            fs.Flush(true);
        }
        File.Move(tmp, file, true);
    }
}
