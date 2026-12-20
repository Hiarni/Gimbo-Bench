<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

<img src="docs/icon.png" width="72" alt="Gimbo Bench">

# Änderungen

**Alle Neuerungen im Gimbo Bench, die neueste Version zuerst.**

[Download](../../releases) · [README](README.md)

</div>

## 1.9.4

- Prüf-Update: 20 Fehlerbehebungen aus einer weiteren Prüfung des ganzen Programms, vor allem bei Update, Online-Liste und Komplett-Test

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-20.svg" alt="20 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Konnte der Komplett-Test sein Ergebnis nicht speichern (Datei gesperrt, Platte voll), bleibt die rote Meldung stehen statt „Fertig“ |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Nach einem früheren Fehler nennt der Komplett-Test ausgefallene Bereiche wieder, und Hinweise erben nicht mehr den roten Punkt eines alten Fehlers |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Ist „Vorabversionen anbieten“ aus, werden Betas weder angeboten noch automatisch installiert |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Versionen mit unbekanntem Zusatz (etwa -test) gelten nicht mehr als fertige Version, der Release-Bau nimmt nur noch alpha, beta, rc, pre und preview an |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Scheitert ein automatisches Update, zeigt Gimbo Bench einen Hinweis, statt still auf der alten Version zu bleiben |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die neue Programmdatei wird vor dem Austausch fest auf die Platte geschrieben: ein Stromausfall direkt danach hinterlässt keine leere EXE |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Auch ein Update aus einer lokalen Datei braucht eine passende Prüfsumme, ungenutzte Update-Wege ohne Signaturprüfung sind entfernt |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Meldungen direkt nach dem Start (Einstellungen oder Ergebnisdatei unlesbar oder gesperrt) zeigen den roten Punkt und überschreiben sich nicht mehr gegenseitig |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Nach einem Prozessor-Umbau lassen sich ältere Läufe wieder teilen: maßgeblich sind die Threads des damaligen Prozessors |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Hat ein anderer Nutzer dieselbe Hardware und mehr Punkte, bleibt dein geteiltes Ergebnis trotzdem in der Online-Liste und mit „DEINS“ markiert |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Eigene geteilte Läufe erscheinen unter „Ähnliche Systeme“ nicht mehr als Ergebnisse anderer Nutzer |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online aus- und wieder einschalten füllt „Ähnliche Systeme“ auf der Übersicht sofort wieder |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Eine unlesbare Ergebnisdatei meldet sich beim Start (die alte liegt als „results.json.kaputt-…“ daneben) und streicht keine geteilten Ergebnisse mehr aus der Merkliste |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Läufe mit unplausiblem Datum (Uhr des PCs falsch) sagen gleich, warum sie sich nicht teilen lassen, statt stundenlang „wird geprüft“ zu zeigen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | „Vergleichen“ in der Online-Liste stellt ein eingelesenes Ergebnis mit derselben Kennung daneben, statt es nur zu öffnen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Im Komplett-Test ausgefallene Bereiche werden in beiden Sprachen gespeichert, nicht mehr halb übersetzt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Prozessornamen eingelesener Ergebnisse sind im Verlauf so kurz wie in der Online-Liste |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Grafikspeicher-Test gibt jedem Block ein eigenes Muster und erkennt so auch Adressfehler zwischen Blöcken |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Das Laufwerk lässt sich auf der Stabilitätstest-Seite nicht mehr umstellen, während ein anderer Test läuft |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Mit einer von Hand gewählten Zweitkarte stockt das Fenster nach dem Test nicht mehr: ihre Angaben werden vorab im Hintergrund gelesen |

</details>

## 1.9.3

- Neues App-Icon ohne das kleine G: nur noch der Tacho auf Orange, im Programm, im Setup und auf der Über-Seite

## 1.9.2

- Changelog im Programm: Unter Einstellungen › Update stehen die Neuerungen dieser Version und aller früheren, zum Aufklappen und auch ohne Internet. Ist ein Update da, zeigt eine Karte gleich seine Neuerungen

## 1.9.1

- Signierte Updates: Jedes Release ist mit dem Gimbo-Schlüssel signiert, und Gimbo Bench installiert nur noch Updates mit gültiger Signatur. Ein übernommenes GitHub-Konto allein kann so kein falsches Update verteilen. Die Prüfsummen beider Dateien stehen in den Release-Notizen

## 1.9.0

