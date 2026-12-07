# Softwareplan – Adaptive Mouse Assistance

**Version:** 0.1 · 07.12.2026 · Konzept, nicht implementiert

## 1. Vision und Zielgruppe
Eine lokal arbeitende Windows-Anwendung soll Menschen mit Schwierigkeiten bei der Mausbedienung unterstützen. Ausgangspunkt sind unbeabsichtigtes Verschieben und Umbenennen beim Versuch, Dateien zu öffnen. Die Anwendung soll individuelle Bedienprobleme messen, geeignete Hilfen vorschlagen und deren Wirkung überprüfen. Alter allein ist kein Auswahlkriterium; auch vorübergehende Einschränkungen oder unterschiedliche Eingabegeräte kommen infrage. Keine medizinische Diagnose.

## 2. Ziele und Nichtziele
- Weniger unbeabsichtigte Aktionen bei gleichbleibender Kontrolle über absichtliche Aktionen.
- Verständliche Kalibrierung ohne technische Vorkenntnisse; alle Einstellungen rückgängig machbar.
- Lokale Verarbeitung, keine Cloud, kein Konto, keine KI-Abhängigkeit. Einzige Ausnahme (V01, Nutzerwunsch): freiwillige Rückmeldung an den Entwickler als ZIP, vorher einsehbar, versendet nur vom Nutzer über sein Mailprogramm; nie automatisch.
- MVP: Maus, Windows 11, normale Desktop-Anwendungen. Touch, Tastaturassistenz, Spiele, Secure Desktop und medizinische Klassifikation sind zunächst ausgeschlossen.

## 3. Anforderungen
| ID | Anforderung | Priorität |
|---|---|---|
| F01 | Geführte Tests für Klick, Doppelklick, Drag-and-drop und Zielerfassung | Muss |
| F02 | Messdaten und Baseline pro Nutzer und Gerät | Muss |
| F03 | Empfehlung vorhandener Windows-Mauseinstellungen mit Rücknahme | Muss |
| F04 | Individuell konfigurierbare Klickstabilisierung und Drag-Schutz | Muss |
| F05 | Vergleich mit/ohne Hilfe, anschließend explizite Freigabe | Muss |
| F06 | Pause per Tray und globalem Tastenkürzel; sicherer Abbruch | Muss |
| F07 | Klickentprellung und optionale Doppelklickunterstützung | Soll |
| F08 | Tremor-/Präzisionsfilter, Scrollhilfe, Zeigerhervorhebung | Später |
| F09 | Kontextbezogener Explorer-Schutz gegen Umbenennen | Experimentell |
| F10 | Langzeitbeobachtung mit lokaler, freiwilliger Statistik | Später |

## 4. Architektur
Vorschlag: C#/.NET 10 LTS, WPF, MVVM; Native Interop isoliert. Kein Treiber im MVP.

```mermaid
flowchart TD
  A[Windows Eingaben] --> B[Windows Adapter]
  B --> C[Messung und Diagnose]
  B --> D[Gesture State Machine]
  D --> E[Filter Policy]
  E --> F[Windows Ausgabe]
  C --> G[Kalibrierung und Auswertung]
  G --> H[Profil und Empfehlung]
  H --> E
  I[WPF UI und Tray] --> H
  I --> J[Notabschaltung]
  J --> E
```

| Projekt | Verantwortung |
|---|---|
| MouseAssist.Core | Ereignismodell, Zustandsautomat, Filter, Statistik; ohne Windows-Abhängigkeit |
| MouseAssist.Windows | Hook, Raw Input, Systemparameter, SendInput, DPI, Hotkey |
| MouseAssist.Diagnostics | Testaufgaben, Auswertung, Empfehlungen |
| MouseAssist.App | WPF, Kalibrierung, Profile, Tray, barrierearme UI |
| MouseAssist.Storage | JSON-Profile, optionale SQLite-Messdaten |
| MouseAssist.Tests | Unit-, Replay-, Integrations- und UI-Tests |
| MouseAssist.Agent (geplant) | Hintergrunddienst für Filter ab Phase 2, eigener Prozess |

