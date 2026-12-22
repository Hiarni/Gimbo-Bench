<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="README.en.md">English</a>

<img src="docs/icon.png" width="112" alt="Gimbo Bench">

# Gimbo Bench

**Wie schnell ist dein PC wirklich? Messen, vergleichen und auf Stabilität prüfen.**

Prozessor · Grafik · 3D-Test Wildwerk in Unreal Engine 5.9 · Arbeitsspeicher · Laufwerk · Punkte für jeden Test · Vergleich mit allen Nutzern online · Stabilitätstest mit Live-Sensoren · ausführliche Systeminfo

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Bench?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![Lizenz](https://img.shields.io/badge/Lizenz-MIT-f5a623)

[**Herunterladen**](../../releases/latest) · [**Alle Versionen**](../../releases) · [**Änderungen**](CHANGELOG.md)

<sub>Windows 10/11 (64 Bit) · Setup oder portable ZIP · Deutsch und Englisch</sub>

</div>

![Übersicht](docs/screenshots/home.png)

## Schnellstart

1. [Setup oder ZIP](../../releases/latest) laden und starten. Das Setup braucht keine Administratorrechte.
2. **Komplett-Test starten**: Prozessor, Grafik, Arbeitsspeicher und Laufwerk laufen in ein paar Minuten nacheinander.
3. **Ergebnisse** vergleicht jeden Test mit dem Referenz-PC, einem früheren Lauf oder einem Ergebnis aus der Online-Liste.
4. **Online** zeigt, wo du unter allen Nutzern stehst; teilen mit *Ergebnisse › Online teilen*.

> Für saubere Werte andere Programme schließen. SmartScreen-Warnung: *Weitere Informationen* → *Trotzdem ausführen*.

## Funktionen

| Bereich | Was es tut |
|---|---|
| **Prozessor** | Vier echte Arbeitslasten mit einem und allen Kernen: Pfadverfolgung, Packen, Vektor-Physik, Verschlüsselung |
| **Grafik** | Rechenleistung und Bandbreite des Grafikspeichers über DirectX 11 |
| **Wildwerk** | 3D-Test in Unreal Engine 5.9: Bergwald, Gießhalle und Fellmeer in einem Lauf, mit Lumen, Nanite, Raytracing, MegaLights, Volumenwolken und Strähnenfell; DLSS, FSR und XeSS samt Bildgenerierung; Bericht mit Bildzeiten, Rucklern und Export als HTML oder CSV; Zonen und Techniken einzeln schaltbar |
| **Arbeitsspeicher** | Lesen, Schreiben, Kopieren und Latenz über alle Cache-Stufen |
| **Laufwerk** | Große Dateien und 4-KB-Blöcke, am Windows-Zwischenspeicher vorbei |
| **Stabilität** | Prozessor, Grafik, Grafikspeicher und Laufwerk einzeln oder zusammen; erkennt Rechenfehler, stoppt an der Temperaturgrenze; Live-Kurven für Last, Takt, Temperatur und Leistung |
| **Ergebnisse** | Verlauf, Vergleich Test für Test samt System-Setup Seite an Seite, Export, Import, Bild zum Teilen |
| **Online** | Rangliste aller Nutzer je Bereich, ähnliche Systeme, teilen ohne Konto und ohne Namen |
| **Systeminfo** | Prozessor, Speicher mit Timings, Grafikkarte, Bildschirme, Laufwerke mit SMART, Akku, Windows-Einstellungen; mit Suche, Erklärungen und wählbarer Live-Aktualisierung |
| **Für Übertakter** | Alle Speicher-Timings, Takte, Spannungen, Leistungsgrenzen und SPD über den Treiber [PawnIO](https://pawnio.eu), nur lesend |
| **Updates** | Signiert und geprüft, auf Wunsch automatisch; Changelog eingebaut |

**Punkte:** Der Referenz-PC (Ryzen 7 5700X, RTX 4070 SUPER, 64 GB DDR4-3200, NVMe PCIe 4.0) hat 10 000 Punkte je Test; doppelt so schnell gibt 20 000. Gesamtwert: Grafik 35 %, Prozessor 30 %, Laufwerk 20 %, Arbeitsspeicher 15 %.

## Was geht, was nicht

- **Grafikkarten-Sensoren** (Temperatur, Hotspot, Takt, Leistung) von NVIDIA, AMD und Intel über deren Treiber; andere Grafik zeigt nur Last und Speicher.
- **Prozessor-Temperatur, Spannung und SMART** brauchen eine einmalige Freigabe für den Sensor-Helfer, Temperatur und Spannung zusätzlich PawnIO; die Prozessor-Leistung in Watt liefert Windows 11 auch ohne.
- **Werte für Übertakter** vollständig nur auf AMD Ryzen; bei Intel nur Leistungsgrenzen und Drosselgrenze. PawnIO installierst du selbst.
- **Wildwerk** lädt die App beim ersten Start nach (7,6 GB, beim Installieren rund 16 GB frei); der Download lässt sich anhalten und später fortsetzen. Punkte gibt es nur in der Referenzeinstellung: 2560 × 1440, Ultra, nativ, Raytracing an. „Grafik testen“ und der Komplett-Test messen immer so. Eigene Einstellungen messen ohne Punkte, ein Knopf setzt auf die Referenz zurück. Fehlt DLSS, FSR oder XeSS auf der Grafikkarte, sagt die App, womit gemessen wurde.

## Darauf ist Verlass

- Die Tests prüfen ihre Rechenergebnisse, online geteilte Ergebnisse werden zusätzlich nachgerechnet.
- Sensoren werden nur gelesen, nie geschrieben; der Stabilitätstest bricht an der Temperaturgrenze ab (ab Werk 100 °C).
- Updates werden nur mit gültiger Signatur des Gimbo-Schlüssels installiert.
- Kein Konto, keine Telemetrie. Ergebnisse bleiben in `%APPDATA%\Gimbo Bench`; geteilt wird nur, was du selbst absendest, ohne Namen, Seriennummern und Netzwerkdaten.
- Verbindet sich nur mit GitHub (Updates und Online-Liste, ersatzweise über jsDelivr), beim Teilen mit Cloudflare und beim Laden von Wildwerk mit hiarni.com; das Paket wird gegen eine fest eingebaute Prüfsumme geprüft. Der Online-Vergleich lässt sich abschalten.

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
<td width="50%"><img src="docs/screenshots/gpu.png" alt="Grafik"><br><sub><b>Grafik · Wildwerk und Bildeinstellungen</b></sub></td>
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
<td width="50%"><img src="docs/screenshots/gpu-tour.png" alt="Wildwerk"><br><sub><b>Wildwerk · Ergebnis je Zone (Beispiel)</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/system-smart.png" alt="Laufwerkszustand"><br><sub><b>Laufwerkszustand (SMART)</b></sub></td>
<td width="50%"><img src="docs/screenshots/settings-update.png" alt="Update und Changelog"><br><sub><b>Einstellungen · Update und Changelog</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/gpu-report.png" alt="Bericht der Weltenreise"><br><sub><b>Weltenreise · genauer Bericht mit Zoom und Export (Beispiel)</b></sub></td>
<td width="50%"><img src="docs/screenshots/gpu-report-zone.png" alt="Bericht einer Zone"><br><sub><b>Bericht einer Zone · Szenen und Verteilung (Beispiel)</b></sub></td>
</tr>
</table>

<sub>Bildschirmfotos mit Beispieldaten.</sub>

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Bench"></p>

## Lizenz

[MIT](LICENSE), ohne Gewähr: Stabilitätstests belasten die Hardware stark. Fremde Bestandteile und ihre Lizenzen stehen in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md); die PawnIO-Module liegen unter LGPL-2.1 bei, den PawnIO-Treiber lädst du selbst (dessen Bedingungen gelten). Nur auf eigenen PCs oder mit Erlaubnis verwenden.

## Bauen

```powershell
dotnet test app/tests/GimboBench.Core.Tests -c Release
dotnet publish app/src/GimboBench.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
```

.NET 10 SDK. Das Setup baut [Inno Setup 6](https://jrsoftware.org/isinfo.php) aus `installer/GimboBench.iss` (siehe `.github/workflows/build.yml`).