- Großes Prüf-Update: über 180 Fehlerbehebungen aus einer gründlichen Prüfung des ganzen Programms, von der Messung über Stabilitätstest, Sensoren und Systeminfo bis zu Online-Liste, Update und Setup
- Noch sicherer Sensor-Helfer: Er läuft im Systemkonto von Windows statt in deinem Benutzerkonto, damit kein anderes Programm ihm Programmteile unterschieben kann. Nach dem Update einmal unter Einstellungen › Sensoren „Auffrischen“ klicken
- Testversion 3: Die Grafik-Rechentests messen genauer (echte Daten im Grafikspeicher, Aufwärmen vor dem Einmessen), der Referenz-PC ist neu gemessen. Ältere Ergebnisse bleiben sichtbar, für Vergleich und Online-Liste bitte neu messen
- Geteilte Ergebnisse verschwinden beim Löschen auch aus der Online-Liste, und mit verkürzten Messeinstellungen lässt sich nicht mehr teilen
- Stabilitätstest: Temperaturgrenze ab Werk 100 °C (einstellbar bis 110 °C), abgebrochen wird erst beim Überschreiten; fehlt eine Temperatur, zeigt ein gelber Hinweis, dass die Grenze gerade nicht schützt

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-180.svg" alt="180 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Der Sensor-Helfer liefert auch bei einem Standardkonto Werte, das beim Einrichten das Administrator-Passwort eingibt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ergebnisse speichern Energiesparplan, Stromversorgung und Bildschirme vom Zeitpunkt der Messung statt vom Programmstart; Momentwerte des Akkus landen nicht mehr im Ergebnis |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Einzelkern-Test prüft bei Intel-Prozessoren mit Leistungs- und Effizienzkernen jeden Kern genau einmal und nennt bei einem Fehler den richtigen Kern |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Eine nach einem Absturz beschädigte Shader-Datei wird neu übersetzt, statt alle Grafiktests dauerhaft scheitern zu lassen |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | 3D-Welten zählen nicht im Grafikwert, damit er in der App und online gleich ist; ihre Bilder pro Sekunde und Punkte zeigen sie weiter |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Grafikspeicher einer ausgebauten Karte erscheint nicht mehr neben dem der eingebauten |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Der Speichertakt nennt auch DDR und DDR2 |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Das Fenster friert nicht mehr ein, während Windows den Sensor-Helfer startet |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Eine versehentlich gewählte riesige Datei wird beim Einlesen sofort abgelehnt, statt die App hängen zu lassen |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Deinstallieren entfernt nicht mehr den Autostart einer portablen Kopie |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Der Hinweis „Gilt nach einem Neustart“ erscheint auch beim Wechsel der Sprache auf „Automatisch“ |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Die App erkennt einen Sensor-Helfer aus einer älteren Version und bittet ausdrücklich ums Auffrischen, weil die alte Einrichtung eine Sicherheitslücke hat |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Auffrischen und Entfernen beenden einen laufenden Sensor-Helfer zuverlässig, statt an seinen gesperrten Dateien zu scheitern |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Eine ältere App in einem anderen Windows-Konto ersetzt einen neueren Sensor-Helfer nicht mehr durch ihre ältere Fassung |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Die App nimmt Werte nur vom echten Sensor-Helfer an, nicht von einem Programm, das sich als Helfer ausgibt |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Deinstallieren fragt nur nach Adminrechten, wenn dieses Konto den Sensor-Helfer eingerichtet hat, und räumt seine entpackten Dateien mit weg |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Der Render-Test misst bei kurzer Dauer und auf einem Kern nicht mehr je nach Bildausschnitt bis zu 40 % zu hoch oder zu niedrig |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Variable Bildrate über HDMI 2.1 wird richtig erkannt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Gestapelte DDR4-Module (3DS) zeigen ihre volle Größe |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Die Start-Knöpfe der einzelnen 3D-Welten reagieren wieder |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Das Diagramm der Weltenreise stürzt bei einer abgebrochenen Welt nicht mehr ab |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein Lauf mit nur einer 3D-Welt zeigt in der Liste ihre Punkte statt 0 |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Fortschrittsbalken zeigen wieder den Farbverlauf der App |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Intel-Prozessoren zeigen ihre Temperatur auch dann, wenn sie genau an der Höchsttemperatur drosseln |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | AMD-Sensoren frieren nicht mehr minutenlang ein, wenn ein anderes Hardware-Programm den Zugriff gerade hält |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Der erste Watt-Wert nach einer Pause ist kein Mittelwert über die ganze Pause mehr |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ältere Intel-Prozessoren ohne Energiezähler zeigen trotzdem ihre Temperatur |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Threadripper mit nicht durchgehend bestückten Chiplets zeigen die richtigen CCD-Nummern |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Laufwerke hinter einer Lücke in der Nummerierung und Laufwerke mit ungewöhnlichem Namen fehlen nicht mehr in der Zustandsanzeige |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Ein zweiter Start holt das schon laufende Fenster zuverlässig nach vorn |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Lässt sich der Schutz vor doppeltem Start nicht anlegen, startet die App trotzdem, statt sich wortlos zu schließen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Schwache Systeme (Grafik im Prozessor, Festplatten) können online teilen; Werte außerhalb dessen, was die Online-Liste annimmt, meldet die App schon vor dem Senden |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Reißt beim Teilen die Verbindung ab, zeigt die App eine Meldung statt nichts |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Der Online-Schlüssel geht nur noch an den Gimbo-Bench-Server, auch wenn die heruntergeladene Online-Liste eine andere Adresse nennt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Exportierte Ergebnisse enthalten in Fehlertexten keinen Profilpfad mit dem Windows-Benutzernamen mehr |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Geteilte Ergebnisse tragen keine Akku-Werte aus älteren Läufen und statt eines selbst benannten Energiesparplans „eigener Plan“ |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Updates ohne Prüfsumme von GitHub werden nicht mehr eingespielt |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Läuft die App tagelang im Infobereich, sucht sie alle 6 Stunden nach Updates statt nur beim Start |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Das Symbol im Infobereich zeigt beim Darüberfahren den laufenden Test statt des vorigen |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die Karte am Infobereich sitzt auch bei Bildschirmen mit verschiedener Skalierung richtig |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Sind die Einstellungen beschädigt, bleibt der Online-Schlüssel erhalten und geteilte Ergebnisse lassen sich weiter entfernen |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Grafikspeicher-Test belegt nur noch freien Grafikspeicher; Windows lagert nichts mehr in den Arbeitsspeicher aus |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Stürzt der Grafiktreiber unter Last ab, zählt das als Grafikfehler statt als Abbruch |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Die gewählte Grafikkarte bleibt gewählt, auch wenn Windows die Reihenfolge der Karten ändert |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ohne Grafiktreiber (z. B. in einer virtuellen Maschine) misst die App keine Windows-Ersatzgrafik mehr als Grafikkarte |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Eine beschädigte Shader-Datei mit richtiger Größe wird erkannt und neu übersetzt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Die Übertakter-Werte werden sicher gespeichert und überstehen einen Absturz beim Schreiben |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Speicherfehler aus dem letzten Durchgang zählen auch, wenn der Test genau dann endet |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Kann der Einzelkern-Test keinen Kern festhalten (z. B. Process Lasso), sagt er das statt „Kern 5 von 8“ |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Laufzeit und „Stabil seit …“ stimmen auch in der Nacht der Zeitumstellung |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Ein Speichermangel beim Start eines Prozessor-Threads beendet nicht mehr die App |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Die Hinweise nennen die Schreibmenge des Laufwerkstests und die Temperaturgrenze für den Prozessor |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Eine hängende Welt wird nach einer Zeitgrenze beendet, und beim Schließen der App läuft keine Welt weiter |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Eine abgestürzte Welt meldet einen Fehler statt „abgebrochen“ |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Welt-Beschreibungen dürfen kein Programm und kein Bild außerhalb ihres Ordners nennen |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Die NVIDIA-Schnittstelle wird nach einer erfolglosen Kartensuche sauber abgemeldet |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Mit mehreren NVIDIA-Karten stehen Hotspot, Basistakt und Übertaktung nicht mehr bei der falschen Karte |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Intel-Grafik zeigt Watt auch, wenn der Treiber den Zähler der ganzen Karte nicht zählt |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ältere AMD-Karten (z. B. RX 580) bekommen ihre Live-Werte über den älteren Weg |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | NVIDIA-Bibliotheken werden nur aus dem Windows-Ordner geladen |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Ungleich große Kernblöcke (z. B. Ryzen AI 9 HX 370) stehen als „4 + 8 Kerne“ statt „je 6“ |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Ein Rechenfehler im Stresstest erscheint in der englischen Oberfläche auf Englisch |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Knöpfe nur mit Symbol haben einen Namen für Bildschirmleser |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Gelöschte oder aus dem Verlauf gefallene geteilte Ergebnisse bleiben nicht mehr unentfernbar online stehen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein Komplett-Test mit fehlendem Bereich zeigt keinen Gesamtwert mehr, in der Liste wie in der Übersicht |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Übersicht, Vorwerte und Rang zählen nur Ergebnisse der aktuellen Testversion |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Gelöschte Ergebnisse verschwinden auch aus den Zeilen und Kurven der Testseiten |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | „Ähnliche Systeme“ und der Platz in der Online-Liste beziehen sich nur auf vollständige Ergebnisse |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | „Vergleichen“ auf der Übersicht nimmt das Ergebnis, für das die Liste gilt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Der gewählte Vergleichspartner bleibt beim Neuladen der Liste erhalten |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Im Vergleich steht auch der Fehler der rechten Seite |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Seiten tauschen geht nicht mehr mit einem Online-Ergebnis, das nicht in der eigenen Liste steht |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Das Teilen-Bild zeigt bei einer einzelnen 3D-Welt deren Punkte statt 0 |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Die Online-Liste zeigt „keine Treffer“ nur bei einer Suche, „noch leer“ nur ohne Ergebnisse dieser Testversion |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ein Fehler in einem einzelnen Speicher-, Laufwerks- oder Grafik-Rechentest kostet nicht mehr die übrigen Ergebnisse |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Grafikspeicher-Test liest echte Zufallsdaten statt leeren Speicher |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Grafik-Rechentest wärmt den Shader vor dem Einmessen an und wartet nach Zeit statt nach fester Zahl |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Speicher-Schreibtest ohne AVX schreibt am Cache vorbei wie mit AVX |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Eine 3D-Welt mit unsinniger Laufzeit in ihrer Beschreibung bricht die Zeitgrenze nicht mehr |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Geöffnete Online-Ergebnisse sammeln sich nicht mehr unbegrenzt im Speicher |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die Vorführung lässt keine Datei im Temp-Ordner zurück |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online-Liste: ein entferntes Ergebnis lässt sich nicht mehr über eine leicht veränderte Kennung wieder einreichen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online-Liste: fremde Webseiten können nicht mehr über den Browser ihrer Besucher Ergebnisse senden |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online-Liste: ein Entfernen geht bei vollem Eingang nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Verkürzte Einstellungen sperren das Teilen nur noch für die Tests, die sie betreffen |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Der Komplett-Test nennt auch einzelne Tests, die nicht gemessen werden konnten |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Der Speichertest nimmt höchstens die Hälfte des freien Arbeitsspeichers |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | SATA-SSDs von WD und SanDisk zeigen keine feste Lebensdauer von 100 % mehr |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Ton am Ende kommt auch beim Stabilitätstest |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Läuft Gimbo Bench schon als Administrator, startet keine zweite Instanz mehr |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Weniger Ergebnisse aufheben fragt vorher, wenn dadurch Ergebnisse gelöscht würden |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die Beschreibung der automatischen Updates sagt, dass das Programm dabei kurz neu startet |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Eine von Hand zu lang eingetragene Aufwärmzeit wird auf 2 Minuten begrenzt |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Vorführung und Screenshots überschreiben nicht mehr die echten Einstellungen samt Online-Schlüssel |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein geteiltes Ergebnis lässt sich immer löschen; online entfernt wird es sofort oder, ohne Verbindung, beim nächsten Start |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Geteilte Ergebnisse werden auch bei ausgeschalteter Online-Liste erkannt und beim Löschen online entfernt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online-Liste: zusätzliche Bremse je IPv6-Netz und eine Tagesgrenze für alle; Müll und Entfernen zählen nicht zu ihr |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Online-Liste: zwei gleichzeitig geteilte Ergebnisse gehen nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Teilbar ist ein Ergebnis nur mit den Einstellungen vom Start des Tests und nur, wenn der Speichertest nicht verkleinert wurde |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Werte auf den Testseiten verschwinden nicht mehr, wenn ein anderes Ergebnis gelöscht wird |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ein Komplett-Test ohne Gesamtwert sagt, welcher Bereich unvollständig ist |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Das Live-Feld zeigt keine Werte eines anderen Tests mehr und immer die passende Einheit |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Der Gesamtwert erscheint auch im Vergleich mit dem Referenz-PC |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Diagramme zeigen fehlende Messwerte als Lücke statt als Einbruch auf 0 |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die Rückfrage beim Verkleinern des Verlaufs nennt die richtige Zahl |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Vergleichszeilen lassen sich mit der Tastatur aufklappen; Listen, Auswahlfelder und Kacheln haben Namen für Bildschirmleser |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Lange Hinweise und Fehlertexte werden umgebrochen statt abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein harmloser Hinweis beim Einlesen erscheint nicht mehr als Fehler |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Kleine Punkte-Ringe zeichnen keine Striche mehr durch die Mitte |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Technik-Abzeichen der 3D-Welten sind übersetzt, der Referenz-PC nennt die neue Messung |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | In der Vorführung startet kein Stabilitätstest mehr mit echter Volllast und ohne Temperaturschutz |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Ist kein Grafikspeicher frei, bricht der Test ab, statt ihn ungeprüft „stabil“ zu nennen |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Von Hand beendet heißt es „Keine Fehler in …“, „Stabil“ nur nach der ganzen gewählten Dauer |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Die markierte Vorgabe passt immer zur gewählten Dauer, ein zweiter Klick setzt sie nicht mehr still zurück |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Geteilte Ergebnisse werden 14 Tage lang auch ohne Online-Liste beim Löschen online entfernt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Löschen während des Teilens entfernt das Ergebnis auch online wieder |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Über GitHub geteilte Ergebnisse: die Rückfrage sagt ehrlich, dass sie online bleiben |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Das Entfernen online bleibt nicht an einem dauerhaften Fehler hängen und lässt die Knöpfe nicht warten |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Eine kaputte Einstellungsdatei behält auch die Liste geteilter und zu entfernender Ergebnisse |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Geöffnete Online-Ergebnisse: das älteste fliegt zuerst aus dem Speicher, nicht das zuletzt verglichene |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Vergleichen beim eigenen Online-Eintrag öffnet das eigene Ergebnis |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die Vorführung öffnet keine fremden GitHub-Einträge mehr |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein kurzer Serverfehler streicht keinen Entfernen-Auftrag mehr, er wird später erneut gesendet |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Einmal gesendete Ergebnisse werden beim Löschen immer auch online entfernt, auch nach einer älteren Online-Liste oder mit ausgeschalteter Liste |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Die Lösch-Frage nennt nur noch Ergebnisse „online geteilt“, die es sichtbar sind |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Vergleichen beim eigenen Online-Eintrag zeigt das Ergebnis auch bei aktivem Filter |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Eine kaputte Einstellungsdatei behält auch die gesendeten, noch nicht angenommenen Ergebnisse |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Grafiktests laufen immer auf der Karte, die im Ergebnis steht, auch nach dem Ein- oder Ausstecken einer Grafikkarte |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | „Ähnliche Systeme“ verliert keine Treffer mehr an ältere Ergebnisse desselben PCs |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Grafik im Prozessor ohne Modellnummer gilt nicht mehr als „gleiche Grafikkarte“ |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Derselbe PC steht nicht mehr doppelt in der Rangliste, wenn er in zwei Sprachen geteilt wurde |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Kann die Online-Liste nicht zwischengespeichert werden, gilt die frisch geladene trotzdem |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Eine zwischengespeicherte Online-Liste mit Datum in der Zukunft wird wieder neu geladen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Mit einer alten Online-Liste aus dem Zwischenspeicher verliert ein gesendetes Ergebnis seinen Schutz beim Löschen nicht mehr |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | „Aus der Online-Liste nehmen“ trägt das Ergebnis sofort überall aus; erneutes Teilen sagt ehrlich, dass die Prüfung es nicht mehr annimmt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Entfernen nimmt die Adresse des Online-Dienstes aus einer frischen Liste, ein Auftrag fällt nach einem Umzug nicht mehr weg |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Teilen prüft die Threads wie die Online-Prüfung, bei auf weniger Kerne begrenztem Start kommt die Meldung schon in der App |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ändert sich die Liste der Grafikkarten, folgen Auswahl, Live-Werte und Temperaturgrenze im Stresstest |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Bei automatischer Wahl nennt das Ergebnis die Karte, auf der wirklich gemessen wurde |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Die Ergebnisseite schreibt nicht mehr bei jedem Klick die Einstellungen und den Autostart neu |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Scheitert das Herausnehmen aus der Online-Liste (z. B. anderer Schlüssel), zählt das Ergebnis nach der nächsten Prüfung wieder als geteilt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Über GitHub geteilte Ergebnisse werden auch kurz nach dem Start richtig erkannt und nicht als entfernt markiert |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Das Entfernen nimmt nie die Adresse aus einem alten Notfall-Stand und lädt die Liste höchstens alle 10 Minuten |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Der Grafikkarten-Name im Ergebnis bleibt gleich, solange sich die Karten nicht ändern, und verwechselt ähnliche Modelle nicht |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Ein Rechenfehler im Kompressionstest zählt im Stresstest als Fehler, statt den Thread still zu beenden |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Testtext wird nur einmal angelegt, nicht einmal je Thread |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Wird die Online-Liste ausgeschaltet, springt die Ergebnisseite vom ausgeblendeten Reiter zurück |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Der Hinweis am Teilen-Knopf passt zu dem, was er gerade tut |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | „Nur im Infobereich starten“ ist nur mit dem Symbol im Infobereich wählbar |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Bildschirmleser nennen Schalter, Auswahlfelder und Knöpfe mit ihrem Titel, die Online-Liste ist mit Tab ganz erreichbar |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein gescheitertes Herausnehmen aus der Online-Liste wird jetzt zuverlässig erkannt, auch wenn sonst niemand etwas teilt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Löschen nach dem Herausnehmen entfernt das Ergebnis online sicher mit, falls das Herausnehmen gescheitert war |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Eine gesperrte Ergebnisdatei löscht nicht mehr die gemerkten geteilten Ergebnisse |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Das Speichern nach einem Test hängt nicht mehr an einer langsamen oder kaputten Windows-Abfrage; alle Systemabfragen haben ein Zeitlimit |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Erklärungen passen zur Zeile: Prozessor-Spannung, Grafikspeicher-Takt und Temperaturgrenze der Grafikkarte haben eigene Texte |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | PCs mit mehreren Prozessoren und VMware-VMs zeigen die richtige Kernzahl statt einer Zeile je Sockel |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | DDR3 mit älterer Firmware zeigt den richtigen Speichertakt statt der Hälfte |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Laptops mit verlötetem LPDDR zeigen keine falsche Kanal-Zahl mehr, „Default string“ erscheint nicht mehr als System-Name |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Bildschirmleser nennen Knöpfe in den Einstellungen wieder mit ihrem eigenen Text |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Alte entpackte Programmdateien im Temp-Ordner und abgebrochene Update-Downloads werden aufgeräumt, auch beim Deinstallieren |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Die Temperaturgrenze bricht erst beim Überschreiten in ganzen Grad ab; Vorgabe für den Prozessor 100 °C (auch eine alte 95 wird einmalig angehoben), wählbar bis 110 °C. Ryzen 7000/9000 und viele Intel-Prozessoren, die absichtlich bis 95–110 °C regeln, schaffen damit ein „Stabil“; die Abbruch-Meldung sagt, dass sich die Grenze anheben lässt |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Fehlt die Temperatur von Prozessor oder Grafikkarte (Helfer fehlt oder ausgefallen, Prozessor oder Treiber ohne Sensor), sagt der Stresstest deutlich, dass die Grenze gerade nicht schützt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Bei mehreren NVIDIA-Karten stammen Speicher, Leistungsgrenze, PCIe und vBIOS von der Karte, die im Ergebnis steht, nicht von der ersten |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | DDR3 mit krummem Nenntakt (z. B. 2133) meldet nicht mehr fälschlich „läuft langsamer“ |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Abfragen zu Laufwerken, TPM und Speichermodulen haben ein Zeitlimit und können den Start nicht mehr aufhalten |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ist die Ergebnisdatei gesperrt, bekommen in dieser Sitzung geteilte Ergebnisse trotzdem ihr Abzeichen „GETEILT“ |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation entfernt die entpackten Programmdateien im richtigen Temp-Ordner |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Die Grafikkarte lässt sich während eines Tests oder Stresstests nicht mehr wechseln: Punkte und Temperaturgrenze gehören immer zur belasteten Karte |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Die Temperaturkurven reichen bis 110 °C, der Hinweis „keine Grafik-Temperatur“ erscheint nur mit Grafiklast |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Wer während des Komplett-Tests Messzeit oder Testgröße verkürzt, kann das Ergebnis nicht mehr teilen |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ein abgelehntes Herausnehmen aus der Online-Liste wird wieder erkannt (die Liste wird dafür höchstens stündlich erneuert) |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Der Prozessortest ohne „Ein Kern“ und „Alle Kerne“ startet nicht ins Leere, sondern sagt, was fehlt |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Das Update tauscht die Programmdatei mit Wiederholung, wenn ein Virenscanner sie kurz festhält |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Laufwerke fehlen nach dem Hochfahren nicht mehr, wenn Windows sie langsam meldet; die Übersicht zeigt das Systemlaufwerk statt fest C: |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Ist neben der Prozessor-Grafik eine NVIDIA-Karte eingebaut, stehen im Ergebnis der Prozessor-Grafik nicht mehr deren Werte; bei mehreren NVIDIA-Karten keine Takte einer anderen Karte |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | „Auslesen“ von Timings und Spannungen läuft nur noch auf AMD Ryzen; ältere AMD-Prozessoren bekommen einen klaren Hinweis statt eines Treiberfehlers |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ob ein Herausnehmen aus der Online-Liste gescheitert ist, wird jetzt auch bei falsch gehender PC-Uhr richtig erkannt (Zeit des Servers) |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ein Test kurz nach dem Hochfahren wartet im Hintergrund auf die Hardware-Angaben, statt beim Speichern das Fenster einzufrieren; Abbrechen in dieser Zeit startet ihn nicht mehr |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Die automatische Update-Suche läuft wieder, nachdem die Uhr einmal in der Zukunft stand; scheitert beim Update auch das Zurücklegen, wird die alte Datei kopiert |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Verlaufskurven ohne Messwerte zeigen keine erfundene Skala mehr |

