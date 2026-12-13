using GimboBench.Core.Bench;
using GimboBench.Core.Util;

namespace GimboBench.Core.Sensors;

/// <summary>
/// Sammelt während eines Laufs Takt, Temperatur und Leistung unter Last (Auslastung ab 50 %),
/// damit Ergebnisse mit ihren tatsächlichen Takten verglichen werden können (auch Drosselung und Übertaktung).
/// </summary>
public sealed class RunClocks
{
    private double _cpuSum, _cpuMax, _gpuSum, _gpuMax, _memMax, _tempMax, _powerMax, _hotMax, _memTempMax, _cpuTempMax, _cpuPowerMax, _cpuVoltMax;
    private int _cpuN, _gpuN;
    private double[]? _prevCore;

    /// <summary>Bis hier gilt jeder gemessene Takt; darüber nur, wenn er anhält (siehe <see cref="SensorHub.Plausible"/>).</summary>
    internal const double UsualMaxMhz = 6500;

    /// <summary>Darüber ist es immer ein Messfehler: der Weltrekord mit flüssigem Stickstoff liegt bei gut 9,1 GHz.</summary>
    internal const double MaxPlausibleMhz = 10000;

    public void Add(SensorSnapshot s)
    {
        if (s.CpuLoad >= 50 && s.CpuMhz > 0)
        {
            _cpuSum += s.CpuMhz;
            _cpuN++;
        }
        // Spitze auch aus einzelnen Threads (beim Ein-Kern-Test liegt die Gesamtlast niedrig). Ein Kern zählt nur, wenn er
        // in zwei Messungen hintereinander unter Last so schnell war: einzelne Ausreißer beim Aufwachen fallen so heraus.
        if (s.CpuMhz > 0 && s.CpuLoad >= 5) _cpuMax = Math.Max(_cpuMax, s.CpuMhz);
        if (s.CoreMhz != null && s.CoreLoad != null)
        {
            if (_prevCore != null && _prevCore.Length == s.CoreMhz.Length)
                for (int i = 0; i < Math.Min(s.CoreMhz.Length, s.CoreLoad.Length); i++)
                {
                    double steady = Math.Min(s.CoreMhz[i], _prevCore[i]);
                    if (s.CoreLoad[i] >= 50 && steady > 0) _cpuMax = Math.Max(_cpuMax, steady);
                }
            _prevCore = (double[])s.CoreMhz.Clone();
        }
        // Höchstwerte über den ganzen Lauf: beim Ein-Kern-Test liegt die Gesamtlast unter 10 %, heiß wird er trotzdem
        {
            if (s.CpuTemp > 0) _cpuTempMax = Math.Max(_cpuTempMax, s.CpuTemp);
            if (s.CpuPower > 0) _cpuPowerMax = Math.Max(_cpuPowerMax, s.CpuPower);
            if (s.CpuVolt > 0) _cpuVoltMax = Math.Max(_cpuVoltMax, s.CpuVolt);
        }
        if (s.GpuLoad >= 50)
        {
            if (s.GpuMhz > 0)
            {
                _gpuSum += s.GpuMhz;
                _gpuN++;
                _gpuMax = Math.Max(_gpuMax, s.GpuMhz);
            }
            if (s.GpuMemMhz > 0) _memMax = Math.Max(_memMax, s.GpuMemMhz);
            if (s.GpuTemp > 0) _tempMax = Math.Max(_tempMax, s.GpuTemp);
            if (s.GpuHotspot > 0) _hotMax = Math.Max(_hotMax, s.GpuHotspot);
            if (s.GpuMemTemp > 0) _memTempMax = Math.Max(_memTempMax, s.GpuMemTemp);
            if (s.GpuPower > 0) _powerMax = Math.Max(_powerMax, s.GpuPower);
        }
    }

    public const string GroupKey = "clock";

    /// <summary>Als Systemangabe zum Speichern im Ergebnis; null, wenn nichts unter Last gemessen wurde.</summary>
    public SetupGroup? ToGroup()
    {
        var g = new SetupGroup { Key = GroupKey, De = "Takt während der Messung", En = "Clocks during the test" };
        void Add(string de, string en, string v, bool adv = false) => g.Rows.Add(new SetupRow { De = de, En = en, Value = v, Advanced = adv });
        static string Ghz(double mhz) => (mhz / 1000).ToString("0.00", L.Culture);
        if (_cpuN > 0 || _cpuMax > 0)
            Add("Prozessor (Schnitt / Spitze)", "Processor (average / peak)",
                (_cpuN > 0 ? Ghz(_cpuSum / _cpuN) : "–") + " / " + (_cpuMax > 0 ? Ghz(_cpuMax) : "–") + " GHz");
        if (_cpuTempMax > 0) Add("Prozessor-Temperatur (höchste)", "Processor temperature (highest)", $"{_cpuTempMax:0} °C");
        if (_cpuPowerMax > 0) Add("Prozessor-Leistung (höchste)", "Processor power (highest)", $"{_cpuPowerMax:0} W");
        if (_cpuVoltMax > 0) Add("Kernspannung (höchste)", "Core voltage (highest)", _cpuVoltMax.ToString("0.000", L.Culture) + " V", true);
        if (_gpuN > 0)
            Add("Grafik (Schnitt / Spitze)", "Graphics (average / peak)", $"{Fmt.N0(_gpuSum / _gpuN)} / {Fmt.N0(_gpuMax)} MHz");
        if (_memMax > 0) Add("Grafikspeicher", "Video memory", $"{Fmt.N0(_memMax)} MHz", true);
        if (_tempMax > 0) Add("Grafik-Temperatur (höchste)", "Graphics temperature (highest)", $"{_tempMax:0} °C" + (_hotMax > 0 ? L.T($" · Hotspot {_hotMax:0} °C", $" · hotspot {_hotMax:0} °C") : "")
            + (_memTempMax > 0 ? L.T($" · Speicher {_memTempMax:0} °C", $" · memory {_memTempMax:0} °C") : ""));
        if (_powerMax > 0) Add("Grafik-Leistung (höchste)", "Graphics power (highest)", $"{_powerMax:0} W", true);
        if (g.Rows.Count == 0) return null;
        g.Headline = g.Rows[0].Value;
        return g;
    }
}
