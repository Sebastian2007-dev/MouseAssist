# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Repository status

"Adaptive Mouse Assistance": a local Windows app that measures a person's individual mouse-handling problems (slipping clicks, accidental drags, failed double-clicks, accidental renames in Explorer) and offers validated, reversible assistance. The German planning documents are the spec. Implemented so far: solution skeleton (D01), Core time/event model (D02), window-local event recorder (D03), single/double/separate click tasks (D04), drag task and Explorer simulation with dummy items (D05), statistics and export (D06), aiming test (D08), guided UI with light/dark theme (D09), provisional grades and native-settings suggestions with re-test (W01, W02, W04; W03 needs a real-system check). W03 verified on a real system. D07 (pilot) is prepared in `PILOT.md` but needs real participants; don't tick it without a documented run. Track progress by ticking items in `BACKLOG.md`.

All docs and code comments are written in German; keep new or edited documentation in German and in the same terse style.

## Commands

```sh
dotnet build                      # whole solution (MouseAssist.slnx)
dotnet test                       # all tests
dotnet test --filter "FullyQualifiedName~CoreIndependenceTests"   # single class/test
dotnet run --project src/MouseAssist.App
```

- SDK pinned to .NET 10 via `global.json` (a .NET 11 SDK is also installed; don't retarget).
- `Directory.Build.props` sets `TreatWarningsAsErrors` and `AnalysisLevel=latest-recommended`, so analyzer warnings break the build. CA1707 (underscores) is disabled only for `tests/**` in `.editorconfig`.
- Test stack: xUnit v2, single project `tests/MouseAssist.Tests` (net10.0-windows, references everything except App). `Architecture/CoreIndependenceTests` fails if Core targets Windows or references Windows/WPF/other MouseAssist assemblies.

## Document map

- `SOFTWAREPLAN.md` – the source of truth: requirements (F01–F10), architecture, filter design, data model, safety rules, roadmap phases 0–5.
- `BACKLOG.md` – work packages with IDs (D01…, W01…, A01…, P01…, R01…) and the Definition of Done. Reference these IDs in commits/issues.
- `PROBLEMKATALOG.md` – problems P01–P14 with evidence status (E = studied in sources, H = project hypothesis).
- `PILOT.md` – pilot procedure, consent text, known gaps, baseline table (D07).
- `TESTKONZEPT.md` – pilot test battery, metric definitions (e.g. click drift = *max* distance from Down position until Up, not end distance), A/B design, automated test groups.
- `FORSCHUNG.md` + `studies/S01–S07` – study notes; paraphrased abstracts, not a systematic review. Study IDs (S03 etc.) are cited from other docs.

Cross-references between docs use these IDs; keep them consistent when renumbering or adding entries.

## Architecture

C#/.NET 10 LTS, WPF, MVVM; no kernel driver in the MVP. Projects (`src/`, `tests/`); dependencies only point toward Core:

- `MouseAssist.Core` (net10.0, no references) – event model, gesture state machine, filters, statistics; **must have no Windows dependency** (so it can be unit/replay-tested).
- `MouseAssist.Windows` (net10.0-windows → Core) – WH_MOUSE_LL hook, Raw Input, SystemParametersInfo/SetDoubleClickTime, SendInput, DPI, hotkey. All native interop isolated here.
- `MouseAssist.Diagnostics` (net10.0 → Core) – test tasks, evaluation, recommendations.
- `MouseAssist.Storage` (net10.0 → Core) – JSON profiles, optional SQLite measurements.
- `MouseAssist.App` (WPF, net10.0-windows → all) – UI, calibration, profiles, tray.
- `MouseAssist.Tests` – unit, replay, integration, UI tests.

Data flow: Windows adapter → (measurement/diagnostics) and (gesture state machine → filter policy → Windows output); calibration produces profiles/recommendations that configure the filter policy; UI/tray and emergency-off control it.

Core input model (`MouseAssist.Core.Time`, `MouseAssist.Core.Input`): all timing uses `MonotonicTimestamp` (100-ns ticks, obtained via `TimeProvider`, never wall-clock). `InputEvent` is created only through its factories, which enforce that `PressedButtons` (state *after* the event) is consistent with Down/Up. `ScreenPoint.IsWithin` is the exact, boundary-inclusive check to use for tolerances. Tests build event sequences with `Input.Synthetic.InputSequenceBuilder` (deterministic time, consistency-checked; `AppendRaw` for deliberately broken sequences).

Recording: `Core.Recording.InputRecorder` is opt-in (off until `Start`), bounded (stops at capacity), thread-safe, and keeps Down/Up consistent via `Core.Input.ButtonStateTracker` — inconsistent reports are discarded and counted, never thrown. The App's recorder window (`MainWindow` + `Recording/RecorderViewModel`) feeds it only from its own test surface (WPF mouse events + mouse capture during a press, no hook); those events get `InputOrigin.Unknown` because WPF can't tell physical from injected, and stylus/touch-promoted events are skipped. App code-behind only translates WPF events (coordinates via `PointToScreen`, physical pixels thanks to PerMonitorV2 in `app.manifest`); logic belongs in Core. ViewModels use the minimal `App.Infrastructure` helpers (no MVVM framework). New test surfaces hook up via `App.Input.MouseSurface.Attach` + `IMouseInputSink`.

Diagnostic tasks (`Diagnostics.*`): Windows' double-click/drag rules are modelled as `Core.Input.GestureThresholds` (read live via `Windows.Settings.SystemGestureThresholds`, read-only) and passed in, so recorded trials can be re-evaluated with candidate settings. Every task plugs into the generic `Diagnostics.Trials` layer: `TrialSession<TSpec,TLayout,TEvaluation>` (UI-free state machine: BeginTrial/Record/Tick/Skip/Pause/Abort) driven by an `ITrialProtocol` (completion + evaluation), and `TaskSummary` (practice excluded, skips separate). Each task has a seeded, reproducible planner. Clicks: `ButtonPressExtractor` → `ClickTrialEvaluator` (one outcome per trial by fixed check order, plus raw metrics). Drag: `DragTrialEvaluator` (start delay, duration, drop deviation). Explorer: `ExplorerSimulator` replays events against a fake list with Explorer semantics (click on an already selected item starts rename after DoubleClickTime unless a double-click follows; double-click opens; drag onto a folder moves; right click only selects) and `ExplorerTrialEvaluator` classifies unintended open/rename/move; items are fixed dummy names, never real files. The view marks the target ("Diese Datei", accent) and destination ("Hierhin", green) because the test measures handling, not visual search.

Reporting (`Diagnostics.Statistics`, `Diagnostics.Reporting`): `TrialRows` flattens every task into `TrialResultRow` (stable `TaskKeys`/`MetricKeys` strings, named conditions/metrics, missing values omitted, never 0); `TaskStatistics.Compute` gives per-task counts and `Distribution` (median/P90/P95, Hyndman-Fan type 7 = Excel PERCENTILE.INC) over valid trials. `DiagnosticReport` (+ `PilotInfo`, `ReportEnvironment`) is written by `ReportJsonWriter` (schema-versioned; times relative to session/trial start; raw events opt-in), `ReportCsvWriter` (RFC 4180, invariant) and `BaselineReportWriter` (German Markdown per TESTKONZEPT §6). Writers take streams/TextWriters; file I/O only in the App. Bump `SchemaVersion` and keep keys stable when changing the export.

Aiming (`Diagnostics.Aiming`): target appears after a random foreperiod at distance/angle from the pointer; layout carries start point and onset time. Reaction = onset → movement > 3 px (< 100 ms = anticipated, no reaction time); overshoot = projection on start→target axis beyond distance + radius before the Down; primary-movement end = first point after peak speed (20 ms window) below 20 % of it, position of the event before; undershoot = projection there < distance − radius, lateral miss = |offset from axis| > radius (sign: positive = right of movement); direction in 90° sectors (`AimDirectionStatistics`, also from export rows).

App shell (`Shell/`): `ShellViewModel` runs flows as lists of page factories (first start: Welcome → HowItWorks → per test Intro/Run/Result → Summary; afterwards `HomePage` with single tests; `AdvancedPage` hosts report/export and recorder). Pages are plain VMs rendered via DataTemplates in `Shell/PageTemplates.xaml`; `TestResults` turns `SessionReport` rows into cards/sentences plus a provisional grade (`Diagnostics.Grading.TestGrades`, user-requested school grades 1–6; no diagnosis). A runner's `ResultsChanged` on the run page advances the flow; `RequestStart` starts on the next tick once the surface has size. Theme: palette `Theme/Light.xaml`/`Dark.xaml` swapped by `ThemeManager` (System follows `AppsUseLightTheme`), shared styles in `Theme/Styles.xaml`; use only `DynamicResource` brush keys (`App.*`, `Task.*`), never hardcoded colors. Native settings (Phase 1): `Core.Settings.MouseSettings` (stored Windows units, not DPI-scaled) behind `IMouseSettingsAccess`, implemented by `Windows.Settings.NativeMouseSettings` (SPI_SET* with SPIF_UPDATEINIFILE; area/drag read from HKCU registry). `Diagnostics.Recommendations.SettingsRecommender` derives candidates (rules in TESTKONZEPT §3a). `Storage.Settings.MouseSettingsService` backs up the originals once (`Storage.Settings.MouseSettingsBackupStore`, %LOCALAPPDATA%\MouseAssist\mouse-backup.json, never overwritten) before applying; `Restore` puts them back and deletes the backup. Flow: Summary/Home → `ImprovementsPage` (confirm) → re-test affected tests → `ComparisonPage` (keep / adjust again / reset all). Runners read `GestureThresholds` at each start, so re-tests use the new values. A/B (A07): home card when something changed; `AbPlan` picks tests, blocks switch via `MouseSettingsService.SwitchTo` (backup untouched) and profile `Enabled=false`, results are snapshotted per block (runners keep only the last session), abort restores B, log `Storage.Settings.AbLogStore` (ab-log.jsonl). Never apply settings on the developer's machine during automated checks; the only exception is the opt-in round trip `MOUSEASSIST_SYSTEM_TESTS=1 dotnet test --filter NativeMouseSettingsSystemTests`, which restores in `finally`. `Recommendations.DirectionReach` computes per-direction reach/angle of the primary movement; its candidates are only displayed ("kommt mit dem Hintergrunddienst"), because Windows has no per-direction sensitivity.

Two processes (user requirement, SOFTWAREPLAN §4): the WPF app is the test hub; filters run in the windowless `MouseAssist.Agent` (WinExe, referenced by the App only so its exe is copied next to the hub). Agent: single instance via `Storage.Settings.AgentNames.Mutex`, loads `Core.Assist.AssistProfile` from `AssistProfileStore` (assist-profile.json, reloaded by FileSystemWatcher), writes agent-status.json, stops on the named stop event, hotkey Ctrl+Alt+Shift+M toggles pause. `Windows.Assist.AssistHook` (WH_MOUSE_LL) first asks `Core.Assist.ClickStabilizer` (hook messages → `GestureStateMachine`, button tracking, 32-bit hook time → monotonic; profile `Click` = radius/hold/release-hold) whether to swallow a small move after Down/Up; otherwise, if gain/brake are set, swallows physical moves, shapes them with `Core.Assist.PointerShaper` (rotation compensation, per-direction gain, precision brake, fractional carry) and re-injects an absolute move marked `InjectionMarker`; buttons are never swallowed; fail-open on exception or 10 calls > 5 ms. Hub side: `App.Improvements.AgentController` (activate profile, start/stop, HKCU Run autostart on "keep"); candidates from `Diagnostics.Recommendations.AssistRecommender` (each with `RecheckTests`, incl. counter-task). Offline check (A11): `Core.Assist.AssistReplay` simulates the agent on recorded events, `Diagnostics.Trials.TrialReplay` re-evaluates via the task protocol, runners expose `PredictSessionReport(profile)`, `Diagnostics.Recommendations.OfflinePrediction` turns it into the "Nachgerechnet" line (aim: clean-first-movement rate only); candidates predicted only worse are not preselected. Don't put hooks into the App process. App icon: `src/Assets/MouseAssist.ico` (ApplicationIcon of App and Agent) and `MouseAssist.png` (header), generated by `src/Assets/make-icon.py` (Pillow); edit the script, not the images. Raw-Input diagnosis (A02): `Windows.RawInput.RawMouseInput` (RIDEV_INPUTSINK register/unregister, WM_INPUT parse; not a hook) used only by `App.RawInput.RawInputViewModel` during an explicit 10 s measurement on the Advanced page; `Diagnostics.RawInput.RawInputAnalysis` gives per-device rate (median interval of continuous movement), P95 interval, counts and button bounce (re-press < 30 ms, press < 15 ms); injected reports (hDevice 0) separate; nothing stored. UI settings (theme, intro seen) in `Storage.Settings.JsonAppSettingsStore` (%LOCALAPPDATA%\MouseAssist\settings.json; delete it to see the first-start flow again).

App side: task view models derive from `Trials.TrialRunnerViewModel<…>` (commands, instruction/progress/feedback texts, optional `PresentationDelay`, `Tick` polling) and attach via `TrialRunnerViewSupport.Attach(view, canvas)`; they also implement `IReportSource` for summaries and export (`Reporting/ReportViewModel`, export only on explicit click into a user-chosen folder); subclasses only place targets (DIPs → screen px via `ITargetSurface`) and render live state (the Explorer view re-derives selection/drag/rename from the simulator after each event).

Gesture state machine (`Core.Gestures.GestureStateMachine`, A01): Idle → PressedCandidate → Dragging or Released → Idle. It only decides about moves (Pass/SuppressMove); Down/Up/wheel always pass. Positions are hook-style (cursor + delta); `GestureReplay` simulates the cursor for physical recordings. Suppressed small movements must never be replayed later as a jump; every Up must stay consistent with its Down.

## Non-negotiable design constraints

- **Fail-open**: on any error stop filtering new input, finish running gestures consistently, never leave a button stuck down.
- Hook callback must not block on I/O or UI; write into a bounded queue and disable assistance on overload. Target: hook decision P99 < 1 ms.
- Assistance starts disabled until the user confirms a profile; pause via tray and global hotkey. No admin rights required. Secure Desktop unsupported.
- Prefer native Windows settings over custom filtering; back up original values and support full restore.
- Mark own SendInput events and prevent recursion. Handle multi-monitor, negative coordinates, DPI scaling.
- Never silently merge two separate clicks into a double-click; never adjust parameters mid-gesture.
- Privacy: no window titles, file names or keystrokes stored; raw input data only during explicit tests; local only, no cloud/account/AI dependency.
- Destructive tests (Explorer move/rename) use dummy files only.
- Every assistance feature must be tested against its counter-task (drag protection vs. intentional drag, double-click help vs. separate single clicks, smoothing vs. fast movement). Parameter values in the docs (e.g. 200–400 ms cursor freeze) are candidates to validate, not defaults. No efficacy claims without measured data; no medical diagnosis.

Recommended order: Phase 0 diagnostic app (no input manipulation at all) and pilot before implementing global input filters.
