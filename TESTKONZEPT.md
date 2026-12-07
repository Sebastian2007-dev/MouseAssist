# Test- und Kalibrierungskonzept

## 1. Pilot
Mit Einwilligung zunächst ein bis drei freiwillige Personen testen; Ergebnisse sind individuell, nicht repräsentativ. Vor Beginn Mausmodell, Zeigeroptionen, DPI, Bildschirm, dominante Hand (freiwillig) und subjektive Schwierigkeiten dokumentieren. Keine Diagnosen erheben. Alle Aufgaben in einer isolierten Testoberfläche, keine echten Dateien. Durchführung und Baseline: [PILOT.md](PILOT.md).

## 2. Testbatterie
| Aufgabe | Vorgeschlagene Wiederholungen | Primärer Messwert |
|---|---:|---|
| Ziele einfach anklicken, mehrere Größen und Abstände | 30 | Trefferquote, maximale Bewegung während Druck |
| Ordner doppelklicken | 20 | Erfolgsquote, Zeit-/Ortsabstand |
| Zwei getrennte Einzelklicks | 15 | fälschliche Doppelklicks |
| Objekte bewusst ziehen und ablegen | 20 | Erfolgsquote, Startverzögerung, Drop-Abweichung |
| Simulierter Explorer mit Öffnen/Umbenennen/Verschieben | 15 | unbeabsichtigte Aktionen |
| Zeiger ruhig im Ziel halten | 3 × 5 s | Streuung und maximale Auslenkung |
| Zu markierter Zeile scrollen | 10 | Überschießen, Korrekturen |
| Zielen: Kreis erscheint nach zufälliger Wartezeit, schnell anklicken | 40 (+4 Übung) | Reaktionszeit, Trefferquote, Overshoot-, Zu-kurz- und Seitlich-daneben-Quote je Richtung |

Anzahl und Dauer sind vorgeschlagene Startwerte. Pausen jederzeit, keine erzwungene Geschwindigkeit (Ausnahme: Zielen misst bewusst Tempo und kann übersprungen werden). Übungsversuche nicht in Auswertung einbeziehen. Aufgaben verständlich vorlesen oder anzeigen; Nutzer darf abbrechen.

## 3. Messgrößen
- Fehlerquote = fehlerhafte Versuche / gültige Versuche; Abbrüche separat.
- Klickdrift = max euklidische Distanz zur Down-Position bis Up; nicht nur Enddistanz.
- Doppelklickintervall = Down2 − Down1; zusätzlich Up1 → Down2 und Ortsdifferenz erfassen.
- Drag-Erfolg = korrektes Objekt im vorgesehenen Ziel; Startverzögerung und Fehler beim Loslassen separat.
- Zielen: Reaktionszeit = Erscheinen bis Bewegung > 3 px vom Start (unter 100 ms = vorweggenommen, nicht gewertet); Overshoot = Zeigerprojektion auf die Achse Start → Zielmitte überschreitet Abstand + Radius + 5 % des Abstands vor dem Klick (Strecke ab dem Zielrand); Ende der ersten Bewegung = erster Punkt nach der Spitzengeschwindigkeit (20-ms-Fenster) mit < 20 % davon, gewertet wird die Position davor; zu kurz = dort Projektion vor Abstand − Radius − 10 % des Abstands (Strecke bis zum vorderen Rand); seitlich daneben = dort Abstand zur Achse > Radius + 5 % des Abstands (Seite relativ zur Bewegungsrichtung). Die abstandsabhängigen Toleranzen sind Projektannahmen (H): die erste schnelle Bewegung endet normalerweise etwas kurz und streut mit der Strecke; nach dem Pilot kalibrieren. Schwierigkeit nach Fitts (Shannon-Form) ID = log2(Abstand/Durchmesser + 1) bit je Versuch, Durchsatz = ID / Bewegungszeit (Bewegungsbeginn bis Klick, nur Treffer, nominale statt effektiver Breite – nicht direkt mit ISO-9241-9-Werten vergleichbar); Richtung in 90°-Sektoren.
- Zielerfassungszeit, Median/P90; subjektive Anstrengung und Zufriedenheit auf verständlicher Skala 1–5.
- Werte mit physischer Pixel-/DPI-Konfiguration dokumentieren; Gerätewechsel nicht ungeprüft zusammenfassen.
- Noten (vorläufig, ohne Vergleichswerte; `Diagnostics.Grading.TestGrades`): Erfolgsquote → Note 1 + (1 − Quote) · 10, begrenzt 1–6 (100 % = 1,0; 90 % = 2,0; ≤ 50 % = 6,0). Teilaufgaben gleich gewichtet. Zielen: Mittel aus Trefferquote und Anteil sauberer erster Bewegungen (ohne Overshoot/zu kurz/seitlich), letzterer 1 + (1 − Anteil) · 5. Gesamtnote = Mittel der Testnoten. Grenzen nach Pilot anpassen.