</details>

## 1.5.1

- Sicherer Sensor-Helfer: Er lädt seine Programmteile nur noch aus einem Ordner, in den allein Administratoren schreiben dürfen. Nach dem Update einmal unter Einstellungen › Sensoren „Auffrischen“ klicken

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-10.svg" alt="10 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ergebnisse und Einstellungen werden so gespeichert, dass ein Stromausfall oder Bluescreen kurz danach den Verlauf nicht mehr leeren kann |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | Lassen sich die Einstellungen nicht speichern, bricht das Teilen ab, statt ein Ergebnis zu senden, das sich danach nie mehr entfernen ließe |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Die Übersicht vergleicht nur vollständige Messungen: ein schneller Lauf nur mit einem Kern oder ohne Schreibtests zeigt kein „−23 %“ mehr, obwohl nichts langsamer wurde |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Der Modus „Hitze“ rechnet wieder fast nur Fließkomma und belastet den Prozessor dadurch stärker; vorher bremsten ständige Speicherbereinigungen alle Threads |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Testdateien des Laufwerkstests, die nach Bluescreen oder Stromausfall liegen blieben (bis 16 GB), werden beim nächsten Test gelöscht |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Ein Abbruch im letzten Schritt des Speichertests gilt als Abbruch und speichert kein unvollständiges Ergebnis mehr |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | 3D-Welten geben nur Punkte, wenn Raytracing an und keine Hochskalierung aktiv ist, wie in der Referenzeinstellung |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Diagramme zeigen fehlende Sensoren als Lücke statt als Linie bei 0 °C oder 0 W |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Intel-Grafik: nach einem Treiber-Neustart frieren Temperatur und Leistung nicht mehr auf dem letzten Wert ein, damit greift auch die Temperaturgrenze im Stresstest |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Schneller Wechsel der Grafikkarte zeigt immer die zuletzt gewählte Karte, und eine ruhende Karte zeigt 0 % statt der Last einer anderen |

