using System.Runtime.InteropServices;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench.Stress;

/// <summary>Wie der Dauertest endete.</summary>
/// <param name="Ran">Laufzeit ohne Schlaf.</param>
/// <param name="UserStop">Von Hand beendet.</param>
/// <param name="Endless">Ohne feste Dauer: Beenden ist dann kein Abbruch.</param>
/// <param name="Failure">Grund, wenn ein Teil ausgestiegen ist, sonst leer.</param>
/// <param name="Protection">Grund, wenn eine Temperaturgrenze erreicht war, sonst leer.</param>
/// <param name="NotChecked">Gewählte Bauteile ohne eine einzige Prüfung (<see cref="StressState.NotChecked"/>).</param>
public sealed record StressEnd(TimeSpan Ran, bool UserStop, bool Endless, string Failure, string Protection, string NotChecked);

/// <summary>Urteil des Dauertests. Ton: 0 neutral, 1 gut, 2 Warnung, 3 Fehler.</summary>
public sealed record StressVerdict(string Text, int Tone, string Detail)
{
    /// <summary>„Stabil“ nur, wenn die gewählte Dauer durchlief und alles Gewählte wirklich geprüft ist.</summary>
    public static StressVerdict Of(StressState s, StressEnd end)
    {
        if (s.Errors > 0) return new(L.T($"Fehler gefunden ({s.Errors:N0})", $"Errors found ({s.Errors:N0})"), 3, s.FirstError ?? "");
        if (end.Protection.Length > 0) return new(L.T("Zum Schutz beendet", "Stopped for protection"), 2, end.Protection);
        if (end.Failure.Length > 0) return new(L.T("Test abgebrochen", "Test aborted"), 3, end.Failure);
        if (!end.UserStop && !s.AllCoresTested)
        {
            // Dauer zu kurz für eine volle Runde: über die übrigen Kerne sagt der Test nichts
            int minutes = (int)Math.Ceiling(s.CoresTotal * CpuStress.SecondsPerCore / 60.0);
            return new(L.T($"Keine Fehler, aber nur {s.CoresTested} von {s.CoresTotal} Kernen geprüft", $"No errors, but only {s.CoresTested} of {s.CoresTotal} cores tested"), 2,
                s.CoresTested == 0 && end.Ran.TotalSeconds > CpuStress.SecondsPerCore + 5 ? s.CpuWhere
                    : L.T($"Für alle Kerne braucht „Kern für Kern“ hier mindestens {minutes} Minuten.", $"“Core by core” needs at least {minutes} minutes here for all cores."));
        }
        if (!end.UserStop && end.NotChecked.Length > 0)
            return new(L.T($"Keine Fehler, aber nicht geprüft: {end.NotChecked}", $"No errors, but not checked: {end.NotChecked}"), 2,
                s.NoVramFree ? L.T("Für den Grafikspeicher-Test war zu wenig Grafikspeicher frei.", "Not enough video memory was free for the video memory test.")
                    : L.T("Zu langsam für die gewählte Dauer. Bitte länger testen.", "Too slow for the chosen duration. Please test longer."));
        if (!end.UserStop && s.ThreadsUsed < s.ThreadsTotal)
            return new(L.T($"Keine Fehler, aber nur {s.ThreadsUsed} von {s.ThreadsTotal} Threads belastet", $"No errors, but only {s.ThreadsUsed} of {s.ThreadsTotal} threads were loaded"), 2,
                L.T("Windows gibt dem Programm hier nicht alle Threads. „Kern für Kern“ prüft jeden Kern.", "Windows does not give the program all threads here. “Core by core” checks every core."));
        // von Hand beendet (auch endlos) ist es nur „keine Fehler“
        var time = Fmt.Duration(end.Ran);
        var open = end.NotChecked.Length > 0 ? L.T($"Noch nicht geprüft: {end.NotChecked}", $"Not checked yet: {end.NotChecked}") : "";
        if (!end.UserStop) return new(L.T($"Stabil: keine Fehler in {time}", $"Stable: no errors in {time}"), 1, open);
        return new(end.Endless ? L.T($"Keine Fehler in {time}", $"No errors in {time}")
            : L.T($"Keine Fehler in {time} (vorzeitig beendet)", $"No errors in {time} (stopped early)"), 0, open);
    }

    /// <summary>Alle Threads des PCs, auch die, die Windows dem Programm nicht gibt (Windows 10 mit mehr als 64: nur eine Prozessorgruppe).</summary>
    public static int AllThreads() => Math.Max(Environment.ProcessorCount, (int)GetActiveProcessorCount(0xFFFF));

    [DllImport("kernel32.dll")]
    private static extern uint GetActiveProcessorCount(ushort group);
}