## 3a. Einstellungsvorschläge (W02, vorläufige Regeln)
Mindestens 5 gewertete Versuche je Teilaufgabe; reagiert wird ab 2 Fehlern einer Art und ≥ 10 % (Drag-Schwelle ≥ 5 %). `Diagnostics.Recommendations.SettingsRecommender`:
- Doppelklickzeit kürzer: getrennte Klicks oft als Doppelklick gewertet → Kandidat = P95 der Doppelklickintervalle + 50 ms, auf 50 ms aufgerundet, 200–900 ms; nur wenn kürzer als aktuell, sonst Hinweis „längere Pause“.
- Doppelklickzeit länger: Doppelklicks oft zu langsam → gleicher Kandidat; entfällt, wenn danach > 20 % der getrennten Klickpaare verschmelzen würden (Gegenaufgabe).
- Doppelklick-Bereich: zweiter Klick oft zu weit → 2 · P95 Ortsabstand + 2 px, höchstens 16.
- Drag-Schwelle: Klicks lösten oft Ziehen aus → P95 Klickdrift · 1,2 + 1, höchstens 16; Nachtest mit Ziehen-Test.
- Zeiger: Overshoot ≥ 25 % bei aktiver Zeigerbeschleunigung → ausschalten; sonst Overshoot ≥ 30 % und > zu kurz → Geschwindigkeit −2; zu kurz ≥ 40 % und mindestens doppelt so häufig wie Overshoot → +2. Seitlich daneben ≥ 30 % nur Hinweis.
- Richtung (A09, Hintergrunddienst): je Richtung Reichweite der ersten Bewegung = (Abstand + Projektion)/Abstand und Winkel zur Achse, Median, ab 5 Versuchen. Bezug ist die eigene mittlere Reichweite aller Richtungen (erste Bewegungen enden üblicherweise etwas kurz). Abweichung ≥ 12 % → Empfindlichkeit dieser Richtung ×(Mittel/Reichweite), begrenzt 0,7–1,4, auf 0,01 gerundet (vorausgewählt, Hintergrunddienst); Drehausgleich (vorausgewählt): ziehen ≥ 3 Richtungen (je ≥ 5 Versuche) gleichsinnig und ist der Median ihrer Winkel ≥ 6°, wird jede Bewegung um −Median gedreht (auf 0,5° gerundet, höchstens ±20°, vor der Verstärkung); sonst Winkel je Richtung nur als Hinweis.
- Klicks ruhig halten (A03, vorausgewählt, Hintergrunddienst): ab 5 Klickversuchen, wenn abgerutscht + Ziehen ausgelöst ≥ 2 und ≥ 10 % oder Doppelklick „zu weit“ ≥ 2 und ≥ 10 % (ab 5 Doppelklicks). Radius = max(P95 Klickdrift, bei „zu weit“ P95 Versatz) · 1,2 aufgerundet + 1, 3–20 px; Haltezeit = P95 Haltedauer + 50 ms, auf 50 aufgerundet, 150–500 (ohne Daten 300); nach Up nur bei „zu weit“: P95 Up → Down2 + 50 ms, 100–500. Nachtest Klicken und Ziehen (Gegenaufgabe). Live: Wackeln beim Drücken 0 statt 2 px, nach Überschreiten des Radius normales Ziehen (Radius-Strecke entfällt), freie Bewegung gleich.
- Präzisionsbremse (experimentell, nicht vorausgewählt): ab seitlich daneben ≥ 30 % oder Overshoot ≥ 25 %; unter 15 % der medianen Spitzengeschwindigkeit (100–600 px/s) Faktor 0,6, bis zur doppelten Grenze linear auf 1. Geschwindigkeit über 40-ms-Fenster.
- Live-Prüfung Dienst: Skript mit relativen Testbewegungen und `MOUSEASSIST_AGENT_SHAPE_INJECTED=1` (formt dann auch fremde Injektionen); rechts ×1,5 ergab 125 statt 81 px.
- Nachrechnung (A11): jeder Baustein wird vor dem Übernehmen auf die eigenen Versuche angewendet (`AssistReplay`: Klickstabilisierung wie im Hook, dann Formung; Neubewertung über das Protokoll der Aufgabe). Klicken/Ziehen: Note gemessen → nachgerechnet; Zielen: Anteil sauberer erster Bewegungen (Treffer hängen vom Nachkorrigieren ab). Nur schlechter (> 0,2 Note bzw. 2 Prozentpunkte, nichts besser) → nicht vorausgewählt. Offene Schleife ohne Gewöhnung: ersetzt den Nachtest nicht. Nur ohne aktive Anpassung, sonst enthalten die Aufzeichnungen deren Wirkung schon.
Pixelwerte werden über die System-DPI in Windows-Einheiten umgerechnet. Ablauf: Vorschlag → Bestätigung → Sicherung der Originalwerte (einmalig) → Nachtest der betroffenen Tests → Vergleich der Noten (Änderung > 0,05). Verschlechtert → Runde zurücknehmen und ohne diese Vorschläge neu vorschlagen; sonst mit den Nachtestdaten weiter anpassen oder behalten. Ein Durchgang ist kein Wirksamkeitsnachweis (vgl. §4).

