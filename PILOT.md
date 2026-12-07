# Pilotprotokoll (D07)

Status: **Vorbereitet, noch nicht durchgeführt.** Ergebnisse nach jedem Lauf unten unter „Baseline“ eintragen. Grundlage: [TESTKONZEPT.md](TESTKONZEPT.md) Abschnitte 1–3 und 6.

## 1. Rahmen
- Ein bis drei freiwillige Personen; Ergebnisse individuell, nicht repräsentativ. Keine Diagnosen, keine Wirksamkeitsaussagen.
- Bedingung A = bestehende Einstellungen. Die Diagnose-App verändert keine Windows-Einstellungen und filtert keine Eingaben.
- Nur pseudonyme Test-ID (P01, P02 …); keine Namen in App, Export oder Repository.
- Alle Aufgaben in der Testoberfläche; die Explorer-Simulation nutzt nur feste Dummy-Einträge, keine echten Dateien.

## 2. Einwilligung (vorlesen oder zeigen)
„Wir testen, wie gut verschiedene Mausaufgaben gelingen, um später passende Einstellungen vorzuschlagen. Es geht um die Software, nicht um Sie. Sie können jederzeit pausieren oder aufhören, ohne Begründung. Gespeichert werden nur Mausbewegungen und Klicks innerhalb der Testfläche, Ihre freiwilligen Angaben und eine Test-ID, ohne Ihren Namen. Die Daten bleiben auf diesem Rechner und können auf Wunsch gelöscht werden. Nur wenn Sie es selbst möchten, können Sie sie per E-Mail an den Entwickler schicken; Sie sehen vorher, was die Datei enthält.“ Zustimmung mündlich einholen und im Bericht vermerken.

## 3. Vorbereitung
- [ ] Gewohnte Maus und Unterlage, gewohnter Arbeitsplatz.
- [ ] Auf einem fremden Rechner: `MouseAssist-<Version>.msi` installieren (pro Benutzer, keine Adminrechte; Hinweis „Unbekannter Herausgeber“ über „Weitere Informationen“ → „Trotzdem ausführen“). Deinstallieren über Windows-Einstellungen → Apps stellt die Windows-Mauswerte wieder her.
- [ ] Windows-Zeigeroptionen nicht ändern; die App liest Doppelklickzeit, Drag-Schwelle, Zeigergeschwindigkeit, Beschleunigung, Monitore und Skalierung automatisch mit.
- [ ] App im Vollbild bzw. maximiert auf dem Hauptmonitor; Benachrichtigungen aus.
- [ ] Mausmodell, Bildschirm und Skalierung unter „Erweitert“ → „Auswertung und Export“ notieren (Test-ID, Bedingung „A“).

## 4. Ablauf
1. Kurz erklären, dass zuerst Übungsversuche kommen und es kein Zeitlimit gibt.
2. Startseite → „Kompletten Durchlauf starten“ (beim ersten Start automatisch): Klicken (30 Einzel-, 20 Doppel-, 15 getrennte Klicks, je 3 Übungen), Ziehen (20 + 3), Dateien (Öffnen, Verschieben, Umbenennen beginnen, je 5 + 1), Zielen (40 + 4). Nach jedem Test Kurzauswertung; Pause nach Bedarf.
3. Zielen misst bewusst Tempo; bei Belastung überspringen.
4. Danach unter „Erweitert“ Anstrengung und Zufriedenheit (1–5) sowie Schwierigkeiten in eigenen Worten eintragen.
5. Gesamtergebnis bzw. „Erweitert“ → „Exportieren …“ in einen lokalen Ordner `pilot-daten/` (per `.gitignore` vom Repository ausgeschlossen). Rohereignisse nur exportieren, wenn für die spätere Replay-Analyse nötig und zugestimmt.

Geschätzte Dauer 25–40 Minuten inkl. Pausen (Annahme, nach dem ersten Lauf korrigieren). Abbrechen bei Ermüdung, Frust oder auf Wunsch; Teilergebnisse bleiben exportierbar.

## 5. Bekannte Grenzen dieser Version
- Ruhehalte-Aufgabe (3 × 5 s) und Scroll-Aufgabe aus der Testbatterie fehlen noch (P06, P09 vorerst nur per Befragung).
- Testereignisse stammen aus WPF-Fensterereignissen, nicht aus Raw Input; Herkunft (physisch/injiziert) ist unbekannt, die zeitliche Auflösung hängt an der UI-Nachrichtenschleife. Melderate und Tastenprellen getrennt prüfen: Erweitert → „Maus-Diagnose“ (Ergebnis notieren).
- Bewertung mit den beim App-Start gelesenen Windows-Schwellen; Einstellungen während des Laufs nicht ändern.
- P90/P95 bei 15–30 Versuchen nur grobe Hinweise; Bericht nennt immer n.

