using GimboBench.Core.Util;

namespace GimboBench.Core.Bench;

/// <summary>
/// Erklärungen für die Oberfläche: was ein Test macht, was seine Einheit bedeutet und wie die Punkte entstehen.
/// Schlüssel ist die Test-Kennung (z. B. „cpu.render.n“, „disk.rnd.q1.read“).
/// </summary>
public static class TestInfo
{
    /// <summary>Der Referenz-PC in einer Zeile (10 000 Punkte je Test).</summary>
    public static string ReferencePc => L.T(
        "Ryzen 7 5700X · RTX 4070 SUPER · 64 GB DDR4-3200 · NVMe-SSD (PCIe 4.0)",
        "Ryzen 7 5700X · RTX 4070 SUPER · 64 GB DDR4-3200 · NVMe SSD (PCIe 4.0)");

    public static string ReferenceLine => L.T("Referenz-PC: ", "Reference PC: ") + ReferencePc;

    /// <summary>
    /// Systemangaben des Referenz-PCs, vollständig wie auf der Systemseite (mit Timings, Fabric-Takt, Spannungen und SPD)
    /// und mit Takt, Temperatur und Leistung unter Last. Erzeugt auf dem Referenz-PC mit dem Werkzeug refsetup und als
    /// ReferenceSetup.de.json / .en.json eingebettet; ohne Bildschirme, Netzwerk und Zusatzlaufwerke.
    /// </summary>
    public static List<SetupGroup> ReferenceSetup()
    {
        var name = $"GimboBench.ReferenceSetup.{(L.German ? "de" : "en")}.json";
        try
        {
            using var s = typeof(TestInfo).Assembly.GetManifestResourceStream(name);
            if (s != null && System.Text.Json.JsonSerializer.Deserialize<List<SetupGroup>>(s) is { Count: > 0 } list) return list;
        }
        catch
        {
            // ohne Angaben: der Vergleich zeigt dann nur die Punkte
        }
        return [];
    }

