using System.Runtime.InteropServices;

namespace GimboBench.App.Services;

/// <summary>Nur ein Programm gleichzeitig. Ein zweiter Start holt das laufende Fenster nach vorn und beendet sich.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\GimboBench.Instanz";
    private const string ShowName = @"Local\GimboBench.Anzeigen";

    private readonly Mutex? _mutex;
    private readonly EventWaitHandle? _show;
    private readonly bool _owner;
    private RegisteredWaitHandle? _wait;

    /// <param name="wait">Wie lange auf eine noch laufende Instanz warten (nach einem Update beendet sich die alte gerade).</param>
    public SingleInstance(TimeSpan wait = default)
    {
        try
        {
            _mutex = new Mutex(false, MutexName);
            _owner = _mutex.WaitOne(wait);
        }
        catch (AbandonedMutexException)
        {
            _owner = true;
        }
        catch (UnauthorizedAccessException)
        {
            // die Sperre gibt es, aber eine als Administrator gestartete Instanz hat sie angelegt: es läuft schon eine
            _owner = false;
            Elevated = true;
        }
        catch
        {
            // Sperre lässt sich nicht anlegen (Name belegt, Rechte): lieber normal starten als wortlos abbrechen
            _owner = true;
        }
        try
        {
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowName);
        }
        catch
        {
            // ohne Benachrichtigung weiter
        }
    }

    public bool IsFirst => _owner;

    /// <summary>Es läuft schon eine Instanz mit Administratorrechten, die sich von hier aus nicht nach vorn holen lässt.</summary>
    public bool Elevated { get; }

    public void SignalFirst()
    {
        // Nur das gerade angeklickte Programm darf ein Fenster nach vorn holen: dieses Recht an das laufende weitergeben
        AllowSetForegroundWindow(-1);
        try { _show?.Set(); } catch { }
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    public void OnShow(Action show)
    {
        if (_show != null) _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _show?.Dispose();
        if (_owner)
        {
            try { _mutex?.ReleaseMutex(); } catch { }
        }
        _mutex?.Dispose();
    }
}
