using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace GimboBench.App.Services;

/// <summary>
/// Installierte Fassung (Setup, pro Benutzer oder für alle): Eintrag unter „Apps“ aktuell halten und beim Deinstallieren aufräumen.
/// Die portable Fassung (ZIP) hat keinen solchen Eintrag.
/// </summary>
public static class InstallInfo
{
    /// <summary>AppId des Setups (installer\GimboBench.iss); Inno Setup hängt „_is1“ an.</summary>
    public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{1474532A-E10D-40DC-8490-9DE6FEB237C1}_is1";

    /// <summary>Der Eintrag dieser Installation: pro Benutzer (HKCU) oder für alle (HKLM), nur wenn er auf den Ordner dieser EXE zeigt.</summary>
    private static RegistryKey? Find(string exePath, bool writable)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                var k = root.OpenSubKey(UninstallKey, writable);
                if (k?.GetValue("InstallLocation") is string dir && dir.Length > 0 && exePath.Length > 0 &&
                    string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetDirectoryName(Path.GetFullPath(exePath))?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return k;
                k?.Dispose();
            }
            catch
            {
                // nächster Ort
            }
        }
        return null;
    }

    /// <summary>Läuft diese EXE aus dem Ordner, den das Setup eingetragen hat?</summary>
    public static bool IsInstalled(string exePath)
    {
        using var k = Find(exePath, false);
        return k != null;
    }

    /// <summary>
    /// Nach einem Update aus dem Programm heraus (tauscht nur die EXE) die Version unter „Apps“ nachziehen,
    /// damit Windows und später winget den richtigen Stand sehen.
    /// </summary>
    public static void RefreshVersion(string exePath, string version)
    {
        try
        {
            using var k = Find(exePath, true);
            if (k == null || (k.GetValue("DisplayVersion") as string) == version) return;
            k.SetValue("DisplayVersion", version);
            k.SetValue("DisplayName", "Gimbo Bench");
        }
        catch
        {
            // ohne Nachtrag weiter (z. B. Installation für alle Benutzer ohne Administratorrechte)
        }
    }

    /// <summary>
    /// Vom Deinstallieren aufgerufen (--deinstallieren): laufendes Gimbo Bench aus diesem Ordner beenden und den Autostart-Eintrag entfernen.
    /// Ergebnisse und Einstellungen bleiben für eine spätere Installation.
    /// </summary>
    public static void Cleanup(string exePath)
    {
        // nur der eigene Eintrag: eine portable Kopie mit Autostart soll ihn behalten
        try { if (Autostart.IsOn) Autostart.Set(false, false); } catch { }
        try
        {
            int self = Environment.ProcessId;
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exePath)))
            {
                using (p)
                {
                    try
                    {
                        if (p.Id == self || !string.Equals(p.MainModule?.FileName, exePath, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!p.CloseMainWindow() || !p.WaitForExit(5000)) p.Kill(true);
                        p.WaitForExit(5000);
                    }
                    catch
                    {
                        // anderer Benutzer oder schon beendet
                    }
                }
            }
        }
        catch
        {
            // weiter mit der Deinstallation
        }
    }
}
