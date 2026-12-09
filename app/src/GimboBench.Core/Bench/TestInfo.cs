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

    /// <summary>Systemangaben des Referenz-PCs, wie sie die Systemseite bei der Referenzmessung (07.12.2026) gelesen hat.</summary>
    public static List<SetupGroup> ReferenceSetup()
    {
        SetupGroup G(string key, string de, string en, string head, params (string De, string En, string V, bool Adv)[] rows) => new()
        {
            Key = key, De = de, En = en, Headline = head,
            Rows = rows.Select(r => new SetupRow { De = r.De, En = r.En, Value = r.V, Advanced = r.Adv }).ToList(),
        };
        return
        [
            G("cpu", "Prozessor", "Processor", "AMD Ryzen 7 5700X 8-Core Processor",
              ("Hersteller", "Manufacturer", "AMD", false), ("Kerne / Threads", "Cores / threads", "8 / 16", false),
              ("Grundtakt", "Base clock", "3 401 MHz", false), ("Sockel", "Socket", "AM4", false),
              ("Generation", "Generation", "Zen 3 (Vermeer)", false),
              ("Familie / Modell / Stepping", "Family / model / stepping", L.T("Familie 25 Model 33 Stepping 2", "Family 25 Model 33 Stepping 2"), true),
              ("L1-Cache", "L1 cache", "512 KB", true), ("L2-Cache", "L2 cache", L.Dec("4,00 MB"), false), ("L3-Cache", "L3 cache", L.Dec("32,0 MB"), false),
              ("Befehlssätze", "Instruction sets", "SSE3 · SSSE3 · SSE4.1 · SSE4.2 · AVX · AVX2 · FMA3 · AES-NI · CLMUL · BMI1 · BMI2 · POPCNT · LZCNT", true)),
            G("ram", "Arbeitsspeicher", "Memory", L.T("64 GB DDR4-3200 · 2 Module", "64 GB DDR4-3200 · 2 modules"),
              ("Gesamt", "Total", L.Dec("63,9 GB"), false), ("Steckplätze belegt", "Slots used", "2 / 2", false),
              ("Speichertakt", "Memory speed", "DDR4-3200 · 1 600 MHz", false), ("Betriebsart", "Channel mode", "Dual-Channel", false),
              ("Bauform", "Form factor", "DIMM", true), ("Spannung", "Voltage", L.Dec("1,200 V"), false),
              ("Kanal A DIMM 0", "Channel A DIMM 0", L.Dec("32,0 GB · DDR4 3200 MT/s · Dual Rank"), true),
              ("Kanal B DIMM 0", "Channel B DIMM 0", L.Dec("32,0 GB · DDR4 3200 MT/s · Dual Rank"), true)),
            G("gpu", "Grafik", "Graphics", "NVIDIA GeForce RTX 4070 SUPER",
              ("Grafikkarte", "Graphics card", "NVIDIA GeForce RTX 4070 SUPER", false), ("Treiber", "Driver", "621.47", false),
              ("Grafikspeicher", "Video memory", L.Dec("12,0 GB · 192 Bit"), false), ("PCI Express", "PCI Express", "3.0 x16", false),
              ("Leistungsgrenze", "Power limit", "200 W", false), ("Leistungsgrenze (Standard / Bereich)", "Power limit (default / range)", "220 W / 100–220 W", true),
              ("Höchsttakt Grafik", "Max graphics clock", "3 105 MHz", false), ("Höchsttakt Speicher", "Max memory clock", "10 501 MHz", true),
              ("Resizable BAR", "Resizable BAR", L.T("an", "on"), false), ("Architektur", "Architecture", "Ada Lovelace", false),
              ("Recheneinheiten (CUDA-Kerne)", "Shader units (CUDA cores)", "7 168", false)),
            G("board", "Mainboard und Firmware", "Motherboard and firmware", "MSI A520M-A PRO (MS-7C96)",
              ("Mainboard", "Motherboard", "MSI A520M-A PRO (MS-7C96)", false), ("Startmodus", "Boot mode", "UEFI", true)),
            G("disk", "Laufwerke", "Drives", L.T("Testlaufwerk", "Test drive"),
              ("C:", "C:", L.T("MSI M450 1TB · 932 GB · SSD NVMe · PCIe 4.0 · ohne DRAM-Cache", "MSI M450 1TB · 932 GB · SSD NVMe · PCIe 4.0 · no DRAM cache"), false)),
            G("os", "Windows", "Windows", "Windows 11 Pro 26H2", ("Ausgabe", "Edition", "Windows 11 Pro", false), ("Version", "Version", "26H2", false)),
            G("perf", "Leistungsrelevante Einstellungen", "Performance-relevant settings", "",
              ("Energiesparplan", "Power plan", L.T("Ultimative Leistung", "Ultimate Performance"), false),
              ("Hardwarebeschleunigte GPU-Planung", "Hardware-accelerated GPU scheduling", L.T("an", "on"), false),
              ("Spielmodus", "Game Mode", L.T("an", "on"), false),
              ("Speicher-Integrität (HVCI)", "Memory integrity (HVCI)", L.T("an (kostet etwas Leistung)", "on (costs some performance)"), false),
              ("Virtualisierungsbasierte Sicherheit", "Virtualization-based security", L.T("läuft", "running"), false)),
        ];
    }

    /// <summary>Was der Test misst, in ein bis zwei Sätzen.</summary>
    public static string About(string id)
    {
        string text = Base(id) switch
        {
            "cpu.render" => L.T("Pfadverfolgung: Jeder Lichtstrahl springt zwischen Glas, Metall und Flächen hin und her, bis das Bild entsteht. Gleitkomma-Rechnen und Speicherzugriffe gemischt, wie beim Rendern in 3D-Programmen.",
                                "Path tracing: every light ray bounces between glass, metal and surfaces until the image forms. Floating-point math mixed with memory access, like rendering in 3D software."),
            "cpu.lz" => L.T("Packt Daten mit einem LZ-Verfahren und entpackt sie wieder, das Ergebnis wird geprüft. Viel Ganzzahl-Arbeit und Sprünge, wie beim Packen von Archiven oder beim Laden von Spielen.",
                            "Packs data with an LZ method and unpacks it again; the result is verified. Lots of integer work and branches, like packing archives or loading games."),
            "cpu.nbody" => L.T("Berechnet die Anziehung von 1 024 Körpern untereinander mit breiten Vektorbefehlen (AVX). Zeigt die reine Rechenkraft für Simulationen und Wissenschaft.",
                               "Computes the attraction of 1,024 bodies to each other with wide vector instructions (AVX). Shows raw compute power for simulations and science."),
            "cpu.crypto" => L.T("Verschlüsselt mit AES-256-GCM und prüft mit SHA-256, wie bei verschlüsselten Laufwerken, VPN und HTTPS. Nutzt die Krypto-Befehle des Prozessors.",
                                "Encrypts with AES-256-GCM and hashes with SHA-256, like encrypted drives, VPN and HTTPS. Uses the processor's crypto instructions."),
            "mem.read" => L.T("Liest einen Block, der größer ist als jeder Cache, mit allen Kernen gleichzeitig.", "Reads a block larger than any cache with all cores at once."),
            "mem.write" => L.T("Schreibt einen Block, der größer ist als jeder Cache, mit allen Kernen gleichzeitig.", "Writes a block larger than any cache with all cores at once."),
            "mem.copy" => L.T("Kopiert einen Block, der größer ist als jeder Cache, innerhalb des Arbeitsspeichers.", "Copies a block larger than any cache within memory."),
            "mem.latency" => L.T("Wie lange ein einzelner Zugriff an eine zufällige Stelle des Arbeitsspeichers dauert. Zählt besonders in Spielen.",
                                 "How long a single access to a random place in memory takes. Matters especially in games."),
            "disk.seq.q8" => L.T("Große Dateien am Stück (1-MB-Blöcke), 8 Aufträge gleichzeitig. Wie beim Kopieren großer Dateien oder Videos.",
                                 "Large files in one go (1 MB blocks), 8 requests at once. Like copying large files or videos."),
            "disk.seq.q1" => L.T("Große Dateien am Stück (1-MB-Blöcke), ein Auftrag nach dem anderen.", "Large files in one go (1 MB blocks), one request after another."),
            "disk.rnd.q32" => L.T("Kleine 4-KB-Blöcke an zufälligen Stellen, 32 Aufträge gleichzeitig. Wie bei Datenbanken oder vielen Programmen auf einmal.",
                                  "Small 4 KB blocks at random places, 32 requests at once. Like databases or many programs at the same time."),
            "disk.rnd.q1" => L.T("Kleine 4-KB-Blöcke an zufälligen Stellen, einzeln. Das ist das Gefühl im Alltag: Windows-Start, Programme öffnen, Spiele laden.",
                                 "Small 4 KB blocks at random places, one at a time. This is how the PC feels day to day: booting Windows, opening programs, loading games."),
            "gpu.flops" => L.T("Reine Rechenleistung der Grafikkarte mit 32-Bit-Gleitkommazahlen in einem Compute-Shader.", "Raw compute power of the graphics card with 32-bit floating point numbers in a compute shader."),
            "gpu.bandwidth" => L.T("Wie schnell die Grafikkarte ihren eigenen Speicher (VRAM) liest und schreibt.", "How fast the graphics card reads and writes its own memory (VRAM)."),
            _ when id.StartsWith("gpu.world.", StringComparison.Ordinal) => L.T("Eine 3D-Welt mit fester Kamerafahrt in der Referenzeinstellung.", "A 3D world with a fixed camera path at the reference setting."),
            _ => "",
        };
        if (id.EndsWith(".1", StringComparison.Ordinal))
            text += L.T(" Hier mit einem Kern: zählt für Spiele und die meisten Programme.", " Here on one core: matters for games and most programs.");
        else if (id.EndsWith(".n", StringComparison.Ordinal))
            text += L.T(" Hier mit allen Kernen: zählt für Rendern, Packen und Videos umwandeln.", " Here on all cores: matters for rendering, packing and converting videos.");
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
            ? L.T($"Referenz-PC: {refText} = 10 000 Punkte. Halb so lange = 20 000 Punkte, doppelt so lange = 5 000.",
                  $"Reference PC: {refText} = 10,000 points. Half as long = 20,000 points, twice as long = 5,000.")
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
