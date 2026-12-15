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

    private static string Marker => Path.Combine(Folder, "version.txt");

    public static string TaskName(string user) => $@"\Gimbo Bench\Sensoren ({Safe(user)})";

    private static string Safe(string s) => new(s.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray());

    /// <summary>Eingerichtet? (Aufgabe vorhanden und Kopie da.) Fragt die Aufgabenplanung ab, daher nicht im UI-Thread aufrufen.</summary>
    public static bool IsInstalled()
    {
        if (!File.Exists(Marker)) return false;
        return Run("schtasks.exe", ["/query", "/tn", TaskName(Environment.UserName)]) == 0;
    }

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
        }
        catch
        {
            // Reste fallen beim nächsten Neustart oder Entfernen weg
        }
    }

    private static bool OtherUsersTasks()
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "/query", "/fo", "csv", "/nh" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            return text.Contains(@"\Gimbo Bench\", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void StopRunningHelpers()
    {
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
              <Command>"{SecurityElement.Escape(exe)}"</Command>
              <Arguments>--sensors {SecurityElement.Escape(sid)}</Arguments>
            </Exec>
          </Actions>
        </Task>
        """;

    private static int Run(string exe, string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            return p.ExitCode;
        }
        catch
        {
            return -1;
        }
    }
}