    /// <summary>Was der Test misst, in ein bis zwei Sätzen.</summary>
    public static string About(string id)
    {
        string text = Base(id) switch
        {
            "cpu.render" => L.T("Der Prozessor berechnet ein Bild mit Glas, Metall und matten Flächen per Pfadverfolgung, Lichtstrahl für Lichtstrahl. Das ist dieselbe Mischung aus Gleitkomma-Rechnen und Speicherzugriffen wie beim Rendern in Blender oder Cinema 4D.",
                                "The processor renders an image of glass, metal and matte surfaces with path tracing, one light ray at a time. The same mix of floating-point math and memory access as rendering in Blender or Cinema 4D."),
            "cpu.lz" => L.T("Packt Daten mit einem LZ-Verfahren und entpackt sie wieder, danach wird jedes Byte verglichen. Kaum Gleitkomma, dafür viele Vergleiche und Sprünge: so arbeitet der Prozessor beim Entpacken von Archiven, bei Updates und beim Laden von Spielständen.",
                            "Packs data with an LZ method and unpacks it again, then compares every byte. Hardly any floating point, but lots of comparisons and branches: this is how the processor works when unpacking archives, installing updates or loading save games."),
            "cpu.nbody" => L.T("Simuliert 1 024 Himmelskörper, die sich gegenseitig anziehen, mit breiten Vektorbefehlen (AVX). Hier zählt fast nur die rohe Rechenkraft, wie bei Physik-Simulationen, KI auf dem Prozessor oder wissenschaftlichen Programmen.",
                               "Simulates 1,024 celestial bodies pulling on each other, using wide vector instructions (AVX). Almost only raw compute counts here, as in physics simulations, AI on the processor or scientific software."),
            "cpu.crypto" => L.T("Verschlüsselt Daten mit AES-256-GCM und bildet SHA-256-Prüfsummen. Das passiert ständig im Hintergrund, bei BitLocker, VPN und jeder HTTPS-Seite. Moderne Prozessoren haben dafür eigene Befehle, die hier mitgemessen werden.",
                                "Encrypts data with AES-256-GCM and computes SHA-256 checksums. This happens all the time in the background, with BitLocker, VPN and every HTTPS page. Modern processors have dedicated instructions for it, which are measured here too."),
            "mem.read" => L.T("Alle Kerne lesen gleichzeitig einen Block, der zu groß für jeden Cache ist. Das zeigt, wie viele Daten pro Sekunde wirklich aus dem Arbeitsspeicher kommen.", "All cores read a block too big for any cache at the same time. This shows how much data per second really comes out of memory."),
            "mem.write" => L.T("Alle Kerne schreiben gleichzeitig in einen Block, der zu groß für jeden Cache ist. Schreiben ist meist etwas langsamer als Lesen.", "All cores write into a block too big for any cache at the same time. Writing is usually a little slower than reading."),
            "mem.copy" => L.T("Kopiert einen großen Block innerhalb des Arbeitsspeichers, also Lesen und Schreiben zugleich. So sieht es aus, wenn Programme große Datenmengen umschichten.", "Copies a large block within memory, so reading and writing at once. This is what it looks like when programs shuffle large amounts of data around."),
            "mem.latency" => L.T("Wie lange der Prozessor wartet, bis ein einzelner Wert von einer zufälligen Stelle im Arbeitsspeicher da ist. Straffe Timings und ein schneller Fabric-Takt drücken diesen Wert, in Spielen merkt man das an den tiefen Bildraten.",
                                 "How long the processor waits for a single value from a random place in memory. Tight timings and a fast fabric clock push this down; in games you notice it in the low frame rates."),
            "disk.seq.q8" => L.T("Große Dateien am Stück in 1-MB-Blöcken, 8 Aufträge gleichzeitig. Das ist die Zahl auf der Verpackung und das, was du beim Kopieren von Videos oder Spielordnern siehst.",
                                 "Large files in one go in 1 MB blocks, 8 requests at once. This is the number on the box and what you see when copying videos or game folders."),
            "disk.seq.q1" => L.T("Große Dateien am Stück in 1-MB-Blöcken, aber immer nur ein Auftrag. So liest zum Beispiel ein einzelnes Programm eine große Datei ein.", "Large files in one go in 1 MB blocks, but only one request at a time. Like a single program reading in one large file."),
            "disk.rnd.q32" => L.T("Kleine 4-KB-Blöcke an zufälligen Stellen, 32 Aufträge gleichzeitig. Das schafft eine SSD nur unter Volllast, etwa bei Datenbanken oder wenn viele Programme gleichzeitig laden.",
                                  "Small 4 KB blocks at random places, 32 requests at once. An SSD only gets there under full load, such as databases or many programs loading at the same time."),
            "disk.rnd.q1" => L.T("Kleine 4-KB-Blöcke an zufälligen Stellen, immer nur einer. Dieser Wert bestimmt, wie flott sich der PC im Alltag anfühlt: Windows starten, Programme öffnen, Spiele laden.",
                                 "Small 4 KB blocks at random places, only one at a time. This value decides how snappy the PC feels day to day: starting Windows, opening programs, loading games."),
            "gpu.flops" => L.T("Die Grafikkarte rechnet in einem Compute-Shader so viele 32-Bit-Gleitkommazahlen wie möglich. Das ist ihre Rohleistung, bevor Spiel, Treiber und Bildausgabe dazukommen.", "The graphics card crunches as many 32-bit floating-point numbers as it can in a compute shader. That is its raw power before game, driver and display output get involved."),
            "gpu.bandwidth" => L.T("Wie schnell die Grafikkarte ihren eigenen Speicher liest und schreibt. Hohe Auflösungen und große Texturen brauchen davon viel.", "How fast the graphics card reads and writes its own memory. High resolutions and large textures need a lot of it."),
            _ when id.StartsWith("gpu.world.", StringComparison.Ordinal) => L.T("Eine 3D-Welt mit immer derselben Kamerafahrt und denselben Einstellungen, damit Ergebnisse vergleichbar bleiben.", "A 3D world with the same camera path and settings every time, so results stay comparable."),
            _ => "",
        };
        if (id.EndsWith(".1", StringComparison.Ordinal))
            text += L.T(" Hier mit nur einem Kern: Das zählt für Spiele und die meisten Alltagsprogramme, die selten alle Kerne nutzen.", " Here on just one core: this counts for games and most everyday programs, which rarely use all cores.");
        else if (id.EndsWith(".n", StringComparison.Ordinal))
            text += L.T(" Hier mit allen Kernen: Das zählt beim Rendern, Packen und Umwandeln von Videos.", " Here on all cores: this counts for rendering, packing and converting videos.");
        else if (id.EndsWith(".read", StringComparison.Ordinal))
            text += L.T(" Hier: Lesen.", " Here: reading.");
        else if (id.EndsWith(".write", StringComparison.Ordinal))
            text += L.T(" Hier: Schreiben.", " Here: writing.");
        return text;
    }

