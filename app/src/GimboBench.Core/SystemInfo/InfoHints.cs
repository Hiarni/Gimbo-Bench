using GimboBench.Core.Util;

namespace GimboBench.Core.SystemInfo;

/// <summary>Erklärung zu einer Angabe: was sie bedeutet und was am besten ist.</summary>
public sealed record InfoHint(string WhatDe, string WhatEn, string BestDe, string BestEn)
{
    public string What => L.T(WhatDe, WhatEn);
    public string Best => L.T(BestDe, BestEn);
    public bool HasBest => Best.Length > 0;
}

/// <summary>
/// Erklärungen nur für Angaben, die nicht für jeden selbsterklärend sind (Timings, Takte, Spannungen, Windows-Schalter …).
/// Schlüssel ist der deutsche Name der Zeile; Namen mit Nummer („XMP-Profil 1“) über den Anfang.
/// </summary>
public static class InfoHints
{
    private static readonly Dictionary<string, InfoHint> Map = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<(string Prefix, InfoHint Hint)> Prefixes = [];

    public static InfoHint? For(string de, string? area = null)
    {
        if (area == "gpu" && Map.TryGetValue("gpu:" + de, out var g)) return g;
        if (Map.TryGetValue(de, out var h)) return h;
        foreach (var (p, hint) in Prefixes)
            if (de.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return hint;
        return null;
    }

    private static void H(string keys, string whatDe, string whatEn, string bestDe = "", string bestEn = "")
    {
        var h = new InfoHint(whatDe, whatEn, bestDe, bestEn);
        foreach (var k in keys.Split('|'))
        {
            if (k.EndsWith('*')) Prefixes.Add((k[..^1], h));
            else Map[k] = h;
        }
    }

    static InfoHints()
    {
        // ------------------------------------------------ Speicher-Timings (in Takten)
        H("tCL", "CAS-Latenz: Takte vom Lesebefehl bis zu den ersten Daten. Der wichtigste Einzelwert, zählt aber immer zusammen mit dem Takt (CL30 bei DDR5-6000 sind 10 ns).",
            "CAS latency: cycles from the read command to the first data. The most important single value, but always together with the clock (CL30 at DDR5-6000 is 10 ns).",
            "Niedriger ist schneller.", "Lower is faster.");
        H("tRCDRD|tRCDWR|tRCD", "Takte vom Öffnen einer Speicherzeile bis zum Lesen (RD) bzw. Schreiben (WR) darin.",
            "Cycles from opening a memory row until reading (RD) or writing (WR) in it.",
            "Niedriger ist schneller, meist etwas über tCL.", "Lower is faster, usually a bit above tCL.");
        H("tRP", "Takte, um eine offene Zeile zu schließen, bevor die nächste geöffnet werden kann.",
            "Cycles to close an open row before the next one can be opened.",
            "Niedriger ist schneller, oft gleich tRCD.", "Lower is faster, often equal to tRCD.");
        H("tRAS", "Mindestzeit, die eine Zeile offen bleiben muss.", "Minimum time a row must stay open.",
            "Niedriger ist schneller; sinnvoll ist etwa tCL + tRCD, zu knapp bringt nichts.", "Lower is faster; around tCL + tRCD makes sense, tighter gains nothing.");
        H("tRC", "Dauer eines ganzen Zeilen-Zyklus: öffnen, offen halten, schließen.", "Duration of a full row cycle: open, keep open, close.",
            "Nicht kleiner als tRAS + tRP.", "Not lower than tRAS + tRP.");
        H("tRFC|tRFC2|tRFC4|tRFCsb", "Dauer einer Auffrischung: so lange ist ein Teil des Speichers gesperrt. In Klammern die Zeit in Nanosekunden, die zählt. tRFC2 und tRFCsb sind die Varianten für feines Auffrischen und einzelne Bänke (DDR5).",
            "Duration of one refresh: this long part of the memory is blocked. In brackets the time in nanoseconds, which is what counts. tRFC2 and tRFCsb are the variants for fine-grained and single-bank refresh (DDR5).",
            "Niedriger ist schneller und bringt viel; wie tief es geht, hängt stark von den Speicherchips ab.", "Lower is faster and helps a lot; how low it goes depends strongly on the memory chips.");
        H("tRRDS|tRRDL", "Abstand zwischen dem Öffnen zweier Zeilen in verschiedenen (S, short) oder derselben Bankgruppe (L, long).",
            "Gap between opening two rows in different (S, short) or the same bank group (L, long).",
            "Niedriger ist schneller.", "Lower is faster.");
        H("tFAW", "Zeitfenster, in dem höchstens vier Zeilen geöffnet werden dürfen.", "Time window in which at most four rows may be opened.",
            "Niedriger ist schneller; 4 × tRRDS ist das sinnvolle Minimum.", "Lower is faster; 4 × tRRDS is the sensible minimum.");
        H("tWTRS|tWTRL", "Wartezeit nach dem Schreiben, bevor gelesen werden darf: andere (S) oder gleiche Bankgruppe (L).",
            "Wait after writing before a read is allowed: other (S) or same bank group (L).", "Niedriger ist schneller.", "Lower is faster.");
        H("tWR", "Wartezeit nach dem Schreiben, bevor die Zeile geschlossen werden darf.", "Wait after writing before the row may be closed.",
            "Niedriger ist etwas schneller, wirkt sich aber wenig aus.", "Lower is slightly faster but has little effect.");
        H("tRTP", "Wartezeit vom Lesen bis zum Schließen der Zeile.", "Wait from reading until the row may be closed.", "Niedriger ist schneller.", "Lower is faster.");
        H("tCWL", "Schreib-Latenz, das Gegenstück zu tCL beim Schreiben.", "Write latency, the counterpart of tCL for writing.",
            "Meist tCL oder knapp darunter.", "Usually tCL or slightly below.");
        H("tREFI", "Abstand zwischen zwei Auffrischungen.", "Interval between two refreshes.",
            "Hier ist höher besser: weniger Zeit für Auffrischen. Sehr hohe Werte nur mit kühlen Modulen, sonst drohen Fehler.",
            "Here higher is better: less time spent refreshing. Very high values only with cool modules, otherwise errors may occur.");
        H("tRDRDSCL|tWRWRSCL", "Mindestabstand zwischen zwei Lese- bzw. Schreibbefehlen in derselben Bankgruppe.",
            "Minimum gap between two read or two write commands in the same bank group.", "Niedriger ist schneller.", "Lower is faster.");
        H("tRDRDSC|tRDRDSD|tRDRDDD|tWRWRSC|tWRWRSD|tWRWRDD", "Abstand zwischen zwei Lese- (RDRD) bzw. Schreibbefehlen (WRWR): SC im selben Rank, SD auf einen anderen Rank desselben Moduls, DD auf ein anderes Modul.",
            "Gap between two read (RDRD) or write commands (WRWR): SC within the same rank, SD to another rank on the same module, DD to another module.",
            "Niedriger ist schneller. SD und DD zählen nur mit zwei Ranks oder vier Modulen.", "Lower is faster. SD and DD only matter with two ranks or four modules.");
        H("tRDWR|tWRRD", "Umschaltzeit von Lesen auf Schreiben (RDWR) bzw. von Schreiben auf Lesen (WRRD).",
            "Turnaround time from read to write (RDWR) or from write to read (WRRD).", "Niedriger ist schneller.", "Lower is faster.");
        H("Command Rate", "Wie oft der Speicher Befehle annimmt: 1T in jedem Takt, 2T in jedem zweiten.", "How often the memory accepts commands: 1T every cycle, 2T every second cycle.",
            "1T ist schneller; 2T ist mit vier Modulen oder sehr hohem Takt oft nötig.", "1T is faster; 2T is often needed with four modules or very high clocks.");
        H("Gear Down Mode", "Vereinfachte Befehlsübertragung, die hohe Takte stabiler macht und ungerade tCL auf gerade rundet.",
            "Simplified command transfer that makes high clocks more stable and rounds odd tCL up to even.",
            "Aus ist minimal schneller, an ist stabiler. Beides ist in Ordnung.", "Off is marginally faster, on is more stable. Both are fine.");
        H("Power Down", "Der Speicher legt sich in kurzen Pausen schlafen. Spart etwas Strom, kostet etwas Reaktionszeit.",
            "The memory sleeps during short pauses. Saves a little power, costs a little response time.",
            "Aus für die beste Leistung.", "Off for the best performance.");

        // ------------------------------------------------ Takte, Spannungen und Grenzen (AMD)
        H("Speichertakt", "Geschwindigkeit, mit der der Arbeitsspeicher gerade läuft. DDR überträgt doppelt pro Takt: 3 000 MHz sind DDR5-6000.",
            "Speed the memory is running at right now. DDR transfers twice per clock: 3,000 MHz is DDR5-6000.",
            "So hoch wie der Nenntakt der Module. Ist er niedriger, XMP bzw. EXPO im BIOS einschalten.", "As high as the rated speed of the modules. If it is lower, enable XMP or EXPO in the BIOS.");
        H("Speichertakt (MCLK)", "Echter Takt des Speichers. Bei DDR zählt doppelt: 3 000 MHz sind DDR5-6000.",
            "Actual memory clock. DDR counts twice: 3,000 MHz is DDR5-6000.",
            "Höher ist schneller, solange der Speichercontroller 1:1 mitläuft.", "Higher is faster as long as the memory controller runs 1:1.");
        H("Speichercontroller (UCLK)", "Takt des Speichercontrollers im Prozessor. 1:1 heißt: gleich schnell wie der Speicher.",
            "Clock of the memory controller in the processor. 1:1 means: as fast as the memory.",
            "1:1 ist am schnellsten. 1:2 erlaubt höhere Speichertakte, kostet aber Latenz.", "1:1 is fastest. 1:2 allows higher memory clocks but costs latency.");
        H("Infinity Fabric (FCLK)", "Takt der Verbindung zwischen den Prozessorkernen und dem Speichercontroller.",
            "Clock of the link between the processor cores and the memory controller.",
            "Ryzen 3000/5000: gleich MCLK (1:1), meist bis 1 800–2 000 MHz. Ryzen 7000/9000: etwa 2 000–2 100 MHz, unabhängig vom Speicher.",
            "Ryzen 3000/5000: equal to MCLK (1:1), usually up to 1,800–2,000 MHz. Ryzen 7000/9000: about 2,000–2,100 MHz, independent of the memory.");
        H("SoC-Spannung (VSOC)", "Spannung für Speichercontroller und Infinity Fabric.", "Voltage for the memory controller and Infinity Fabric.",
            "So niedrig wie stabil. Bei Ryzen 7000/9000 nicht über 1,30 V.", "As low as stable. On Ryzen 7000/9000 not above 1.30 V.");
        H("VDDP", "Spannung der Speicher-Schnittstelle im Prozessor.", "Voltage of the memory interface in the processor.",
            "Meist 0,9–1,0 V; der Standardwert passt fast immer.", "Usually 0.9–1.0 V; the default almost always fits.");
        H("VDD Misc", "Zusatzspannung für Teile des Speichercontrollers (Ryzen 7000/9000). Hilft manchmal bei sehr hohem Speichertakt.",
            "Extra voltage for parts of the memory controller (Ryzen 7000/9000). Sometimes helps at very high memory clocks.",
            "Standard (etwa 1,1 V), nur bei Bedarf anheben.", "Default (about 1.1 V), raise only if needed.");
        H("VDDG CCD|VDDG IOD", "Spannung der Fabric-Verbindung in den Kern-Chiplets (CCD) bzw. im I/O-Chip (IOD).",
            "Voltage of the fabric link in the core chiplets (CCD) or in the I/O die (IOD).",
            "Unter der SoC-Spannung, sonst meist Standard.", "Below the SoC voltage, otherwise usually default.");
        H("PPT (Leistung des Sockels)", "Höchste Leistung in Watt, die der Prozessor aus dem Sockel ziehen darf.", "Highest power in watts the processor may draw from the socket.",
            "Höher erlaubt mehr Takt unter Volllast, braucht aber eine gute Kühlung.", "Higher allows more clock under full load but needs good cooling.");
        H("PL1 (Dauer-Leistungsgrenze)", "Leistung, die ein Intel-Prozessor im Mittel über das Zeitfenster ziehen darf.", "Power an Intel processor may draw on average over the time window.",
            "Höher hält den Takt unter Dauerlast, braucht aber eine gute Kühlung.", "Higher keeps the clock under sustained load but needs good cooling.");
        H("PL2 (Kurzzeit-Leistungsgrenze)", "Leistung, die ein Intel-Prozessor kurz als Spitze ziehen darf.", "Power an Intel processor may draw briefly as a peak.");
        H("Drosselt ab", "Temperatur, ab der der Prozessor den Takt senkt, um sich zu schützen.", "Temperature at which the processor lowers its clock to protect itself.");
        H("TDC (Dauerstrom)", "Strom, den die Spannungsversorgung dauerhaft liefern darf.", "Current the voltage supply may deliver continuously.");
        H("EDC (Spitzenstrom)", "Strom, den die Spannungsversorgung kurz als Spitze liefern darf.", "Current the voltage supply may deliver briefly as a peak.");
        H("SMU-Firmware", "Firmware des Steuerchips im Prozessor, kommt mit dem BIOS.", "Firmware of the control chip in the processor, comes with the BIOS.",
            "Ein aktuelles BIOS bringt sie auf den neuesten Stand.", "A current BIOS brings it up to date.");

        // ------------------------------------------------ Arbeitsspeicher und Module
        H("Betriebsart", "Wie viele Speicherkanäle genutzt werden. Mit zwei Kanälen verdoppelt sich die Bandbreite.",
            "How many memory channels are used. Two channels double the bandwidth.",
            "Zweikanal: zwei Module in den Steckplätzen, die das Handbuch empfiehlt (meist A2 und B2).", "Dual channel: two modules in the slots the manual recommends (usually A2 and B2).");
        H("ECC", "Fehlerkorrektur im Speicher. Üblich in Servern und Arbeitsstationen, selten in Spiele-PCs.",
            "Error correction in memory. Common in servers and workstations, rare in gaming PCs.");
        H("Nenntakt der Module", "Takt, für den die Module ab Werk mit ihrem XMP- oder EXPO-Profil gebaut sind.",
            "Clock the modules are built for at the factory with their XMP or EXPO profile.",
            "Der Speichertakt sollte gleich sein. Liegt er darunter, XMP bzw. EXPO im BIOS einschalten.", "The memory clock should match. If it is lower, enable XMP or EXPO in the BIOS.");
        H("JEDEC-Grundwerte", "Sichere Standardwerte, mit denen jeder PC zuerst startet. Langsamer als das Profil der Module.",
            "Safe standard values every PC starts with. Slower than the module profile.",
            "Für volle Leistung XMP bzw. EXPO im BIOS einschalten.", "For full performance enable XMP or EXPO in the BIOS.");
        H("XMP-Profil*|EXPO-Profil*", "Vom Hersteller geprüfte, schnellere Einstellung der Module (XMP für Intel, EXPO für AMD, oft beides nutzbar).",
            "Faster module setting tested by the manufacturer (XMP for Intel, EXPO for AMD, often both work).",
            "Im BIOS einschalten, sonst laufen die Module nur mit den Grundwerten.", "Enable it in the BIOS, otherwise the modules run at base values only.");
        H("Speicherchips", "Hersteller der Chips auf dem Modul. Für Übertakter wichtig, weil die Chips bestimmen, wie weit Takt und Timings gehen.",
            "Maker of the chips on the module. Important for overclockers because the chips decide how far clock and timings go.",
            "Bei DDR5 gelten SK hynix (A- und M-Die) als besonders taktfreudig.", "For DDR5, SK hynix (A and M die) is considered especially good for overclocking.");
        H("Spannung (laut BIOS)", "Die Spannung, die das BIOS in seiner Tabelle meldet: meist Standard oder XMP/EXPO. Eine von Hand eingestellte Spannung steht dort oft nicht, Windows kann sie ohne Mainboard-Sensor nicht messen.",
            "The voltage the BIOS reports in its table: usually default or XMP/EXPO. A voltage set by hand is often missing there; Windows cannot measure it without a mainboard sensor.",
            "Standard: DDR4 1,2 V, DDR5 1,1 V. Mit XMP/EXPO üblich: DDR4 bis 1,35 V, DDR5 1,25–1,40 V.", "Default: DDR4 1.2 V, DDR5 1.1 V. Common with XMP/EXPO: DDR4 up to 1.35 V, DDR5 1.25–1.40 V.");
        H("Spannung (laut Firmware)", "Prozessor-Spannung aus der Firmware-Tabelle (SMBIOS). Oft ein fester Vorgabewert; die echte Kernspannung unter Last steht bei aktivem Sensor-Helfer unter „Takte, Spannungen und Grenzen“.",
            "Processor voltage from the firmware table (SMBIOS). Often a fixed default; the real core voltage under load is shown under “Clocks, voltages and limits” when the sensor helper is active.");
        H("gpu:Speichertakt", "Takt des Grafikspeichers und die Datenrate je Pin. Höher heißt mehr Bandbreite für Texturen und hohe Auflösungen.",
            "Clock of the graphics memory and the data rate per pin. Higher means more bandwidth for textures and high resolutions.");
        H("gpu:Temperaturgrenze", "Ab dieser Temperatur nimmt die Grafikkarte Takt zurück; bei der Notabschaltung schaltet sie sich zum Schutz ab.",
            "Above this temperature the graphics card reduces its clock; at the shutdown limit it switches off to protect itself.");
        H("Spannung der Module (min / max)", "Spannung der Speichermodule.", "Voltage of the memory modules.",
            "Standard: DDR4 1,2 V, DDR5 1,1 V. Mit XMP/EXPO üblich: DDR4 bis 1,35 V, DDR5 1,25–1,40 V.", "Default: DDR4 1.2 V, DDR5 1.1 V. Common with XMP/EXPO: DDR4 up to 1.35 V, DDR5 1.25–1.40 V.");

        // ------------------------------------------------ Prozessor
        H("Bevorzugte Kerne", "Die Kerne, die ab Werk am höchsten takten. Windows legt leichte Arbeit bevorzugt auf sie.",
            "The cores that clock highest from the factory. Windows puts light work on them first.",
            "Im BIOS „CPPC Preferred Cores“ eingeschaltet lassen.", "Keep “CPPC Preferred Cores” enabled in the BIOS.");
        H("Referenztakt", "Grundtakt (BCLK), aus dem alle anderen Takte berechnet werden.", "Base clock (BCLK) from which all other clocks are derived.",
            "100 MHz. Abweichungen kommen meist von einer Übertaktung.", "100 MHz. Deviations usually come from overclocking.");
        H("Microcode", "Interne Firmware des Prozessors. Kommt mit BIOS- und Windows-Updates und behebt Fehler und Sicherheitslücken.",
            "Internal firmware of the processor. Comes with BIOS and Windows updates and fixes bugs and security holes.",
            "Aktuell halten.", "Keep it up to date.");
        H("Cache-Aufbau|L3-Cache", "Schneller Zwischenspeicher im Prozessor. Je mehr L3-Cache, desto seltener muss er auf den langsameren Arbeitsspeicher warten.",
            "Fast buffer memory in the processor. The more L3 cache, the less often it has to wait for the slower main memory.",
            "Mehr ist besser, vor allem in Spielen (darum sind X3D-Modelle so schnell).", "More is better, especially in games (which is why X3D models are so fast).");
        H("Befehlssätze", "Zusätzliche Rechenbefehle des Prozessors. Programme nutzen sie, um bestimmte Aufgaben viel schneller zu erledigen.",
            "Additional instructions of the processor. Programs use them to do certain tasks much faster.");
        H("Virtualisierung", "Hardware-Hilfe für virtuelle Maschinen. Nötig für WSL, Hyper-V und Android-Apps.", "Hardware support for virtual machines. Needed for WSL, Hyper-V and Android apps.",
            "An, kostet nichts.", "On, it costs nothing.");
        H("Temperaturgrenze", "Ab dieser Temperatur nimmt der Prozessor Takt zurück.", "Above this temperature the processor reduces its clock.",
            "Ryzen 7000/9000 nutzen bis 95 °C absichtlich aus; das ist kein Fehler.", "Ryzen 7000/9000 deliberately use up to 95 °C; that is not a fault.");

        // ------------------------------------------------ Grafik
        H("Resizable BAR", "Der Prozessor kann den ganzen Grafikspeicher auf einmal ansprechen statt in kleinen Stücken.",
            "The processor can address the whole video memory at once instead of in small pieces.",
            "An (im BIOS „Above 4G Decoding“ und „Re-Size BAR“). Bringt in vielen Spielen ein paar Prozent.", "On (in the BIOS “Above 4G Decoding” and “Re-Size BAR”). Gains a few percent in many games.");
        H("PCI Express", "Version und Breite der Verbindung zur Grafikkarte. In Klammern die Verbindung gerade jetzt: im Leerlauf schaltet die Karte zum Stromsparen zurück, das ist normal.",
            "Version and width of the link to the graphics card. In brackets the link right now: at idle the card steps down to save power, that is normal.",
            "Unter Last die volle Breite (meist x16) in der höchsten Version, die Karte und Mainboard können.", "Under load the full width (usually x16) at the highest version card and board support.");
        H("Leistungsgrenze|Leistungsgrenze (Standard / Bereich)", "Höchste Leistung in Watt, die die Grafikkarte ziehen darf.", "Highest power in watts the graphics card may draw.",
            "Höher erlaubt mehr Takt, braucht aber mehr Kühlung und ein starkes Netzteil.", "Higher allows more clock but needs more cooling and a strong power supply.");
        H("Hardwarebeschleunigte GPU-Planung", "Die Grafikkarte verwaltet ihre Arbeit selbst statt über Windows. Etwas weniger Verzögerung.",
            "The graphics card schedules its own work instead of Windows. Slightly less latency.",
            "An. Für Frame Generation (DLSS 3 und neuer) sogar nötig.", "On. Even required for Frame Generation (DLSS 3 and newer).");
        H("Speicher-Integrität (HVCI)|Virtualisierungsbasierte Sicherheit", "Schutz gegen Schadsoftware in Treibern über Virtualisierung. Kann in manchen Spielen ein paar Prozent kosten.",
            "Protection against malware in drivers through virtualization. Can cost a few percent in some games.",
            "An lassen ist sicherer. Für die letzten Prozent abwägen, nicht blind ausschalten.", "Keeping it on is safer. Weigh it up for the last few percent, do not switch it off blindly.");
        H("Spielmodus", "Windows gibt dem laufenden Spiel Vorrang und hält Updates im Hintergrund zurück.", "Windows gives the running game priority and holds back background updates.",
            "An.", "On.");
        H("Optimierungen für Spiele im Fenstermodus", "Spiele im Fenster oder randlosen Fenster bekommen die schnellere Darstellung wie im Vollbild.",
            "Games in a window or borderless window get the faster presentation like in fullscreen.", "An.", "On.");
        H("Energiesparplan", "Wie aggressiv Windows Takt und Kerne zum Stromsparen zurücknimmt.", "How aggressively Windows reduces clocks and cores to save power.",
            "„Ausbalanciert“ reicht bei aktuellen Prozessoren. „Höchstleistung“ hält den Takt durchgehend hoch.", "“Balanced” is enough for current processors. “High performance” keeps the clock high all the time.");
        H("Secure Boot", "Startet nur geprüfte, signierte Systeme. Voraussetzung für Windows 11 und manchen Spiele-Schutz gegen Cheats.",
            "Only boots verified, signed systems. Required for Windows 11 and some game anti-cheat systems.", "An.", "On.");
        H("TPM", "Sicherheitschip für Verschlüsselung (BitLocker) und Windows 11.", "Security chip for encryption (BitLocker) and Windows 11.", "Version 2.0, eingeschaltet.", "Version 2.0, enabled.");
        H("Startmodus", "Wie das Mainboard Windows startet: modernes UEFI oder altes BIOS (Legacy).", "How the board starts Windows: modern UEFI or old BIOS (legacy).",
            "UEFI.", "UEFI.");
        H("Auslagerungsdatei", "Platz auf dem Laufwerk als Reserve, wenn der Arbeitsspeicher voll wird.", "Space on the drive as a reserve when memory runs full.",
            "Von Windows verwalten lassen, am besten auf der schnellsten SSD.", "Let Windows manage it, ideally on the fastest SSD.");

        // ------------------------------------------------ Bildschirm
        H("Variable Aktualisierungsrate (Windows)", "Der Bildschirm passt seine Bildwiederholrate an die Bildrate des Spiels an (G-SYNC, FreeSync). Keine Bildrisse und weniger Ruckeln.",
            "The display matches its refresh rate to the game's frame rate (G-SYNC, FreeSync). No tearing and less stutter.", "An.", "On.");
        H("Bildratenbereich (laut Monitor)", "Bereich, in dem die variable Bildrate wirkt. Darunter zeigt die Grafikkarte Bilder doppelt an (LFC).",
            "Range in which variable refresh works. Below it the graphics card shows frames twice (LFC).",
            "Je größer der Bereich, desto besser; unten 48 Hz oder weniger ist gut.", "The wider the range the better; 48 Hz or less at the bottom is good.");
        H("Farbtiefe", "Abstufungen je Farbe: 8 Bit sind 256 Stufen, 10 Bit sind 1 024 Stufen.", "Steps per colour: 8 bit are 256 steps, 10 bit are 1,024 steps.",
            "10 Bit für HDR, sonst reichen 8 Bit.", "10 bit for HDR, otherwise 8 bit is enough.");
        H("HDR", "Größerer Helligkeits- und Farbumfang.", "Wider range of brightness and colour.",
            "An, wenn der Bildschirm echtes HDR kann (ab etwa 600 cd/m² oder OLED).", "On if the display does real HDR (from about 600 cd/m² or OLED).");
        H("Auto HDR", "Windows rechnet ältere Spiele ohne HDR in HDR um.", "Windows converts older games without HDR to HDR.",
            "Geschmackssache; nur mit HDR-Bildschirm sinnvoll.", "A matter of taste; only useful with an HDR display.");
    }
}
