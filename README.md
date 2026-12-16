<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="README.en.md">English</a>

<img src="docs/icon.png" width="112" alt="Gimbo Bench">

# Gimbo Bench

**Wie schnell ist dein PC wirklich? Messen, vergleichen und auf Stabilität prüfen.**

Prozessor · Grafik · Arbeitsspeicher · Laufwerk · Punkte für jeden Test · Vergleich mit früheren Läufen, anderen PCs und allen Nutzern online · Stabilitätstest mit Live-Sensoren · ausführliche Systeminfo

[Download](../../releases/latest) · [Schnellstart](#schnellstart) · [Funktionen](#funktionen) · [Punkte](#so-entstehen-die-punkte) · [Änderungen](CHANGELOG.md)

<sub>Windows 10/11 (64 Bit) · Setup oder portabel · Deutsch und Englisch</sub>

</div>

![Übersicht](docs/screenshots/home.png)

## Schnellstart

1. Aus [Releases](../../releases/latest) **`Gimbo-Bench-Setup-….exe`** laden und ausführen: installiert für dein Benutzerkonto, ohne Administratorrechte, mit Startmenü-Eintrag und Deinstallation. Lieber ohne Installation? `Gimbo-Bench-….zip` entpacken und `Gimbo Bench.exe` starten. Mit
2. **Komplett-Test starten**. Prozessor, Grafik, Arbeitsspeicher und Laufwerk laufen nacheinander, das dauert ein paar Minuten.
3. Unter **Ergebnisse** steht jeder Test mit Messwert und Punkten, verglichen mit dem Referenz-PC, einem früheren Lauf, einem Ergebnis aus einer Datei oder aus der Online-Liste.
4. Wo stehst du? Die Seite **Online** zeigt die Ergebnisse aller Nutzer, die Übersicht ähnliche Systeme. Eigene Ergebnisse teilst du unter *Ergebnisse › Online teilen*.
5. Läuft der PC auch unter Dauerlast sauber? Der **Stabilitätstest** belastet einzelne Bauteile oder alles zusammen und zeigt Last, Takt, Temperatur und Leistung live.

> Für saubere Werte andere Programme schließen und den PC nicht nebenbei benutzen.
> Zeigt Windows eine SmartScreen-Warnung: *Weitere Informationen* → *Trotzdem ausführen*.

## Funktionen

| Bereich | Was es tut |
|---|---|
| **Prozessor** | Vier echte Arbeitslasten, je mit einem Kern und mit allen Kernen: Pfadverfolgung mit Live-Bild, Packen und Entpacken, Vektor-Physik (AVX), Verschlüsselung (AES, SHA). Jedes Ergebnis wird geprüft. Vor Prozessor-, Grafik- und Komplett-Test eine einstellbare Aufwärmphase, damit ein kalter Start nicht besser abschneidet |
| **Grafik** | Rechenleistung (FP32) und Bandbreite des Grafikspeichers über DirectX 11, bei mehreren Grafikkarten wählbar. Dazu die 3D-Weltenreise mit Unreal Engine 5: eine Kamerafahrt durch fünf Zonen auf echten Geländedaten (Bergwald mit Wasserfall und Tieren mit Fell, Steilküste im Gewitter, Hochland im Schnee, Canyon mit Sandsturm und Sprengung, Industriestadt bei Nacht im Regen) mit Nanite, Lumen und Raytracing, Hochskalierung und Wetter, am Ende ein Gesamtergebnis und jede Zone im Detail (FPS, 1 % und 0,1 % Tief, Ruckler, auffällige Stellen je Szene). Der genaue Bericht zeigt unter der Maus Zeit, Zone, Szene und Bildzeit, lässt sich zoomen, listet jede Szene und jeden Ruckler, zeigt die Verteilung der Bildzeiten und speichert alles als HTML-Seite oder CSV für Excel |
| **Arbeitsspeicher** | Lesen, Schreiben und Kopieren mit allen Kernen, Latenz und Latenz-Kurve über alle Cache-Stufen |
| **Laufwerk** | Große Dateien und kleine 4-KB-Blöcke, je mit vielen oder einzelnen Aufträgen, Lesen und Schreiben, direkt am Windows-Zwischenspeicher vorbei |
| **Stabilität** | Prozessor (mehrere Lastarten), Grafik, Grafikspeicher und Laufwerk einzeln oder zusammen, Burn-in, feste oder endlose Dauer, Rechenfehler werden erkannt, Abbruch bei Überschreiten der Temperaturgrenze (ab Werk 100 °C, einstellbar). Live-Kurven für Last, Takt, Temperatur und Leistung von Prozessor und Grafikkarte, mit Hotspot und Temperatur des Grafikspeichers. Grafikkarten von NVIDIA, AMD und Intel liefern ihre Werte über die Schnittstelle ihres Treibers, immer von der Karte, die getestet wird; andere Grafik zeigt Last und Grafikspeicher |
| **Ergebnisse** | Verlauf mit Suche und Filter. Vergleich Test für Test mit dem Referenz-PC, einem früheren Lauf, einem Ergebnis aus einer Datei oder aus der Online-Liste (die Auswahl ist danach gruppiert, jedes Ergebnis zeigt seine Herkunft), aufklappbar mit allen Messwerten. Das System-Setup steht Seite an Seite, Unterschiede sind hervorgehoben, auch der Takt während der Messung. Ergebnisse exportieren, importieren und als Bild teilen |
| **Online** | Ergebnisse aller Nutzer als Rangliste je Bereich, jeder PC einmal mit seinem besten Ergebnis, mit Suche nach Prozessor, Grafikkarte oder Speicher und deinem Platz. Nach jedem Test ähnliche Systeme (gleicher Prozessor, gleiche Grafikkarte, ähnliche Punktzahl), ein Klick stellt eines Test für Test neben dein Ergebnis. Teilen mit einem Klick, ohne Anmeldung und ohne Namen; jedes Ergebnis wird automatisch nachgerechnet. Details im [Ergebnis-Repo](https://github.com/Hiarni/Gimbo-Bench-Results) |
| **Systeminfo** | Prozessor mit Generation und Caches, Arbeitsspeicher mit Takt, eingestellten Timings, Fabric-Takt, Kanälen und Spannung, Grafikkarte mit Basis- und Boost-Takt, Übertaktung, Shadern, RT- und Tensor-Kernen, Bandbreite, Leistungs- und Temperaturgrenze, PCIe und Resizable BAR, Bildschirme mit nativer Auflösung, HDR, Farbtiefe und VRR-Bereich, Mainboard, Laufwerke, Akku bei Laptops (Zustand, Ladezyklen, Verbrauch), leistungsrelevante Windows-Einstellungen. Gegliedert nach Bereichen zum Anklicken, mit Suche und Kopieren je Karte. Live-Ansicht je Thread mit bevorzugten Kernen, und mit *Erweitert* alle Details: CPUID, Cache-Aufbau, Befehlssätze, ECC, Rang. Unklare Werte wie RAM-Timings erklären sich beim Darüberfahren, samt was am besten ist |
| **Sensoren** | Prozessor-Leistung in Watt ohne Freigabe, direkt von Windows 11. Nach einer einmaligen Freigabe: Prozessor-Temperatur und Kernspannung live in der Leiste oben und im Ergebnis jedes Laufs, dazu der Laufwerkszustand (SMART) von NVMe- und SATA-SSDs mit Temperatur, Lebensdauer, Betriebsstunden und geschriebener Datenmenge. Dafür richtet Gimbo Bench mit einer Windows-Abfrage einen kleinen Helfer unter *Programme* ein; in den Einstellungen lässt er sich wieder entfernen |
| **Für Übertakter** | Alle Speicher-Timings (primär, sekundär, tertiär, Command Rate, Gear Down), FCLK, UCLK und MCLK, SoC-, VDDP- und VDDG-Spannung, Leistungsgrenzen PPT, TDC und EDC sowie SPD der Module mit Chip-Hersteller, Herstellungsdatum, XMP und EXPO. Nur lesend, über den freien Treiber [PawnIO](https://pawnio.eu), bisher für AMD Ryzen; bei Intel die Leistungsgrenzen PL1 und PL2 und die Temperatur, ab der gedrosselt wird. Die Werte stehen auch im Vergleich |
| **Erklärt** | Jeder Test, jede Einheit und jede Punktzahl hat einen Hinweis unter dem Mauszeiger, Diagramme zeigen die Werte unter der Maus |
| **Infobereich** | Klick zeigt Auslastung, Takt und Temperaturen live, Rechtsklick öffnet ein Menü mit Tests und Seiten, Doppelklick das Fenster |

## So entstehen die Punkte

- **10 000 Punkte** je Test erreicht der Referenz-PC, ein fester Maßstab, gemessen am 07.12.2026: Ryzen 7 5700X, GeForce RTX 4070 SUPER, 64 GB DDR4-3200, MSI M450 (NVMe, PCIe 4.0).
- Doppelt so schnell gibt 20 000 Punkte, halb so schnell 5 000. Bei der Latenz zählt weniger Zeit als schneller.
- **Bereich** (Prozessor, Grafik, Speicher, Laufwerk): Mittelwert seiner Tests, so gerechnet, dass ein einzelner Ausreißer ihn nicht verzerrt.
- **Gesamtwert:** gewichtetes Mittel der Bereiche: Grafik 35 %, Prozessor 30 %, Laufwerk 20 %, Arbeitsspeicher 15 %.
- Der Strich in jedem Balken markiert den Referenz-PC, das Balkenende liegt bei 20 000.

## Screenshots

<table>
<tr>
<td width="50%"><img src="docs/screenshots/cpu.png" alt="Prozessor"><br><sub><b>Prozessor · Pfadverfolgung live</b></sub></td>
<td width="50%"><img src="docs/screenshots/results.png" alt="Ergebnisse"><br><sub><b>Ergebnisse · Vergleich Test für Test</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/results-system.png" alt="System-Setup im Vergleich"><br><sub><b>System-Setup Seite an Seite</b></sub></td>
<td width="50%"><img src="docs/screenshots/system.png" alt="Systeminfo"><br><sub><b>Systeminfo mit Live-Ansicht je Thread</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/stress.png" alt="Stabilitätstest"><br><sub><b>Stabilitätstest</b></sub></td>
<td width="50%"><img src="docs/screenshots/disk.png" alt="Laufwerk"><br><sub><b>Laufwerk</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/mem.png" alt="Arbeitsspeicher"><br><sub><b>Arbeitsspeicher · Latenz über die Cache-Stufen</b></sub></td>
<td width="50%"><img src="docs/screenshots/gpu.png" alt="Grafik"><br><sub><b>Grafik · 3D-Weltenreise in Entwicklung</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/system-oc.png" alt="Für Übertakter"><br><sub><b>Für Übertakter · Timings, Takte, Spannungen</b></sub></td>
<td width="50%"><img src="docs/screenshots/system-gpu.png" alt="Grafikkarte im Detail"><br><sub><b>Grafikkarte · Takte, Shader, Grenzen</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/online.png" alt="Online"><br><sub><b>Online · Ergebnisse aller Nutzer</b></sub></td>
<td width="50%"><img src="docs/screenshots/results-similar.png" alt="Ähnliche Systeme"><br><sub><b>Ähnliche Systeme online</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/tray-card.png" alt="Infobereich"><br><sub><b>Infobereich · Live-Karte</b></sub></td>
<td width="50%"><img src="docs/screenshots/gpu-tour.png" alt="Weltenreise"><br><sub><b>Weltenreise · Ergebnis je Welt (Beispiel)</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/system-smart.png" alt="Laufwerkszustand"><br><sub><b>Laufwerkszustand (SMART)</b></sub></td>
<td width="50%"><img src="docs/screenshots/settings.png" alt="Einstellungen"><br><sub><b>Einstellungen</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/gpu-report.png" alt="Bericht der Weltenreise"><br><sub><b>Weltenreise · genauer Bericht mit Zoom und Export (Beispiel)</b></sub></td>
<td width="50%"><img src="docs/screenshots/gpu-report-zone.png" alt="Bericht einer Zone"><br><sub><b>Bericht einer Zone · Szenen und Verteilung (Beispiel)</b></sub></td>
</tr>
</table>

<sub>Bildschirmfotos mit Beispieldaten.</sub>

## Datenschutz

- Gemessen wird nur auf deinem PC. Ergebnisse und Einstellungen bleiben in `%APPDATA%\Gimbo Bench`.
- Werte für Übertakter, Prozessor-Sensoren und SMART liest Gimbo Bench nur lesend, in einem eigenen Prozess mit Administratorrechten: entweder über den Sensor-Helfer, den du einmal freigibst (eine geschützte Kopie unter *Programme* und eine Windows-Aufgabe, nur für dein Konto erreichbar), oder auf Knopfdruck mit Windows-Abfrage.
- Ins Netz gehen nur die Update-Suche (Abfrage der neuesten Version bei GitHub; unter *Einstellungen › Update › Nur von Hand* nur noch auf Knopfdruck) und der Online-Vergleich: er lädt die öffentliche Ergebnisliste von GitHub und lässt sich unter *Einstellungen › Verlauf › Online-Vergleich* abschalten.
- Online geteilt wird nur, was du selbst absendest: Hardware, Messwerte, Punkte und leistungsrelevante Einstellungen, ohne Notiz, PC-Name, Seriennummern und Netzwerkdaten. Die App zeigt es vorher. Es braucht kein Konto, beim Ergebnis steht kein Name. Entfernen kannst du es jederzeit mit *Aus Online-Liste nehmen* in der App.
- Exportierte Ergebnisse enthalten Hardware, Messwerte und leistungsrelevante Einstellungen, aber keine Namen, Seriennummern oder Netzwerkdaten.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Bench"></p>

## Lizenz und Rechtliches

- [MIT-Lizenz](LICENSE) © 2026 Hiarni. Verwendete Bibliotheken und ihre Lizenzen: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- Bereitgestellt ohne Gewähr. Stabilitätstests belasten die Hardware stark; bei ungewöhnlichen Temperaturen abbrechen.
- Microsoft, Windows und DirectX sind Marken der Microsoft-Unternehmensgruppe. AMD, Ryzen, NVIDIA, GeForce und andere Namen gehören ihren jeweiligen Inhabern. Gimbo Bench ist ein unabhängiges Projekt und steht mit keinem davon in Verbindung.