## 4. Experiment
A = bestehende Einstellungen; B = native Optimierung oder ein einzelner Filter. Umsetzung: Startseite „A/B-Vergleich“ (`Diagnostics.Recommendations.AbPlan`, Ablauf PILOT.md §6a). Erst Übung, dann A/B-Blöcke in wechselnder Reihenfolge (AB/BA), möglichst an mehreren Tagen. Gleiche Zielgrößen und vergleichbare Distanzen, randomisierte Reihenfolge innerhalb der Blöcke. Parameter auf Kalibrierungsdaten wählen, auf separaten Versuchen validieren. Mehrere Filter erst danach gemeinsam prüfen. Verlauf und Vergleichsbericht (P03): Startseite → „Profil und Verlauf“, Noten je Test vorher/nachher bzw. ohne/mit, Export als Markdown; ein Durchgang ist kein Wirksamkeitsnachweis.

Vorgeschlagene Pilot-Abnahme: mindestens 20 % relative Fehlerreduktion bei der betroffenen Aufgabe, keine deutliche Verschlechterung bei Gegenaufgaben, subjektive Zustimmung. Bei sehr wenigen Ausgangsfehlern absolute Zahlen statt relativer Prozentwerte verwenden. Zielwerte sind nicht aus Studien abgeleitet und können nach Baseline angepasst werden. Keine statistische Signifikanz aus einem Einzelpilot behaupten.

## 5. Automatisierte Tests
| Gruppe | Beispiele |
|---|---|
| Unit | Grenzen inkl. Gleichheit, Zeitablauf, Nullbewegung, negative Koordinaten, getrennte Klicks |
| Replay | aufgezeichnete oder synthetische Ereignisse deterministisch wiedergeben; erwartete Down/Up-Folge vergleichen |
| Robustheit | Queue voll, App-Absturz, Hook-Ausfall, Schlafmodus, Gerätewechsel, Profilwechsel mitten in Geste |
| Integration | Explorer-Testverzeichnis, Browser, Texteditor, WPF/Win32, erhöhte Anwendungen als bekannte Grenze |
| Performance | Hook-Latenz P50/P95/P99, CPU, Speicher, Ereignisverlust bei hoher Pollingrate |
| Accessibility | Tastaturnavigation, Skalierung, Kontrast, Screenreader, verständliche Pause |
| Rücknahme | Einstellungen restaurieren, Deinstallation, Hotkey während Drag, kein hängender Tastenzustand |

## 6. Berichtsvorlage
Test-ID: ___ · Profil: ___ · Gerät: ___ · Windows/DPI: ___ · Bedingung A/B: ___

| Aufgabe | Versuche | Fehler A | Fehler B | Medianzeit A/B | Anmerkungen |
|---|---:|---:|---:|---|---|
| Einzelklick | | | | | |
| Doppelklick | | | | | |
| Drag | | | | | |
| Explorer | | | | | |

Unerwartete Probleme: ___  
Nutzerfeedback: ___  
Entscheidung (behalten/anpassen/verwerfen): ___  
Begründung: ___