</details>

## 1.5.0

- AMD- und Intel-Grafikkarten zeigen live Temperatur, Takt, Speichertakt, Auslastung, Lüfter und Leistung, AMD auch den Hotspot, beide die Temperatur des Grafikspeichers. Die Werte kommen über die Schnittstelle des Treibers und immer von der Karte, die getestet wird, auch auf Laptops mit zwei Grafikchips
- Prozessor-Leistung in Watt ohne Sensor-Helfer und ohne Adminrechte, direkt aus der Energiemessung von Windows 11
- Akku bei Laptops in der Systeminfo: Zustand gegenüber neu, Kapazität, Ladezyklen, Ladestand und aktueller Verbrauch
- Intel-Prozessoren: Leistungsgrenzen PL1 mit Zeitfenster und PL2 sowie die Temperatur, ab der gedrosselt wird (über den Sensor-Helfer)

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-8.svg" alt="8 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ryzen 7000 und 9000: die Temperaturen der einzelnen Chiplets (CCD) kommen von der richtigen Stelle; bisher konnten dort falsche Werte stehen |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ryzen-Prozessoren mit verschobener Temperaturskala zeigen ihre Temperatur nicht mehr um 49 °C zu hoch |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ryzen-Laptop-Chips ohne Chiplets (z. B. Strix Point) zeigen keine erfundenen Chiplet-Temperaturen mehr |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Intel-Prozessoren ab der 11. Generation lesen die Pakettemperatur mit der richtigen Bitbreite |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Cache-Aufbau neuerer Laptop-Prozessoren (Intel mit P- und E-Kernen, Ryzen mit Zen 5 und Zen 5c) stimmt jetzt: Windows meldet jeden Cache einzeln, auch verschieden große L2 und L3 |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Eingebaute Laptop-Bildschirme mit HDR zeigen unter Windows 11 24H2 nicht mehr „nicht möglich“ |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Bei mehreren Grafikkarten oder gewählter Prozessor-Grafik zeigen Auslastung, Grafikspeicher und Temperatur die getestete Karte, nicht die erste NVIDIA-Karte oder die gerade am stärksten genutzte |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Hinweise zum Sensor-Helfer sagen jetzt richtig, dass er nur noch für Temperatur und Spannung nötig ist |

