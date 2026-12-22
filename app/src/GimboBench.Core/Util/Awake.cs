using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GimboBench.Core.Util;

/// <summary>Hält Windows wach: Volllast allein gilt nicht als Aktivität, der PC schliefe mitten im Test ein. Gilt je Thread, daher auf demselben setzen und lösen.</summary>
public static class KeepAwake
{
    private const uint Continuous = 0x80000000, SystemRequired = 0x1;

    /// <summary>Liefert den vorigen Zustand des Threads (0 = fehlgeschlagen).</summary>
    public static uint Set(bool on) => SetThreadExecutionState(on ? Continuous | SystemRequired : Continuous);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}

/// <summary>Stoppuhr, die Schlaf und Ruhezustand nicht mitzählt (Deckel zu, von Hand schlafen gelegt). Task.Delay zählt genauso.</summary>
public sealed class AwakeClock
{
    private ulong _start = Now();
    private readonly Stopwatch _wall = Stopwatch.StartNew();

    public void Restart()
    {
        _start = Now();
        _wall.Restart();
    }

    public TimeSpan Elapsed => TimeSpan.FromTicks((long)(Now() - _start));

    /// <summary>Seit dem Start verschlafene Zeit; darunter bis zu einigen hundertstel Sekunden Unterschied der beiden Uhren.</summary>
    public TimeSpan Slept => _wall.Elapsed - Elapsed;

    private static ulong Now()
    {
        QueryUnbiasedInterruptTime(out ulong t); // Einheiten von 100 ns wie TimeSpan
        return t;
    }

    [DllImport("kernel32.dll")]
    private static extern bool QueryUnbiasedInterruptTime(out ulong time);
}
