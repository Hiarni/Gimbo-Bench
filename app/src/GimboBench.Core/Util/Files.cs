namespace GimboBench.Core.Util;

public static class Files
{
    /// <summary>Absturzsicher ersetzen: erst mit Flush auf die Platte, dann umbenennen; ohne Flush kann NTFS die Umbenennung vor den Daten sichern.</summary>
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
