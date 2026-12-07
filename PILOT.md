# Pilotprotokoll (D07)

Status: **Vorbereitet, noch nicht durchgeführt.** Ergebnisse nach jedem Lauf unten unter „Baseline“ eintragen. Grundlage: [TESTKONZEPT.md](TESTKONZEPT.md) Abschnitte 1–3 und 6.

## 1. Rahmen
- Ein bis drei freiwillige Personen; Ergebnisse individuell, nicht repräsentativ. Keine Diagnosen, keine Wirksamkeitsaussagen.
- Bedingung A = bestehende Einstellungen. Die Diagnose-App verändert keine Windows-Einstellungen und filtert keine Eingaben.
- Nur pseudonyme Test-ID (P01, P02 …); keine Namen in App, Export oder Repository.
- Alle Aufgaben in der Testoberfläche; die Explorer-Simulation nutzt nur feste Dummy-Einträge, keine echten Dateien.

## 2. Einwilligung (vorlesen oder zeigen)
„Wir testen, wie gut verschiedene Mausaufgaben gelingen, um später passende Einstellungen vorzuschlagen. Es geht um die Software, nicht um Sie. Sie können jederzeit pausieren oder aufhören, ohne Begründung. Gespeichert werden nur Mausbewegungen und Klicks innerhalb der Testfläche, Ihre freiwilligen Angaben und eine Test-ID, ohne Ihren Namen. Die Daten bleiben auf diesem Rechner und können auf Wunsch gelöscht werden.“ Zustimmung mündlich einholen und im Bericht vermerken.

## 3. Vorbereitung
- [ ] Gewohnte Maus und Unterlage, gewohnter Arbeitsplatz.
- [ ] Windows-Zeigeroptionen nicht ändern; die App liest Doppelklickzeit, Drag-Schwelle, Zeigergeschwindigkeit, Beschleunigung, Monitore und Skalierung automatisch mit.
- [ ] App im Vollbild bzw. maximiert auf dem Hauptmonitor; Benachrichtigungen aus.
- [ ] Mausmodell, Bildschirm und Skalierung im Tab „Auswertung und Export“ notieren (Test-ID, Bedingung „A“).

## 4. Ablauf
1. Kurz erklären, dass zuerst Übungsversuche kommen und es kein Zeitlimit gibt.
2. Tab „Klickaufgaben“: Einzelklick (30), Doppelklick (20), getrennte Klicks (15), je 3 Übungen.
3. Pause nach Bedarf.
4. Tab „Ziehen“: 20 Versuche + 3 Übungen.
5. Tab „Explorer-Simulation“: Öffnen, Verschieben, Umbenennen beginnen, je 5 + 1 Übung.
6. Danach Anstrengung und Zufriedenheit (1–5) sowie Schwierigkeiten in eigenen Worten erfragen und eintragen.
7. Tab „Auswertung und Export“ → „Exportieren …“ in einen lokalen Ordner `pilot-daten/` (per `.gitignore` vom Repository ausgeschlossen). Rohereignisse nur exportieren, wenn für die spätere Replay-Analyse nötig und zugestimmt.

Geschätzte Dauer 25–40 Minuten inkl. Pausen (Annahme, nach dem ersten Lauf korrigieren). Abbrechen bei Ermüdung, Frust oder auf Wunsch; Teilergebnisse bleiben exportierbar.

## 5. Bekannte Grenzen dieser Version
- Ruhehalte-Aufgabe (3 × 5 s) und Scroll-Aufgabe aus der Testbatterie fehlen noch (P06, P09 vorerst nur per Befragung).
- Ereignisse stammen aus WPF-Fensterereignissen, nicht aus Raw Input; Herkunft (physisch/injiziert) ist unbekannt, die zeitliche Auflösung hängt an der UI-Nachrichtenschleife.
- Bewertung mit den beim App-Start gelesenen Windows-Schwellen; Einstellungen während des Laufs nicht ändern.
- P90/P95 bei 15–30 Versuchen nur grobe Hinweise; Bericht nennt immer n.

## 6. Nach dem Lauf
- Den exportierten Baseline-Bericht (`…-baseline.md`) prüfen und die Freitextfelder ausfüllen (unerwartete Probleme, Feedback, Entscheidung).
- Neue oder bestätigte Probleme in [PROBLEMKATALOG.md](PROBLEMKATALOG.md) ergänzen: neue Zeile mit nächster freier ID, Status „H, Pilot P0x beobachtet“; bestehende Einträge nur um die Pilotbeobachtung ergänzen, Evidenzstatus E/H nicht durch einen Einzelpilot ändern.
- Kurzfassung unten eintragen; Rohdaten und Exporte nicht ins Repository einchecken.

## 7. Baseline
| Test-ID | Datum | Bedingung | Einzelklick Fehler (n) | Doppelklick Fehler (n) | Getrennt Fehler (n) | Drag Fehler (n) | Explorer unbeabsichtigt (n) | Klickdrift P90 (px) | Doppelklick Down→Down Median (ms) | Auffälligkeiten |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| – | – | – | – | – | – | – | – | – | – | noch kein Lauf |
