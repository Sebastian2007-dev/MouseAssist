# Entwicklungsbacklog

Alle Aufgaben offen. IDs dienen als Vorschlag für GitHub Issues.

## Epic 0 – Grundlagen und Diagnose
- [x] D01 Solution und Projekte erstellen; Core ohne Windows-Abhängigkeit.
- [x] D02 Monotone Zeit und typisiertes Ereignismodell; synthetische Events für Tests.
- [x] D03 Lokaler Ereignisrekorder in Testfenster; keine globale Aufzeichnung standardmäßig.
- [x] D04 Einzelklick- und Doppelklick-Aufgaben, erwartete Aktionen festlegen.
- [x] D05 Drag- und Explorer-Simulation mit Dummy-Dateien.
- [x] D06 Statistische Auswertung inkl. Perzentile und Datenexport.
- [x] D08 Zielen-Test: Reaktionszeit, Treffer, Overshoot je Richtung.
- [x] D09 Geführter Ablauf (Einführung → Test → Kurzauswertung), Startseite, Hell/Dunkel.
- [ ] D07 Pilot durchführen, offene Probleme ergänzen; Baseline dokumentieren. (Vorbereitet: [PILOT.md](PILOT.md), Pilotangaben und Baseline-Export in der App; Durchführung offen.)

## Epic 1 – Native Einstellungen
- [x] W01 Native Einstellungen lesen und sichern.
- [x] W02 Kandidaten für Doppelklickzeit, Drag-Toleranz und Zeigergeschwindigkeit anbieten.
- [x] W03 Vorschau, Bestätigung und vollständige Rücknahme prüfen. (Service-Tests mit Fehlerfällen; Systemtest `MOUSEASSIST_SYSTEM_TESTS=1` ändert alle sieben Werte und stellt sie exakt wieder her, am Entwicklungsrechner bestanden.)
- [x] W04 Vorläufige Noten 1–6 je Test und gesamt.
- [x] W05 Getrennte Klicks mit eigenem Ziel (Blatt „1 2“) statt Doppelklick-Ordner.
- [x] W06 Dateien-Test: Zieldatei und Zielordner deutlich markiert (geprüft wird Bedienung, nicht Suchen; Sehbeeinträchtigung).

## Epic 2 – Assistenz-Engine
- [x] A01 Zustandsautomat mit deterministischen Tests. (`Core.Gestures`: Klickstabilisierung nach Down und optional nach Up, `GestureReplay` bildet den Hook nach und wertet Aufzeichnungen mit Kandidatenwerten neu aus.)
- [x] A02 Windows-Hook-Adapter und getrennte Raw-Input-Diagnostik. (Hook: `Windows.Assist.AssistHook`; Raw Input: Erweitert → „Maus-Diagnose“, 10 s auf Klick, je Gerät Melderate, Gleichmäßigkeit, Zählimpulse, Prellen; eingespeiste Meldungen getrennt; nichts gespeichert.)
- [x] A03 Klickstabilisierung mit Distanz-/Zeitgrenze. (Live im Dienst über `Core.Assist.ClickStabilizer`; Vorschlag „Klicks ruhig halten“ aus Klickdrift/Haltedauer, Nachtest Klicken + Ziehen als Gegenaufgabe. Live geprüft: Wackeln beim Drücken 0 statt 2 px, freie Bewegung unverändert, keine hängende Taste.)
- [x] A04 Drag-Freigabe und konsistente Ereignispaare. (Über Radius oder Haltezeit hinaus normales Ziehen, zurückgehaltene Strecke entfällt; Tasten werden nie verworfen, widersprüchliche Meldungen erreichen den Automaten nicht.)
- [x] A05 Eigene synthetische Eingaben markieren; Rekursion verhindern. (dwExtraInfo-Marke, fremde Injektionen unverändert.)
- [ ] A06 Tray-Pause, Notfall-Hotkey, fail-open und Kompatibilitätstests. (Hotkey Strg+Alt+Umschalt+M mit Ton, fail-open bei Ausnahme/Überlast und bei blockierter Injektion (UIPI, Fenster mit Adminrechten) vorhanden, letzteres ungeprüft; Tray bewusst weggelassen – Nutzer will keine UI; Kompatibilitäts-Checkliste PILOT.md §6b, Durchführung offen.)
- [ ] A07 A/B-Pilot; Filter nur nach erfolgreicher Validierung freigeben. (Werkzeug fertig: Startseite „A/B-Vergleich“, A = Original ohne Dienst, B = aktuell, AB/BA abwechselnd, Protokoll ab-log.jsonl; Ablauf PILOT.md §6a. Offen: dokumentierte Läufe an mehreren Tagen.)
- [x] A08 Hintergrunddienst als eigener Prozess ohne Fenster: Autostart (HKCU Run), bestätigtes Profil laden, Notaus per Hotkey. (Statt Named Pipe: Profil-/Statusdatei, benannter Mutex und Stop-Ereignis.)
- [ ] A10 (experimentell umgesetzt, nicht vorausgewählt; Offline-Nachrechnung über A11, Validierung im A/B-Pilot A07 offen) Präzisionsbremse (vgl. R03): bei langsamer Korrekturbewegung nahe dem Bewegungsende Verstärkung senken; gegen Overshoot und seitliches Danebenliegen. Gegenaufgabe: schnelles Zielen, Zeichnen.
- [x] A11 Wirkung offline prüfen: aufgezeichnete Zielen-/Klickversuche per Replay mit Kandidatenwerten neu auswerten, bevor ein Filter live läuft. (`Core.Assist.AssistReplay` + `Diagnostics.Trials.TrialReplay`; Vorschlagsseite zeigt „Nachgerechnet …“ je Baustein, nur-schlechter → nicht vorausgewählt. Nur ohne aktive Anpassung.)
- [x] A09 Richtungsabhängige Empfindlichkeit (Verstärkung je Richtung, optional Drehausgleich) aus Zielen-Daten; Gegenaufgabe: schnelle Bewegungen und Zeichnen. (Verstärkung je Richtung und Drehausgleich live mit Nachtest; Drehausgleich nur, wenn ≥ 3 Richtungen gleichsinnig ziehen.)

