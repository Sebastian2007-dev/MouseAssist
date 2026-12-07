# Problemkatalog und Lösungsansätze

Evidenzstatus: E = in den ausgewählten Quellen direkt untersuchte Aufgaben/Ansätze; H = plausible Projekthypothese, lokal zu prüfen. E bedeutet nicht, dass die konkrete Implementierung bereits validiert ist.

| ID | Beobachtung | Mögliche Ursache (keine Diagnose) | Messung | Lösung | Status |
|---|---|---|---|---|---|
| P01 | Klick rutscht ab | Bewegung beim Drücken | maximale Distanz Down–Up | Stabilisierung | E S03/S04 |
| P02 | Datei wird verschoben | Bewegung bei gedrückter Taste | unbeabsichtigtes Drag im Klicktest | Drag-Toleranz | E S01/S03 |
| P03 | Doppelklick scheitert | Zeit-/Ortsabstand | Erfolg, Abstand, Zeit | native Doppelklickparameter | E S02 |
| P04 | Datei wird umbenannt | langsame getrennte Klicks auf Namen | simuliertes Explorer-Szenario | P03 zuerst; Kontextschutz später | H |
| P05 | Kleine Ziele verfehlt | Zielgröße, Geschwindigkeit | Fehler nach Zielgröße | adaptive Präzisionshilfe | E S06/S07 |
| P06 | Zeiger schwankt | ungewollte Bewegungen | Ruhetest, Bewegungsprofil | vorsichtige Glättung | H |
| P07 | Mehrfachklick statt Einzelklick | Tastenbedienung oder Hardware | zusätzliche Klicks im Test; Raw-Input-Diagnose zählt Wiederauslösung < 30 ms und Drücke < 15 ms (A02) | Entprellung, Hardwarecheck | H |
| P08 | Ziehen bricht vorzeitig ab | frühzeitiges Loslassen | Drop-Position, Haltezeit | optionaler Drag-Lock | H |
| P09 | Scrollen überschießt | Radraster, Tempo | Zielzeilenabweichung | Scroll-Toleranz | H |
| P10 | Rechtsklick unbeabsichtigt | Griff, Taste verwechselt | falsche Taste in Test | optionaler Filter | H |
| P11 | Zeiger nicht auffindbar | Kontrast, Größe, Sehbedarf | Suchzeit, Befragung | native Zeigeroptionen | H |
| P12 | Textauswahl misslingt | komplexe Drag-Geste | ausgewählter Bereich | Drag-Hilfe, später Kontext | H |
| P13 | Menü schließt sich | Zeiger verlässt Menüpfad | Fehlversuche in Testmenü | kontextbezogene Hilfe | H |
| P14 | Ermüdung im Verlauf | Belastung, Haltung | subjektives Feedback und Verlauf | Pausen, Hardwareberatung | E S02 (Belastung), H (Lösung) |
| P15 | Zeiger schießt übers Ziel hinaus, v. a. in einer Richtung | Beschleunigung, Tempo, Feinmotorik | Overshoot-, Zu-kurz- und Seitlich-daneben-Quote und -Strecke je Richtung im Zielen-Test | Zeigergeschwindigkeit/-beschleunigung anpassen; später Präzisionshilfe (vgl. P05) | H |

## Entscheidungsregeln
- Problem in konkreten Aufgaben beobachten, nicht aus Alter ableiten.
- Zunächst Maus, Unterlage, Bediengewohnheiten, Windows-Einstellungen und Bildschirmdarstellung prüfen.
- Für jede Hilfe auch absichtliche Gegenaktionen testen: Drag-Schutz gegen bewusstes Ziehen; Doppelklickhilfe gegen getrennte Einzelklicks; Glättung gegen schnelle Bewegungen.
- Falls eine Hilfe mehr neue Fehler verursacht als sie verhindert, deaktivieren oder anders konfigurieren.
