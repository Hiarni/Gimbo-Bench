using System.Diagnostics;
using System.Security;

namespace GimboBench.Core.LowLevel;

/// <summary>
/// Einmalige Freigabe für den Sensor-Helfer. Mit Adminrechten (eigener Prozess, „--install-sensors“) wird das Programm nach
/// „C:\Program Files\Gimbo Bench\Sensoren“ kopiert, wo nur Administratoren schreiben dürfen, und eine Windows-Aufgabe angelegt,
/// die genau diese Kopie mit höchsten Rechten startet. Die App startet die Aufgabe danach ohne Rückfrage.
/// Die Kopie im geschützten Ordner verhindert, dass ein anderes Programm die Aufgabe für eigene Zwecke missbraucht.
/// </summary>
public static class SensorSetup
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Gimbo Bench", "Sensoren");

    /// <summary>Hierhin entpackt der Helfer seine eingebauten DLLs (Variable der .NET-Laufzeit).</summary>
    public static string RuntimeFolder => Path.Combine(Folder, "Laufzeit");

    public const string ExtractVar = "DOTNET_BUNDLE_EXTRACT_BASE_DIR";

    private static string Marker => Path.Combine(Folder, "version.txt");

    public static string TaskName(string user) => $@"\Gimbo Bench\Sensoren ({Safe(user)})";

    private static string Safe(string s) => new(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray());

    /// <summary>Läuft die eigene Aufgabe noch im Benutzerkonto (alte Einrichtung)? Gesetzt von <see cref="IsInstalled"/>.
    /// Solche Aufgaben übernehmen die Umgebungsvariablen des Kontos und gehören aufgefrischt.</summary>
    public static bool OwnTaskIsOld { get; private set; }

    /// <summary>Startet die eigene Aufgabe den Helfer noch ohne den geschützten Entpackordner (bis 2.1.0)? Je Konto: ein anderes Konto kann die
    /// gemeinsame Kopie schon erneuert haben, die Version allein sagt es also nicht. Gesetzt von <see cref="IsInstalled"/>.</summary>
    public static bool OwnTaskIsUnprotected { get; private set; }

    /// <summary>Eingerichtet? (Aufgabe vorhanden und Kopie da.) Fragt die Aufgabenplanung ab, daher nicht im UI-Thread aufrufen.</summary>
    public static bool IsInstalled()
    {
        OwnTaskIsOld = OwnTaskIsUnprotected = false;
        if (!File.Exists(Marker)) return false;
        var (rc, xml) = Output("schtasks.exe", ["/query", "/tn", TaskName(Environment.UserName), "/xml"]);
        OwnTaskIsOld = rc == 0 && !xml.Contains("<UserId>S-1-5-18</UserId>", StringComparison.Ordinal);
        OwnTaskIsUnprotected = rc == 0 && !xml.Contains(ExtractVar, StringComparison.Ordinal);
        return rc == 0;
    }

    /// <summary>Auffrischen nötig: Kopie älter als diese App oder Aufgabe aus einer älteren Einrichtung. Eine neuere Kopie (aus einem
    /// anderen Konto mit neuerer App) gilt nicht als veraltet, sonst stufte das Auffrischen sie zurück.</summary>
    public static bool Outdated(string appVersion) =>
        OwnTaskIsOld || OwnTaskIsUnprotected || Older(InstalledVersion(), appVersion);

    /// <summary>Ist Version a älter als b? Mit Vorabstufe wie beim Update: 2.0.0-beta ist älter als 2.0.0.</summary>
    internal static bool Older(string? a, string? b) =>
        Util.AppUpdate.ParseVersion(a) is { } va && Util.AppUpdate.ParseVersion(b) is { } vb
        && Util.AppUpdate.IsNewer(vb, Util.AppUpdate.ParseStage(b), va, Util.AppUpdate.ParseStage(a));

    /// <summary>Version der eingerichteten Kopie (z. B. „1.2.2“), sonst null.</summary>
    public static string? InstalledVersion()
    {
        try { return File.Exists(Marker) ? File.ReadAllLines(Marker).FirstOrDefault()?.Trim() : null; } catch { return null; }
    }

    /// <summary>Startet den Helfer über die Aufgabe (ohne Adminabfrage). false, wenn die Aufgabe fehlt.</summary>
    public static bool StartHelper() => File.Exists(Marker) && Run("schtasks.exe", ["/run", "/tn", TaskName(Environment.UserName)]) == 0;

    /// <summary>Im Prozess mit Adminrechten: Kopie anlegen und Aufgabe für das angegebene Konto registrieren.</summary>
    public static void Install(string sourceExe, string version, string userSid, string userName)
    {
        // landet im SDDL der Aufgabe: nur eine gültige SID
        userSid = new System.Security.Principal.SecurityIdentifier(userSid).Value;
        // eine neuere Kopie (andere App eines anderen Kontos) bleibt; nur die Aufgabe dieses Kontos zeigt auf sie
        if (Older(version, InstalledVersion())
            && new[] { "Gimbo Bench Sensoren.exe", "GimboBench.exe" }.Select(n => Path.Combine(Folder, n)).FirstOrDefault(File.Exists) is { } newer)
        {
            CreateTask(newer, userSid, userName);
            return;
        }
        StopRunningHelpers();
        Directory.CreateDirectory(Folder);
        // alte Kopie entfernen (außer laufenden Dateien, die beim nächsten Mal weichen)
        foreach (var f in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories))
            try { File.Delete(f); } catch { }
        string dir = Path.GetDirectoryName(sourceExe)!;
        bool singleFile = !File.Exists(Path.Combine(dir, "GimboBench.Core.dll"));
        string target;
        if (singleFile)
        {
            target = Path.Combine(Folder, "Gimbo Bench Sensoren.exe");
            File.Copy(sourceExe, target, true);
        }
        else
        {
            // Entwicklungsstand: das ganze Ausgabeverzeichnis
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(dir, f);
                var to = Path.Combine(Folder, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(f, to, true);
            }
            target = Path.Combine(Folder, Path.GetFileName(sourceExe));
        }
        File.WriteAllLines(Marker, [version, DateTime.Now.ToString("o")]);
        CreateTask(target, userSid, userName);
    }

    private static void CreateTask(string target, string userSid, string userName)
    {
        var xml = TaskXml(target, userSid);
        // im geschützten Ordner, nicht in %TEMP%: dort könnte ein Programm des Kontos die Datei austauschen, bevor schtasks sie liest
        var tmp = Path.Combine(Folder, "task.xml");
        File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
        try
        {
            int rc = Run("schtasks.exe", ["/create", "/tn", TaskName(userName), "/xml", tmp, "/f"]);
            if (rc != 0) throw new InvalidOperationException($"schtasks {rc}");
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
        }
    }

    /// <summary>Aufruf zum Entfernen für dieses Konto: aus den Einstellungen und beim Deinstallieren gleich.</summary>
    public static string UninstallArgs => $"--uninstall-sensors --user \"{Environment.UserName}\"";

    /// <summary>Im Prozess mit Adminrechten: Aufgabe und Kopie wieder entfernen.</summary>
    public static void Uninstall(string userName)
    {
        Run("schtasks.exe", ["/delete", "/tn", TaskName(userName), "/f"]);
        // Nutzt ein anderes Windows-Konto den Helfer noch (eigene Aufgabe), bleibt die Kopie liegen
        if (OtherUsersTasks()) return;
        StopRunningHelpers();
        try
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            var parent = Path.GetDirectoryName(Folder)!;
            if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
            // was der Helfer als SYSTEM vor seinem Neustart entpackt hat. Nicht auch in Windows\Temp: dort darf jedes Konto Ordner anlegen und könnte
            // dem Löschen mit Adminrechten eine Verknüpfung unterschieben; der Rest dort ist harmlos
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var extracted = Path.Combine(win, "SystemTemp", ".net", "Gimbo Bench Sensoren");
            if (Directory.Exists(extracted)) Directory.Delete(extracted, true);
        }
        catch
        {
            // Reste fallen beim nächsten Neustart oder Entfernen weg
        }
    }

    /// <summary>Im Zweifel (Abfrage gescheitert oder hing) ja: dann bleibt die Programme-Kopie, die ein anderes Konto noch nutzen könnte.</summary>
    private static bool OtherUsersTasks() =>
        Output("schtasks.exe", ["/query", "/fo", "csv", "/nh"]) is var (rc, text) && (rc != 0 || text.Contains(@"\Gimbo Bench\", StringComparison.OrdinalIgnoreCase));

    private static void StopRunningHelpers()
    {
        // Der Helfer läuft als SYSTEM: ein Administrator darf ihn nur mit eingeschaltetem Debug-Recht beenden
        try { Process.EnterDebugMode(); } catch { }
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainModule?.FileName is { } f && f.StartsWith(Folder, StringComparison.OrdinalIgnoreCase))
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
            }
            catch
            {
            }
            finally
            {
                p.Dispose();
            }
        }
    }

    /// <summary>
    /// Aufgabe: startet nur auf Abruf als SYSTEM, ohne Zeitlimit, auch im Akkubetrieb. Nicht im Benutzerkonto: dessen Umgebungsvariablen
    /// (HKCU\Environment) darf jedes Programm des Kontos setzen und so eine DLL in den Helfer mit Adminrechten laden lassen.
    /// Das Konto selbst darf die Aufgabe lesen und starten (Sicherheitsbeschreibung), ändern dürfen sie nur Administratoren;
    /// seine SID steht im Argument, damit nur es sich mit dem Helfer verbinden darf.
    /// </summary>
    internal static string TaskXml(string exe, string sid) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo>
            <Author>Gimbo Bench</Author>
            <Description>Sensor-Helfer von Gimbo Bench: liest Prozessor-Temperatur, -Leistung und Laufwerkszustand, nur lesend. Wird von der App bei Bedarf gestartet und beendet sich selbst.</Description>
            <SecurityDescriptor>D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;{SecurityElement.Escape(sid)})</SecurityDescriptor>
          </RegistrationInfo>
          <Principals>
            <Principal id="Author">
              <UserId>S-1-5-18</UserId>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <AllowHardTerminate>true</AllowHardTerminate>
            <StartWhenAvailable>false</StartWhenAvailable>
            <AllowStartOnDemand>true</AllowStartOnDemand>
            <Enabled>true</Enabled>
            <Hidden>true</Hidden>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <Priority>4</Priority>
            <IdleSettings>
              <StopOnIdleEnd>false</StopOnIdleEnd>
              <RestartOnIdle>false</RestartOnIdle>
            </IdleSettings>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>{SecurityElement.Escape(Path.Combine(Environment.SystemDirectory, "cmd.exe"))}</Command>
              <Arguments>{SecurityElement.Escape(TaskArguments(exe, sid))}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;

    /// <summary>Über cmd, damit der geschützte Entpackordner schon für den ersten Prozess gilt: der entpackt, bevor eigener Code läuft, auf Windows 10
    /// ohne die Updates von 2025 nach C:\Windows\Temp, wo jedes Konto eine DLL unterschieben kann. Als SYSTEM ist dabei kein Fenster zu sehen.</summary>
    internal static string TaskArguments(string exe, string sid) => $"/d /s /c \"set \"{ExtractVar}={RuntimeFolder}\"&& \"{exe}\" --sensors {sid}\"";

    private static int Run(string exe, string[] args) => Output(exe, args).Rc;

    private static (int Rc, string Text) Output(string exe, string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            // beide Ströme nebenher lesen: ein synchrones ReadToEnd wartete ohne Grenze, falls schtasks hängt
            var outTask = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(15000))
            {
                try { p.Kill(true); } catch { }
                return (-1, "");
            }
            // ohne vollständige Ausgabe kein Erfolg melden: eine leere Liste hieße sonst „keine Aufgaben“
            return outTask.Wait(5000) ? (p.ExitCode, outTask.Result) : (-1, "");
        }
        catch
        {
            return (-1, "");
        }
    }
}