</details>

## 1.4.1

- Punkte verständlicher erklärt, ohne Fachbegriffe: gleich schnell wie der Referenz-PC = 10 000, doppelt so schnell = 20 000; Bereiche und Gesamtwert sind ein Mittelwert, den ein einzelner Ausreißer nicht verzerrt. Überall dieselbe Schreibweise der Zahlen

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-12.svg" alt="12 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Nach dem Start öffnet sich immer die Übersicht, nicht mehr die zuletzt offene Seite |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Auf kleinen Bildschirmen und bei hoher Windows-Skalierung startet das Fenster nicht mehr größer als der Bildschirm |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Bei schmalem Fenster überdecken die Knöpfe unter Ergebnisse nicht mehr den Titel, der Vergleich bleibt sichtbar und Punkte werden nicht mehr abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Lange Prozessor- und Grafikkartennamen brechen im Seitentitel um statt abgeschnitten zu werden |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Ein Kern, der gerade aufwacht, zeigt in der Live-Anzeige keinen Unsinn wie 10 GHz mehr. Übertakter mit Trockeneis oder Stickstoff sehen ihren echten Takt weiter, auch über 6,5 GHz |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Laptops und Prozessoren mit eingebauter Grafik zeigen den eingebauten Arbeitsspeicher, nicht den nach Abzug der Grafik (16 statt 14 GB) |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | HDR steht nicht mehr auf „an“, wenn Windows 11 nur die Farbverwaltung für einen SDR-Bildschirm eingeschaltet hat |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Fernseher mit Spielmodus (ALLM), aber ohne VRR, werden nicht mehr als VRR-fähig angezeigt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Geschriebene Datenmenge von SATA-SSDs nur noch bei Herstellern mit bekannter Einheit, statt um ein Vielfaches daneben |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | GTX-16- und MX-Grafikkarten zeigen keine RT- und Tensor-Kerne mehr, die sie nicht haben |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Bei von Hand gewählter Grafikkarte steht deren Name im Ergebnis, nicht der der stärksten Karte im PC |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Verlöteter LPDDR-Speicher (Laptops) wird als LPDDR4/LPDDR5 benannt und zeigt keine ungeprüften Timings mehr; ECC nur noch, wenn das Modul es sicher meldet |