### Zwei Prozesse (Nutzervorgabe)
- **Test-Hub** (`MouseAssist.App`): Tests, Auswertung, Noten, Vorschläge, Profilbestätigung. Wird nur bei Bedarf gestartet; ändert selbst nur native Einstellungen (Phase 1).
- **Hintergrunddienst** (`MouseAssist.Agent`, geplant): startet per Autostart des Benutzers (HKCU\…\Run, keine Adminrechte) mit Windows, ohne Fenster, damit er nicht stört. Enthält Hook, Zustandsautomat und Filter (Phase 2), z. B. richtungsabhängige Empfindlichkeit. Liest nur das vom Hub bestätigte Profil; ohne bestätigtes Profil filtert er nichts.
- Kommunikation: assist-profile.json (Hub schreibt, Dienst lädt bei Änderung neu), agent-status.json (Dienst schreibt), benannter Mutex (läuft?) und Stop-Ereignis (beenden), alles in der Sitzung des Benutzers. Kein Netzwerk.
- Formung: Hook verwirft physische Bewegungen und speist das geformte Ziel als absolute, markierte Bewegung ein (keine doppelte Windows-Beschleunigung). Tasten und Rad unverändert.
- Absturz oder Beenden eines Prozesses darf den anderen nicht stören; der Dienst arbeitet fail-open.
- Offen: Notaus ohne Fenster. Globaler Hotkey ist Pflicht; ob zusätzlich ein (ausblendbares) Tray-Symbol nötig ist, im Pilot klären (§7 verlangt Tray-Pause).