## 6. Nach dem Lauf
- Den exportierten Baseline-Bericht (`…-baseline.md`) prüfen und die Freitextfelder ausfüllen (unerwartete Probleme, Feedback, Entscheidung).
- Neue oder bestätigte Probleme in [PROBLEMKATALOG.md](PROBLEMKATALOG.md) ergänzen: neue Zeile mit nächster freier ID, Status „H, Pilot P0x beobachtet“; bestehende Einträge nur um die Pilotbeobachtung ergänzen, Evidenzstatus E/H nicht durch einen Einzelpilot ändern.
- Kurzfassung unten eintragen; Rohdaten und Exporte nicht ins Repository einchecken.
- Testen Teilnehmende zu Hause: Ergebnisse kommen nur, wenn sie selbst „Ergebnisse teilen“ (Gesamtergebnis, Profil oder Sprechblase oben rechts) wählen und die Mail absenden; Absturzberichte ebenso.

## 6a. A/B-Pilot (A07)
Status: **Werkzeug vorhanden, noch kein Lauf.** Erst nach der Baseline und einer bestätigten Anpassung (Verbesserungen → Nachtest → „Behalten“).
1. Startseite → „Hilft die Anpassung wirklich?“ → „A/B-Vergleich starten“. Die App wählt die betroffenen Tests inkl. Gegenaufgabe (Klicks ruhig halten → Klicken + Ziehen; Zeiger/Richtung/Drehung/Bremse → Zielen; Windows-Doppelklick → Klicken + Dateien; Drag-Schwelle → Klicken, Ziehen, Dateien).
2. Block A = Originalwerte ohne Hintergrunddienst, Block B = aktueller Stand; Reihenfolge abwechselnd AB/BA, umgeschaltet beim Einstieg in den Block. Der Person nicht sagen, welcher Block welcher ist (Seitentext zeigt es; ggf. abdecken).
3. Ergebnis: Note je Test ohne/mit, Protokoll je Test in `%LOCALAPPDATA%\MouseAssist\ab-log.jsonl` (Datum, Reihenfolge, Test, Note A/B, Änderung; keine Rohdaten). Abbruch stellt B wieder her.
4. An mindestens zwei, besser drei Tagen wiederholen. Abnahme nach TESTKONZEPT §4: ≥ 20 % relative Fehlerreduktion bzw. bei wenigen Fehlern absolute Zahlen, Gegenaufgaben nicht deutlich schlechter, Zustimmung der Person. Erst dann gilt ein Baustein als validiert (A07, A10).

| Test-ID | Datum | Reihenfolge | Test | Note A | Note B | Änderung | Entscheidung |
|---|---|---|---|---:|---:|---|---|
| – | – | – | – | – | – | – | noch kein Lauf |

## 6b. Kompatibilität des Hintergrunddienstes (A06)
Status: **Checkliste, noch nicht durchgeführt.** Mit aktiver Anpassung (Startseite zeigt „Individuelle Mausanpassung“), je Punkt ok/auffällig notieren. Notaus/Pause jederzeit Strg+Alt+Umschalt+M (Ton).
- [ ] Explorer (nur Testordner mit Dummy-Dateien): Doppelklick öffnet, Einzelklick markiert, Ziehen verschiebt, Mehrfachauswahl mit Strg/Umschalt, Rechtsklick-Menü.
- [ ] Browser: Links klicken, Text markieren (Ziehen, Doppelklick = Wort, Dreifachklick = Absatz), Tabs ziehen, Scrollen mit Rad.
- [ ] Texteditor/Office: Markieren per Ziehen, Doppelklick auf Wort, Cursor setzen an kleinen Stellen.
- [ ] Zeichnen (Paint o. Ä.): kurze Striche und Punkte (Klickstabilisierung verschluckt die ersten Pixel innerhalb des Radius – akzeptabel?), schnelle Kurven (Gegenaufgabe Richtung/Bremse).
- [ ] Fenster verschieben/Größe ändern an Titelleiste und Rand.
- [ ] Fenster mit Adminrechten im Vordergrund (z. B. Task-Manager): Zeiger bewegt sich weiter, nur ungeformt (UIPI-Durchreichen); danach wieder normal.
- [ ] Spiel oder Programm mit Raw Input: bekannte Grenze, Anpassung wirkt dort nicht.
- [ ] Mehrere Monitore, unterschiedliche Skalierung, Monitor links/oben vom Hauptmonitor (negative Koordinaten): Zeiger erreicht alle Ränder.
- [ ] Hotkey während gedrückter Taste/Ziehen: keine hängende Taste, Ziehen endet normal.
- [ ] Sperren (Win+L), Schlafmodus, Abmelden: danach Status auf der Startseite prüfen; Secure Desktop wird nicht unterstützt.
- [ ] Neustart: Dienst startet per Autostart, Startseite zeigt „Aktiv“.
- [ ] A/B-Vergleich abbrechen (Startseite während Block A): danach ist Stand B wieder aktiv. Absturz des Hubs in Block A lässt die Anpassung aus (sichere Richtung) – „Ursprüngliche wiederherstellen“ bzw. neu übernehmen.

## 7. Baseline
| Test-ID | Datum | Bedingung | Einzelklick Fehler (n) | Doppelklick Fehler (n) | Getrennt Fehler (n) | Drag Fehler (n) | Explorer unbeabsichtigt (n) | Klickdrift P90 (px) | Doppelklick Down→Down Median (ms) | Auffälligkeiten |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| – | – | – | – | – | – | – | – | – | – | noch kein Lauf |