</details>

## 1.4.0

- Aufwärmphase vor Prozessor-, Grafik- und Komplett-Test: Prozessor und Grafikkarte laufen erst warm, damit ein kalter Start nicht besser abschneidet als der zweite Lauf (einstellbar: aus, 15, 30 oder 60 Sekunden, Standard 30)
- Systemseite neu gegliedert: Bereiche zum Anklicken (Prozessor, Arbeitsspeicher, Grafik, Bildschirme …) mit Trefferzahl, Zwischenüberschriften je Bereich, Einzelkarten über die volle Breite mit zwei Spalten und Kopieren je Karte
- Stresstest mit Prozessor-Temperatur und -Leistung als Kurve, dazu der Hotspot der Grafikkarte (NVIDIA); den höchsten Hotspot hält auch jedes Ergebnis fest
- Online-Liste und ähnliche Systeme zeigen jeden PC nur noch einmal, mit seinem besten Ergebnis: Einzel- und Komplett-Test desselben Systems stehen nicht mehr doppelt

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-10.svg" alt="10 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Im Stresstest fehlten Prozessor-Temperatur und Watt: Der Sensor-Helfer bekam unter Volllast keine Rechenzeit. Er läuft jetzt mit hoher Priorität (nach dem Update einmal „Auffrischen“ unter Einstellungen › Sensoren) |
| <picture><img src="https://img.shields.io/badge/Stresstest-EF4444?style=flat-square" alt="Stresstest"></picture> | Der Grafik-Rechenkern im Stresstest lastete die Grafikkarte nur etwa zur Hälfte aus, jetzt nahezu voll |
| <picture><img src="https://img.shields.io/badge/Vergleich-8B5CF6?style=flat-square" alt="Vergleich"></picture> | Vergleich mit älteren Ergebnissen: umbenannte Zeilen (CUDA-Kerne, Speichertakt, Spannung) stehen wieder in derselben Zeile statt doppelt mit „–“ |
| <picture><img src="https://img.shields.io/badge/Vergleich-8B5CF6?style=flat-square" alt="Vergleich"></picture> | Unsinnige Spitzentakte aus Ergebnissen vor 1.3.0 (z. B. 10,40 GHz) erscheinen im Vergleich als „–“ |
| <picture><img src="https://img.shields.io/badge/Vergleich-8B5CF6?style=flat-square" alt="Vergleich"></picture> | Ein Komplett-Test neben einem reinen Grafik-Lauf zeigt nur die Bereiche, die beide gemessen haben, statt lauter „–“ |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | „stünde auf Platz 3 von 2“: Die Platzangabe stimmt jetzt und sagt bei geteiltem Ergebnis „Dein Ergebnis steht auf Platz …“ |
| <picture><img src="https://img.shields.io/badge/Online-D946EF?style=flat-square" alt="Online"></picture> | Der Hinweis nach dem Teilen nennt die tatsächliche Wartezeit: meist ein, zwei Minuten statt 10 |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Die Arbeitsspeicher-Spannung heißt jetzt „Spannung (laut BIOS)“: Eine von Hand eingestellte Spannung meldet das BIOS dort oft nicht, die Erklärung beim Darüberfahren sagt das |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Höchste Prozessor-Temperatur und -Leistung im Ergebnis zählen jetzt auch beim Ein-Kern-Test, nicht erst ab 50 % Gesamtlast |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-3B82F6?style=flat-square" alt="Oberfläche"></picture> | Hinweise unten im Fenster schließen sich nach 10 Sekunden selbst, Fehlermeldungen nach 20 |

</details>

## 1.3.0

- Prozessor-Temperatur, Watt und Kernspannung: Nach einer einmaligen Freigabe stehen sie oben in der Leiste neben der Grafikkarte und im Ergebnis jedes Laufs (höchste Temperatur, Leistung und Spannung). Der Stresstest bricht bei einer einstellbaren Prozessor-Temperatur ab
- Laufwerkszustand (SMART) für NVMe- und SATA-SSDs: Zustand, Temperatur, verbleibende Lebensdauer, Betriebsstunden, geschriebene Datenmenge und Fehlerzähler, je Laufwerk nebeneinander
- Grafikkarte ausführlicher: Basis- und Boost-Takt, Übertaktung (Versatz), Speichertakt und Bandbreite, Shader mit SM, RT- und Tensor-Kernen, Textureinheiten, Temperaturgrenzen und Lüfter
- Arbeitsspeicher zeigt die tatsächlich eingestellten Timings und den Fabric-Takt direkt in seiner Gruppe, nicht nur die JEDEC-Grundwerte; die Werte gehen auch ins Ergebnis
- Der Referenz-PC hat jetzt sein vollständiges System-Setup: Takt, Temperatur und Leistung unter Last, alle Timings, Spannungen und Module, so wie bei eigenen Ergebnissen
- Texte überarbeitet: Tests und 3D-Welten sind konkreter und natürlicher beschrieben
- Geteilte Ergebnisse tragen bis zur Aufnahme das Abzeichen „WIRD GEPRÜFT“; die App schaut selbst nach und zeigt danach „GETEILT“

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-8.svg" alt="8 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | „Takte, Spannungen und Grenzen“ zeigte oft nur „PM-Tabelle: interner Fehler“; das Auslesen versucht es jetzt mehrmals und liefert Takte, Spannungen und Grenzen |
| <picture><img src="https://img.shields.io/badge/Sensoren-14B8A6?style=flat-square" alt="Sensoren"></picture> | Die höchste Prozessor-Spitze im Ergebnis konnte bei einzelnen Ausreißern unsinnig hoch sein (z. B. 10,40 GHz); Messfehler einzelner Kerne werden jetzt herausgefiltert |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Beim Arbeitsspeicher standen nur die JEDEC-Grundwerte, obwohl schärfere Timings eingestellt waren |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Im System-Setup-Vergleich lief ein langer Name wie „Prozessor-Temperatur (höchste)“ in den Wert hinein; die Spalte ist breiter und bricht um |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Beim Vergleich mit dem Referenz-PC fehlten im System-Setup fast alle Angaben |
| <picture><img src="https://img.shields.io/badge/Online_teilen-D946EF?style=flat-square" alt="Online teilen"></picture> | Ein geteiltes Ergebnis erschien oft lange nicht unter Online; die App fragt jetzt selbst alle 2 Minuten nach, solange etwas auf die Prüfung wartet |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | PCI Express nannte im Leerlauf „im Leerlauf gerade 1.0 x8“, was nach einem Fehler aussah; jetzt kurz „gerade 1.0 x8“ |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Beim Deinstallieren bleibt nichts zurück: der Sensor-Helfer (Kopie unter Programme und Windows-Aufgabe) wird mit entfernt |