    /// <summary>Was die Einheit bedeutet.</summary>
    public static string Unit(string unit) => unit switch
    {
        "MS/s" => L.T("MS/s = Millionen Abtastungen (Lichtstrahlen) pro Sekunde, die der Prozessor durch die Szene verfolgt",
                      "MS/s = million samples (light rays) per second the processor traces through the scene"),
        "MB/s" => L.T("MB/s = Megabyte pro Sekunde (1 MB = 1 Million Byte)", "MB/s = megabytes per second (1 MB = 1 million bytes)"),
        "GB/s" => L.T("GB/s = Gigabyte pro Sekunde (1 GB = 1 Milliarde Byte)", "GB/s = gigabytes per second (1 GB = 1 billion bytes)"),
        "GFLOPS" => L.T("GFLOPS = Milliarden Gleitkomma-Rechnungen pro Sekunde", "GFLOPS = billion floating-point operations per second"),
        "TFLOPS" => L.T("TFLOPS = Billionen Gleitkomma-Rechnungen pro Sekunde", "TFLOPS = trillion floating-point operations per second"),
        "ns" => L.T("ns = Nanosekunden (milliardstel Sekunden), weniger ist besser", "ns = nanoseconds (billionths of a second), lower is better"),
        "µs" => L.T("µs = Mikrosekunden (millionstel Sekunden), weniger ist besser", "µs = microseconds (millionths of a second), lower is better"),
        "fps" or "FPS" => L.T("fps = Bilder pro Sekunde", "fps = frames per second"),
        _ => "",
    };

    /// <summary>Referenzwert und Rechenweg der Punkte, z. B. „Referenz-PC: 7,0 MS/s = 10 000 Punkte …“.</summary>
    public static string Points(string id, string unit)
    {
        if (!Scoring.Reference.TryGetValue(id, out var r)) return "";
        bool lower = Scoring.LowerIsBetter(id);
        var refText = Fmt.Sig(r) + " " + unit;
        return lower
            ? L.T($"Referenz-PC: {refText} = 10 000 Punkte. Hier ist weniger besser: halb so viel = 20 000 Punkte, doppelt so viel = 5 000.",
                  $"Reference PC: {refText} = 10,000 points. Lower is better here: half as much = 20,000 points, twice as much = 5,000.")
            : L.T($"Referenz-PC: {refText} = 10 000 Punkte. Doppelt so schnell = 20 000 Punkte, halb so schnell = 5 000.",
                  $"Reference PC: {refText} = 10,000 points. Twice as fast = 20,000 points, half as fast = 5,000.");
    }

    private static string Base(string id)
    {
        foreach (var suffix in new[] { ".1", ".n", ".read", ".write" })
            if (id.EndsWith(suffix, StringComparison.Ordinal)) return id[..^suffix.Length];
        return id;
    }
}