### Windows-Integration
- WH_MOUSE_LL für schnelle Filterentscheidungen; Callback darf weder auf I/O noch auf UI warten. Daten in begrenzte Queue schreiben; bei Überlastung Assistenz deaktivieren.
- Raw Input separat zur Beobachtung physischer Eingaben, insbesondere Gerätezuordnung; Ereignisse nicht blind mit Hook-Ereignissen gleichsetzen.
- SystemParametersInfo / SetDoubleClickTime für native Einstellungen bevorzugen. Änderungen können global wirken; alte Werte sichern und Wiederherstellung anbieten.
- SendInput nur für notwendige synthetische Ereignisse; eigene Ereignisse markieren, Rekursion vermeiden. UIPI und erhöhte Anwendungen begrenzen die Wirkung. Secure Desktop nicht unterstützen.
- Multi-Monitor, negative Koordinaten, DPI-Skalierung und unterschiedliche Mausbeschleunigung berücksichtigen.
- Technische Quellen: [LowLevelMouseProc](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc), [Raw Input](https://learn.microsoft.com/en-us/windows/win32/inputdev/raw-input), [SendInput](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput), [SystemParametersInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow).

## 5. Filterdesign
### Gestenerkennung
Zustände: Idle → PressedCandidate → Dragging oder Released → Idle. Bei Down Startposition und monotone Zeit merken. Kleine Bewegung innerhalb der individuellen Toleranz wird bei aktiver Hilfe unterdrückt. Überschreitet die Bewegung die konfigurierte Drag-Grenze oder erfüllt sie eine validierte Drag-Regel, wird bewusstes Ziehen freigegeben. Keine nachträgliche Wiederholung unterdrückter Bewegungen als Sprung. Up muss immer konsistent mit Down verarbeitet werden. Rechtsklick, Mehrtasten und Abbruch separat behandeln.

### Cursor Freeze
Kurze Stabilisierung rund um den Tastendruck. Zeit und Distanz getrennt konfigurierbar, Drag muss möglich bleiben. 200–400 ms aus S03 sind Testkandidaten, keine universelle Einstellung. Auch kürzere Fenster testen.

### Assistenz-Kandidaten aus dem Eigentest (Dezember 2026, ein Teilnehmer, H)
| Befund | Kandidat | Stufe |
|---|---|---|
| Getrennte Klicks als Doppelklick gewertet (0 %) | Doppelklickzeit 250 ms (nativ, übernommen) | Phase 1 |
| Erste Bewegung zu kurz (85 %) | Zeigergeschwindigkeit +2 (nativ, Vorschlag) | Phase 1 |
| Seitlich daneben (38 %), Overshoot (23 %) | Präzisionsbremse (A10), ggf. Drehausgleich je Richtung (A09) | Phase 2, Hintergrunddienst |
| Umbenennen beginnen 80 % | Explorer-Schutz (F09, R04) | später |
| Klickdrift (allgemein) | Klickstabilisierung (A03, live im Hintergrunddienst mit Nachtest; Pilot offen) | Phase 2 |
Reihenfolge: erst native Werte nachtesten, dann Filter per Replay (A11) offline prüfen, erst danach live im Dienst.

### Doppelklick
Zuerst Windows-Zeit und räumliche Toleranz messen und anpassen. Eigene Synthese nur experimentell: zwei unabhängige Klicks dürfen nicht ungefragt in einen Doppelklick umgewandelt werden. Ein langsamer zweiter Klick kann im Explorer Umbenennen auslösen; globale Erkennung der Absicht ist unmöglich.

### Adaptive Empfehlungen
Aus absichtlichen Einzelklicks P50/P90/P95 der maximalen Bewegung bestimmen; aus Doppelklicks Zeit- und Ortsabstände bestimmen. Kandidaten anhand der Drag- und getrennten Einzelklick-Aufgaben validieren. Keine automatische Anpassung mitten in einer Geste. Vorschläge begrenzen, erklären, bestätigen lassen und mit vorherigem Profil vergleichen. Bei unzureichenden Daten keine Änderung.

## 6. Datenmodell
`InputEvent`: monotone Zeit, Typ, Position, Tastenstatus, Herkunft, optional Geräte-ID. `Trial`: Aufgabe, erwartete Aktion, Ergebnis, Dauer, Fehlerklasse, Profil-ID. `Profile`: Version, Gerätebezug, DPI-Kontext, Filterkonfiguration, ursprüngliche Windows-Einstellungen. `CalibrationReport`: Stichprobengröße, Kennzahlen, Kandidaten, Vergleichsergebnis. Keine Fenstertitel, Dateinamen oder Tastatureingaben speichern. Rohdaten standardmäßig nur während expliziter Tests, Löschung und Export ermöglichen. Umsetzung (P01): `UserProfile` (profile.json) hält Version, Gerätekontext (gehashte Gerätenamen, Skalierung), letzte gewertete Sitzung je Test und Verlauf; Windows-Originale bleiben in mouse-backup.json, die Filterkonfiguration in assist-profile.json.

## 7. Qualitätsanforderungen und Sicherheitsmechanismen
- Fail-open: bei Fehlern neue Eingaben nicht filtern; laufende Gesten konsistent beenden, keine hängenden Tasten.
- Hotkey und Tray-Pause; beim Start zunächst deaktiviert, bis Profil bestätigt ist. Keine Administratorrechte voraussetzen.
- Vorschlag als Engineering-Ziel: Hook-Entscheidung P99 unter 1 ms im Benchmark; kein zusätzlicher wahrnehmbarer Lag bei deaktivierten Filtern.
- UI per Tastatur bedienbar, große Bedienelemente, skalierbare Schrift, verständliche Anweisungen.
- Keine realen Dateien für destruktive Tests. Keine Wirksamkeitsversprechen ohne Messung.

## 8. Roadmap und Abnahme
| Phase | Ergebnis | Abnahmekriterium |
|---|---|---|
| 0 | Diagnose-App | Reproduzierbare Aufgaben, Export, keinerlei Eingabemanipulation |
| 1 | Native Einstellungshilfe | Vorher/Nachher-Test, Rücknahme funktioniert |
| 2 | Klickstabilisierung und Drag-Schutz | Replay-Tests, keine hängenden Tasten, Pilot zeigt Nutzen ohne unvertretbare neue Fehler |
| 3 | Adaptive Profile | Kandidaten aus Messdaten, unabhängiger Validierungssatz, Zustimmung |
| 4 | Erweiterungen | Je Funktion eigene Evidenz und A/B-Test |
| 5 | Veröffentlichung | Installations-/Deinstallationsprüfung, Datenschutz, Kompatibilitätsmatrix |

## 9. Offene Entscheidungen
Name, Lizenz, unterstützte Windows-Versionen, Installer, genaue Filtergrenzen und Umfang der Langzeitmessung sind noch offen. MVP-Technik und Reihenfolge sind Vorschläge. Erst Diagnose mit realen Nutzern durchführen, dann anhand der Daten priorisieren. Siehe [Forschungsübersicht](FORSCHUNG.md), [Problemkatalog](PROBLEMKATALOG.md), [Testkonzept](TESTKONZEPT.md) und [Backlog](BACKLOG.md).