## Epic 3 – Personalisierung
- [x] P01 Versionierte lokale Profile und Reset. (`Storage.Profiles.UserProfile` Version 1 in profile.json: letzte Sitzung je Test ohne Rohereignisse, Verlauf, Gerätekontext; neuere Version wird nie überschrieben, beschädigte Datei vorher als .bak gesichert. Startseite → „Profil und Verlauf“ → „Alles zurücksetzen“ mit Rückfrage: Windows-Originale, Dienst aus, Messungen, Verlauf und A/B-Protokoll gelöscht.)
- [x] P02 Empfehlung anhand Kalibrierungsdaten. (Vorschläge und Vorher-Werte nutzen die laufende Sitzung, sonst die gespeicherte – auch nach Neustart.)
- [x] P03 Separater Validierungslauf und Vergleichsbericht. (Nachtest nach dem Übernehmen ist ein eigener Lauf; Verlauf mit Noten vorher/nachher bzw. ohne/mit, als Markdown speicherbar.)
- [x] P04 Optionaler Gerätewechsel-Hinweis und erneute Kalibrierung. (Kurz-Hashes der Raw-Input-Gerätenamen und Skalierung je Messung; bei Abweichung Startseiten-Hinweis „Neu testen“ / „Passt so“. Ungeprüft mit echter Zweitmaus.)

## Später / Forschungsaufgaben
- [ ] R01 Bestehende Assistenzsoftware und neuere Literatur vergleichen.
- [ ] R02 Klickentprellung mit Gegenaufgaben prüfen.
- [ ] R03 PointAssist-artigen Präzisionsmodus prototypisieren.
- [ ] R04 Explorer-Kontext mittels UI Automation auf Machbarkeit prüfen.
- [ ] R05 Scroll-, Tremor- und Drag-Lock-Ansätze abhängig vom Pilotbedarf.
- [x] V01 Installer (z. B. MSIX oder Setup), Signatur klären. (MSI pro Benutzer mit WiX 5, `installer/build.ps1`, eigenständig ohne .NET-Installation, keine Adminrechte; Deinstallation stellt Windows-Werte wieder her und schaltet den Dienst ab. Signatur: vorerst unsigniert → SmartScreen-Hinweis „Unbekannter Herausgeber“; Zertifikat offen. Dazu auf Nutzerwunsch: Rückmeldung/Fehler/Ergebnisse/Absturzbericht als ZIP, Versand nur durch den Nutzer per Mailprogramm oder Webmail; Empfänger nur verschleiert im Installer-Build. Installation/Deinstallation auf einem Testrechner noch nicht geprüft.)

Definition of Done: Tests grün; Datenschutz und Rücknahme geprüft; keine ungewollten Seiteneffekte in Gegenaufgaben; Dokumentation aktualisiert; Nutzerwirkung nicht ohne Daten behauptet.