</details>

## 1.2.1

- Eindeutige Namen beim Vergleichen: Der feste Maßstab heißt jetzt Referenz-PC; jedes Ergebnis zeigt seine Herkunft (dieser PC, aus Datei, geteilt), die Vergleichsauswahl ist danach gruppiert, und unter jedem Unterschied steht, womit verglichen wird („28 % schneller als Referenz-PC“)
- Neuer Filter „Geteilt“ in den Ergebnissen; „Eigene“ und „Andere PCs“ heißen jetzt „Dieser PC“ und „Aus Datei“

## 1.2.0

- Online teilen mit einem Klick: ohne Anmeldung, ohne Formular und ohne Namen; die App zeigt vorher, was gesendet wird, eine automatische Prüfung rechnet nach und nimmt das Ergebnis meist innerhalb von 10 Minuten in die Online-Liste auf
- Eigene Ergebnisse wieder aus der Online-Liste nehmen: derselbe Knopf heißt bei geteilten Ergebnissen „Aus Online-Liste nehmen“; das geht nur von dem PC aus, der es geteilt hat

## 1.1.3

- Weltenreise für jede Fenstergröße: Banner und Ergebnis auf der Grafikseite passen sich der Breite an; in schmaleren Fenstern überlappen Text und Welten nicht mehr, sehr schmal stehen die Welten als farbige Liste im Banner

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-4.svg" alt="4 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Banner: in schmaleren Fenstern lief der Text in die Welten hinein und die erste Welt war links abgeschnitten; Text und Welten teilen sich den Platz jetzt je nach Breite |
| <picture><img src="https://img.shields.io/badge/3D--Weltenreise-EC4899?style=flat-square" alt="3D-Weltenreise"></picture> | Banner: die Zeile „≈ 4 min · ein Lauf · ein Gesamtergebnis“ ragte in die Welten, jetzt bricht sie um |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Ergebnis der Weltenreise: in schmalen Fenstern überlappten die Kennzahlen; sie stehen jetzt in zwei Zeilen, Verlauf und auffällige Stellen je Welt untereinander |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Hinweis zu „Punkte gesamt“ nannte 1.000 statt 10.000 Punkte für den Bezugs-PC |

</details>

## 1.1.2

- 3D-Weltenreise statt einzelner Welten: Die Grafikseite zeigt ein großes Banner für den kommenden 3D-Test, bei dem die Kamera in einem Lauf durch alle Welten fliegt (Wildnis, Gießerei 2050, Neon-Stadt, Pfad-Raytracing); weiterhin in Entwicklung, darunter ein Ausblick, dass später auch mehr oder anderes kommen kann
- Ergebnis gesamt und je Welt: So wird das Ergebnis aussehen (vorerst als Beispiel): Gesamtpunkte, FPS, 1 % und 0,1 % Tief, Ruckler und die Bildzeit über den ganzen Lauf, darunter jede Welt im Detail mit eigenem Verlauf und den auffälligen Stellen (wann, in welcher Szene, wie stark)
- Erklärungen beim Darüberfahren: Wo ein Wert nicht für jeden klar ist (RAM-Timings, FCLK und UCLK, Spannungen, Leistungsgrenzen, XMP/EXPO, Resizable BAR, Windows-Schalter, HDR und VRR), zeigt ein kleines ⓘ eine kurze Erklärung und was am besten ist; auf der Systemseite und im System-Setup des Vergleichs

## 1.1.1

- „Erweitert“ ist nicht mehr zu übersehen: Auf der Systemseite und im Vergleich unter *System-Setup* ist es jetzt ein eigenes Band über die ganze Breite, das auch sagt, wie viele zusätzliche Angaben es einblendet (Timings, Spannungen, Microcode, Leistungsgrenzen); ein Klick irgendwo auf das Band schaltet um

## 1.1.0

- Online-Vergleich: Ergebnisse aller Nutzer auf der neuen Seite *Online*, als Rangliste je Bereich mit Suche nach Prozessor, Grafikkarte oder Speicher; ein Klick stellt ein fremdes Ergebnis Test für Test neben dein eigenes
- Ähnliche Systeme: nach jedem Test zeigt die Übersicht online Systeme mit gleichem Prozessor, gleicher Grafikkarte oder ähnlicher Punktzahl, die Ergebnisseite hat dafür einen eigenen Reiter
- Online teilen: ein Knopf öffnet ein fertig ausgefülltes GitHub-Formular, vorher zeigt die App genau, was gesendet wird (Hardware, Messwerte, Punkte; keine Notiz, kein PC-Name, keine Seriennummern); eine automatische Prüfung rechnet die Punkte nach, bevor das Ergebnis in der Liste steht; abschaltbar in den Einstellungen
- 3D-Welten in Sicht: die Grafikseite zeigt die kommenden Welten Wildnis, Gießerei 2050, Neon-Stadt und Pfad-Raytracing samt Bildeinstellungen; sie sind in Entwicklung und kommen mit einem der nächsten Updates
- Neues App-Icon: eigene Farbe und großes Motiv, in Taskleiste und Infobereich klar zu unterscheiden

