using System.Text.Json.Serialization;
using GimboBench.Core.Util;

namespace GimboBench.Core.Bench;

public enum BenchCategory
{
    Cpu,
    Gpu,
    Memory,
    Disk,
}

/// <summary>Ein Messwert eines Tests, z. B. „Lesen 7 012 MB/s“.</summary>
public sealed class Metric
{
    public string Key { get; set; } = "";
    public string De { get; set; } = "";
    public string En { get; set; } = "";
    public double Value { get; set; }
    public string Unit { get; set; } = "";
    public bool HigherIsBetter { get; set; } = true;

    [JsonIgnore]
    public string Name => L.T(De, En);

    [JsonIgnore]
    public string Text => Fmt.Sig(Value) + (Unit.Length > 0 ? " " + Unit : "");

    public static Metric Of(string key, string de, string en, double value, string unit, bool higherIsBetter = true) =>
        new() { Key = key, De = de, En = en, Value = value, Unit = unit, HigherIsBetter = higherIsBetter };
}

/// <summary>Ergebnis eines einzelnen Tests (z. B. „CPU Rendern, alle Kerne“).</summary>
public sealed class TestResult
{
    public string Id { get; set; } = "";
    public BenchCategory Category { get; set; }
    public string De { get; set; } = "";
    public string En { get; set; } = "";
    public double Score { get; set; }
    public List<Metric> Metrics { get; set; } = [];
    public double Seconds { get; set; }
    public string? Error { get; set; }

    /// <summary>Verlaufsdaten für Diagramme: Bildzeiten (ms), Latenz je Blockgröße usw.</summary>
    public List<double>? Series { get; set; }

    /// <summary>Beschriftung der Werte in <see cref="Series"/> (z. B. Blockgrößen in Byte).</summary>
    public List<double>? SeriesX { get; set; }

    [JsonIgnore]
    public string Name => L.T(De, En);

    [JsonIgnore]
    public bool Ok => Error is null && Score > 0;
}

/// <summary>Ein Durchlauf (Komplett-Test oder einzelne Kategorie) mit allen Tests und Punktzahlen.</summary>
public sealed class BenchRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime When { get; set; } = DateTime.Now;
    public string Kind { get; set; } = "";
    public string AppVersion { get; set; } = "";
    public string Cpu { get; set; } = "";
    public string Gpu { get; set; } = "";
    public string Ram { get; set; } = "";
    public string Os { get; set; } = "";
    public string Note { get; set; } = "";

    /// <summary>Stand der Tests (<see cref="Scoring.TestVersion"/>). Nur gleiche Stände sind sauber vergleichbar.</summary>
    public int TestVersion { get; set; }

    /// <summary>Ausführliche Systemangaben zum Zeitpunkt der Messung (ohne Seriennummern und Netzwerk).</summary>
    public List<SetupGroup> Setup { get; set; } = [];

    /// <summary>Von außen eingelesen (Ergebnis eines anderen PCs): nur zum Vergleichen, zählt nicht in die eigene Übersicht.</summary>
    public bool Imported { get; set; }

    /// <summary>Mit mindestens den Standard-Messeinstellungen gemessen (Messzeit, Testgrößen, Aufwärmen): Voraussetzung fürs Teilen.</summary>
    public bool StandardSettings { get; set; }

    public List<TestResult> Tests { get; set; } = [];

    public double CategoryScore(BenchCategory c) => Scoring.Category(Tests.Where(t => t.Category == c));

    [JsonIgnore]
    public double Total => Scoring.Total(this);

    /// <summary>Komplett-Test: Gesamtwert; Einzeltest: Wert seines Bereichs; nur eine 3D-Welt (zählt in keinen Bereich): ihre Punkte.</summary>
    [JsonIgnore]
    public double MainScore => Kind == "all" ? Total
        : Categories.Select(CategoryScore).DefaultIfEmpty(0).Max() is > 0 and var best ? best
        : Tests.Where(t => t.Ok && !Worlds.WorldRunner.IsPart(t.Id)).Select(t => t.Score).DefaultIfEmpty(0).Max();

    [JsonIgnore]
    public IEnumerable<BenchCategory> Categories => Tests.Select(t => t.Category).Distinct().OrderBy(c => c);
}

/// <summary>Eine Gruppe Systemangaben in einem gespeicherten Ergebnis (z. B. „Prozessor“).</summary>
public sealed class SetupGroup
{
    public string Key { get; set; } = "";
    public string De { get; set; } = "";
    public string En { get; set; } = "";
    public string Headline { get; set; } = "";
    public List<SetupRow> Rows { get; set; } = [];

    [JsonIgnore]
    public string Title => L.T(De, En);
}

public sealed class SetupRow
{
    public string De { get; set; } = "";
    public string En { get; set; } = "";
    public string Value { get; set; } = "";

    /// <summary>Nur in der erweiterten Ansicht.</summary>
    public bool Advanced { get; set; }

    /// <summary>Unterteilung innerhalb der Gruppe (z. B. „Primär“ bei Timings); fehlt meist.</summary>
    public string? Section { get; set; }

    [JsonIgnore]
    public string Name => L.T(De, En);

    /// <summary>Ältere Versionen nannten manche Zeilen anders; beim Vergleichen gelten sie als dieselbe Zeile.</summary>
    public static string Canon(string de) => de switch
    {
        "Recheneinheiten (CUDA-Kerne)" => "Shader (CUDA-Kerne)",
        "Höchsttakt Speicher" => "Speichertakt",
        "Spannung" => "Spannung (laut BIOS)",
        _ => de,
    };

    /// <summary>Ohne den Momentanwert („76 W (gerade 60 W)“): er ist bei jedem Lauf anders und gälte im Vergleich als Unterschied.</summary>
    public static string Steady(string value) => System.Text.RegularExpressions.Regex.Replace(value, @" \((?:gerade|now) [^)]*\)", "");

    /// <summary>Spitzentakt ab 10 GHz stammt aus einem früheren Messfehler (einzelner Kern) und wird als „–“ gezeigt.</summary>
    public static string CleanClock(string value)
    {
        var m = System.Text.RegularExpressions.Regex.Match(value, @"^(.+) / (\d+[.,]\d+) GHz$");
        return m.Success && double.TryParse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture, out var peak) && peak >= Sensors.RunClocks.MaxPlausibleMhz / 1000
            ? $"{m.Groups[1].Value} / – GHz" : value;
    }
}

/// <summary>Ein Live-Wert während eines Tests (für Kurven und Anzeigen).</summary>
public readonly record struct LiveSample(string Key, double Value);

/// <summary>Was ein laufender Test nach außen meldet. Alles darf von beliebigen Threads kommen.</summary>
public sealed class BenchContext
{
    public BenchContext(CancellationToken token) => Token = token;

    public CancellationToken Token { get; }

    public Action<string>? OnStatus { get; init; }
    public Action<double>? OnProgress { get; init; }
    public Action<LiveSample>? OnLive { get; init; }
    public Action<TestResult>? OnResult { get; init; }

    public void Status(string text) => OnStatus?.Invoke(text);

    public void Progress(double fraction) => OnProgress?.Invoke(Math.Clamp(fraction, 0, 1));

    public void Live(string key, double value) => OnLive?.Invoke(new LiveSample(key, value));

    public void Result(TestResult r) => OnResult?.Invoke(r);
}
