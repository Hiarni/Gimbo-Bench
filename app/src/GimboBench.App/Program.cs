using System.Diagnostics;
using GimboBench.Core.LowLevel;

namespace GimboBench.App;

public static class Program
{
    private const string ExtractVar = "DOTNET_BUNDLE_EXTRACT_BASE_DIR";

    [STAThread]
    public static int Main(string[] args)
    {
        // Der Sensor-Helfer läuft mit Adminrechten. Ohne diese Variable entpackt die EXE ihre eingebauten DLLs nach %TEMP%, wo jedes
        // Programm des Kontos eine DLL unterschieben könnte. Daher startet er sich einmal neu und entpackt in den geschützten Ordner;
        // bis hierher ist noch keine der eingebauten DLLs geladen.
        // „ungleich“ statt „leer“: auch ein vorgegebener anderer Ordner zählt nicht
        var runtimeDir = Path.Combine(SensorSetup.Folder, "Laufzeit");
        if (args.Contains("--sensors") && !string.Equals(Environment.GetEnvironmentVariable(ExtractVar), runtimeDir, StringComparison.OrdinalIgnoreCase)
            && Environment.ProcessPath is { } exe && IsSensorCopy(exe))
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            psi.Environment[ExtractVar] = runtimeDir;
            using var child = Process.Start(psi);
            // warten, damit die Windows-Aufgabe so lange läuft wie der Helfer (sonst könnte sie ihn beim Ende mitnehmen)
            child?.WaitForExit();
            return child?.ExitCode ?? 1;
        }
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }

    internal static bool IsSensorCopy(string exe) =>
        string.Equals(Path.GetDirectoryName(Path.GetFullPath(exe))?.TrimEnd('\\'), SensorSetup.Folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