## 1.0.2

- Große Fehlerprüfung: Messung, Stabilitätstest, Ergebnisse, Systeminfo und Werte für Übertakter gründlich durchgesehen, alle Funde behoben (Liste unten)
- Robuster bei Ausfällen: fällt ein Bereich des Komplett-Tests aus, laufen die übrigen weiter; kaputte oder gesperrte Ergebnis- und Einstellungsdateien gehen nicht mehr verloren

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Bench@main/docs/badges/fix-de-37.svg" alt="37 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Fällt im Komplett-Test ein Bereich aus, laufen die übrigen weiter; der fehlende Bereich steht als „nicht gemessen“ im Ergebnis |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Cache-Kurve: Beschriftung passt immer zu den gemessenen Datenmengen, kein Absturz mehr bei abgebrochener Messung |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Speichertest gibt seinen Speicher auch nach einem Fehler sauber wieder frei |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Abbrechen während der Grafikmessung speichert keine halben Werte mehr |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Grafikkarte: schlägt die Einrichtung fehl, werden belegte Ressourcen wieder freigegeben |
| <picture><img src="https://img.shields.io/badge/Messung-3B82F6?style=flat-square" alt="Messung"></picture> | Laufwerkstest: Testordner auf dem Systemlaufwerk liegt in einem beschreibbaren Ordner, freier Platz und die 4-GB-Grenze von FAT32 werden vorher geprüft, leere Testordner werden aufgeräumt |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Prozessor-Last „Packen“ stürzt nach einigen Minuten nicht mehr durch einen Zahlenüberlauf ab |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Ein Fehler in einem einzelnen Last-Thread wird im Test gemeldet, statt die App zu beenden |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Arbeitsspeicher-Last: ist weniger Speicher frei als geplant, nimmt sie, was frei ist, statt abzubrechen |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Laufwerk-Last: dieselbe Prüfung von Platz und FAT32-Grenze, der Testordner wird danach aufgeräumt |
| <picture><img src="https://img.shields.io/badge/Stabilit%C3%A4tstest-EF4444?style=flat-square" alt="Stabilitätstest"></picture> | Endlose Dauer: Stoppen von Hand gilt als normales Ende, nicht als vorzeitiger Abbruch |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Kaputte Ergebnisdatei wird beiseitegelegt statt überschrieben; ist sie gesperrt (z. B. durch eine Synchronisierung), schreibt die App nichts hinein und sagt es |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Import: kaputte Einträge werden übersprungen, schon vorhandene gezählt, der importierte Lauf wird gleich angezeigt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Gesamtwert-Vergleich in Prozent nur noch zwischen Läufen gleicher Art, auch im geteilten Bild |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Bild kopieren, Bild speichern, Export und Löschen sind ohne ausgewählten Lauf ausgegraut; ändert sich der Filter, springt die Auswahl auf einen sichtbaren Lauf |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | Startseite zeigt „Noch keine Ergebnisse“ nur, wenn es wirklich keine gibt |
| <picture><img src="https://img.shields.io/badge/Ergebnisse-8B5CF6?style=flat-square" alt="Ergebnisse"></picture> | System-Setup im Vergleich: Angaben des Bezugs-PCs auf Englisch richtig; Steckplätze, Grafikkarte und Laufwerke aus Läufen in der anderen Sprache werden wieder Zeile für Zeile zugeordnet |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Prozessorspannung laut Firmware wird richtig gelesen, Microcode auch bei AMD angezeigt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Intel ab der 12. Generation: Speicherkanäle werden je Controller gezählt, Dual-Channel wird richtig erkannt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Kern-Aufbau und Anzahl der Caches stimmen auch bei mehr als 64 Threads, abgeschaltetem SMT und P- und E-Kernen |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Mit Prozessorgrafik und Grafikkarte steht die Grafikkarte an erster Stelle |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Bildschirme: FreeSync-Bereich von AMD richtig gelesen, „Skalierung“ richtig übersetzt |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Laufwerke: fällt eine Windows-Abfrage aus, bleiben die übrigen Angaben stehen |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Akku mit unbekanntem Ladestand zeigt nicht mehr „255 %“ |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Datumsangaben (BIOS, Treiber) folgen der eingestellten Sprache |
| <picture><img src="https://img.shields.io/badge/Systeminfo-10B981?style=flat-square" alt="Systeminfo"></picture> | Beenden während die Sensoren gerade lesen löst keinen Fehler mehr aus |
| <picture><img src="https://img.shields.io/badge/%C3%9Cbertakter-F59E0B?style=flat-square" alt="Übertakter"></picture> | Timings in Takten nach JEDEC gerundet (CL30 bei DDR5-6000 wird nicht mehr zu CL31), Geschwindigkeitsstufen wie DDR4-3466 richtig erkannt |
| <picture><img src="https://img.shields.io/badge/%C3%9Cbertakter-F59E0B?style=flat-square" alt="Übertakter"></picture> | DDR4 oder DDR5 wird sicher erkannt, auch ohne Angaben aus der Firmware |
| <picture><img src="https://img.shields.io/badge/%C3%9Cbertakter-F59E0B?style=flat-square" alt="Übertakter"></picture> | DDR4: tRFC kommt aus dem richtigen Register, auch wenn die Module nicht im ersten Steckplatz stecken |
| <picture><img src="https://img.shields.io/badge/%C3%9Cbertakter-F59E0B?style=flat-square" alt="Übertakter"></picture> | Gespeicherte Werte gelten nur, solange der PC nicht neu gestartet und BIOS und Module unverändert sind; sie werden in der eingestellten Sprache gelesen |
| <picture><img src="https://img.shields.io/badge/%C3%9Cbertakter-F59E0B?style=flat-square" alt="Übertakter"></picture> | DDR5-SPD: der Seitenwechsel wird geprüft, falsche Werte aus der falschen Seite sind ausgeschlossen |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Ein Fehler beim Start zeigt eine Meldung, statt dass die App still verschwindet |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Kaputte Einstellungen werden beiseitegelegt, die App startet mit Standardwerten und sagt es |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Nach einem Update wartet die neue Version, bis die alte beendet ist, und startet dann sicher |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Update ohne Schreibrecht im Programmordner öffnet die Download-Seite, statt zu scheitern |
| <picture><img src="https://img.shields.io/badge/Start_und_Update-0EA5E9?style=flat-square" alt="Start und Update"></picture> | Zahlen und Datumsangaben richten sich überall nach der Sprache der App, nicht nach Windows |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Deinstallation meldet keinen Fehler mehr, wenn die Programmdatei schon fehlt |

</details>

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
