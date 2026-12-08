<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

<img src="docs/icon.png" width="72" alt="Gimbo Bench">

# Änderungen

**Alle Neuerungen im Gimbo Bench, die neueste Version zuerst.**

[Download](../../releases) · [README](README.md)

</div>

## 1.0.1

- Setup als Hauptdownload: installiert für dein Benutzerkonto ohne Administratorrechte, mit Startmenü-Eintrag und Deinstallation; die portable ZIP gibt es weiter daneben
- Für Übertakter: alle Speicher-Timings (primär, sekundär, tertiär, Command Rate, Gear Down), FCLK, UCLK und MCLK, SoC-, VDDP- und VDDG-Spannung sowie die Leistungsgrenzen PPT, TDC und EDC, für AMD Ryzen 3000 bis 9000 über den freien Treiber PawnIO, nur lesend
- SPD der Speichermodule: Chip-Hersteller, Dichte, Ränge, Herstellungsdatum, JEDEC-Werte sowie XMP- und EXPO-Profile
- Systeminfo tiefer, auch ohne Treiber: CPUID-Kennung, Cache-Aufbau mit Assoziativität, alle Befehlssätze, Kern-Aufbau, bevorzugte Kerne (live mit ★ markiert), Referenztakt, ECC, Rang und Hersteller je Modul, Hinweis bei gemischten Modulen
- Timings, Takte und Spannungen werden mit jedem Lauf gespeichert und stehen im Vergleich unter *Erweitert* Seite an Seite
- Systemseite aufgeräumt: Karten ohne Lücken, lange Namen werden umgebrochen statt abgeschnitten

## 1.0.0

- Erste Version: Prozessor, Grafik, Arbeitsspeicher und Laufwerk messen, einzeln oder als Komplett-Test
- Punkte für jeden Test, Bereich und Gesamtwert, gemessen am Bezugs-PC mit 10 000 Punkten je Test; jede Einheit und jede Punktzahl ist erklärt
- Prozessor: Pfadverfolgung mit Live-Bild, Packen, Vektor-Physik und Verschlüsselung, je mit einem Kern und mit allen Kernen, jedes Ergebnis wird geprüft
- Stabilitätstest für Prozessor, Grafik, Grafikspeicher und Laufwerk, einzeln oder zusammen, mit Burn-in, endloser Dauer und Live-Kurven für Last, Takt, Temperatur und Leistung
- Ergebnisse mit Suche und Filter, Vergleich Test für Test mit dem Bezugs-PC, früheren Läufen oder anderen PCs, System-Setup Seite an Seite samt Takt während der Messung; Export, Import und Teilen als Bild
- Ausführliche Systeminfo: Prozessor, Arbeitsspeicher mit Takt und Kanälen, Grafikkarte, Bildschirme mit HDR, Farbtiefe und VRR-Bereich, Mainboard, Laufwerke und Windows-Einstellungen; Live-Ansicht je Thread, Suche und *Erweitert* mit allen Details für Übertakter
- Infobereich mit Live-Karte und Menü, Deutsch und Englisch, Update-Suche über GitHub
