# Interactive Windows suite

Drives the real GlucoWin window with real mouse and keyboard input (`SendInput`) inside Windows Sandbox. Networking
is off, the profiles are synthetic and the readings come from fake local servers. It never touches the installed
GlucoWin, your settings, your histories or your display settings.

## Run it

```bat
tests\interactive\build-interactive.bat
build.bat
powershell -NoProfile -ExecutionPolicy Bypass -File tests\interactive\run-interactive.ps1 -Exe GlucoWin.exe -RunId cand1
```

- `-Exe` is the build under test. It's copied into `C:\GlucoWinTest\ui\<RunId>`.
- `-Plan "phase|tag|options;…"` runs only some phases. Without it, the full acceptance plan in `run-interactive.ps1` runs.
- The Sandbox window opens while the run lasts. Don't use the mouse or keyboard inside it.
- The script waits for the run to end, closes the Sandbox, prints each phase's exit code, then judges the whole run from the evidence (`evaluate-run.ps1`) and exits with its verdict:
  - `0`: every planned phase passed, every screenshot validated, every performance target met;
  - `1`: a functional failure: a phase failed or timed out, a planned phase or its evidence is missing or inconsistent, a screenshot failed validation, or the deliberately failing self-test did not fail;
  - `2`: no failure and all targets met, but some scenarios were blocked (never counted as passed);
  - `3`: no functional failure, but a performance target was missed.
- To judge an existing evidence folder again: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\interactive\evaluate-run.ps1 -Evidence C:\GlucoWinTest\evidence\<RunId>`. It writes `summary.txt` and `evaluation.tsv` there.
- The evaluator's own regression tests (synthetic evidence folders, no Sandbox): `powershell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tests\interactive\evaluate-tests.ps1`.

## Performance targets

- First visit to a page in a process (the page is built): first correct paint within 1 s.
- Any other navigation: first correct paint within 500 ms.
- UI-thread heartbeat: no gap over 250 ms during a navigation.

"First correct paint" is the first paint that shows the destination page in full: the page itself with no transition over it, or the transition's last frame. The transition's first frame still shows the page being left, so it is reported separately and never counts. A click on the page already shown does nothing in GlucoWin; it is logged as `same-page` and never counted as a navigation. Reading, alarm and PhoneBox delays during navigation are reported without a target.

## Evidence

Everything goes to `C:\GlucoWinTest\evidence\<RunId>`, which stays after the Sandbox closes:

| File | What it holds |
|---|---|
| `run-info.txt` | Build and harness SHA-256, commit, uncommitted changes, plan, Sandbox ID |
| `environment.txt` | Windows version and display scale inside the Sandbox |
| `log-<tag>.txt` | Every step, check (PASS / FAIL / BLOCKED), click trace and resource sample |
| `timings.tsv` | One row per navigation click (ms after the press): mouse down, Click, page shown, first paint of any kind, idle, animation done, worst UI-thread delay, timed out, gaps over 250 ms, first transition frame, first correct paint |
| `click-trace.tsv` | Every Save and connect click: delivered or not, commits, writes, window under the pointer, foreground, and (QA-02) a verdict from ClickCheck: pass, undelivered input (where it was lost) or an app result |
| `live.tsv` | Readings and alarm requests during navigation: each person's reading delay after the poll, click handled, worst UI delay, sounds, balloons, alarm windows, PhoneBox requests, overlay updates, first correct paint, first alarm presented and first PhoneBox request (ms after the poll), alarms in progress |
| `soak-<tag>.tsv` | Memory and GDI/USER samples every 10 soak cycles |
| `manifest-<tag>.tsv`, `index.html` | Each screenshot: time, expected and observed state, window handle, DPI, method, SHA-256, change from the previous picture, result. `index.html` is the gallery. |
| `verify.txt` | The independent re-check of every manifest (the `verify` phase) |
| `summary.txt`, `evaluation.tsv` | The run's verdict: functional result, blocked scenarios, performance compliance and timing tables |

## What counts as what

- **Real input:** every click is a genuine pointer click. The harness checks that the window under the pointer is the target and that GlucoWin is the foreground window, then sends the button-down and button-up events. Typing and pasting use real keystrokes (Ctrl+V for paste).
- **Saving:** a save passes only when the button itself receives mouse down, mouse up and Click, exactly one commit is made, and a restarted process reads back the exact name and ID. A save made by answering "Yes" when leaving the page is reported as a different path and never counts.
- **Harness-triggered steps** are labelled where they happen in the log:
  - forcing a poll, so a reading arrives during a navigation;
  - forcing a page rebuild before an edit;
  - setting mmol/L;
  - hiding an alarm window 400 ms after it is shown and recorded, so it can't cover the window under test.
- **Sinks:** alarm sounds, balloons and PhoneBox requests go to a recorder instead of the speakers or the network.
- **Screenshots:** each one is taken from the visible screen (`CopyFromScreen`) and compared with the app's own rendering of its window (`PrintWindow`). A picture is rejected if it is:
  - blank;
  - of the console or desktop instead of the app;
  - covered by another window;
  - showing the wrong page (the sidebar's selected-entry marker is checked);
  - stale (unchanged where the state changed).

  The privacy setting that hides GlucoWin from screen capture is turned off in the test settings only.
- **Expected failures:** the `negative/…` checkpoints deliberately show the wrong thing (a window in front of GlucoWin, or a window over the Save button). They must be rejected, and the manifest records them as `expected-fail`.

## Phases

| Phase | What it does |
|---|---|
| `cold` | A fresh process: target and capture checks (with `--capture`: Main, Anna and Ben with the sidebar open and folded, then a decoy window that must be rejected), then General → Dashboard → People → Dashboard, timed |
| `warm` | The same route 20 times with animations on and 20 times with animations off (`--rounds=N` changes the count) |
| `save` | UI-01: edits Anna's name with real input and clicks Save and connect. Options: `--name=short\|400\|1024` (1024 is pasted), `--side=folded`, `--rebuild` |
| `restart` | A new process reads the saved name back (`--expect=<save tag>`) |
| `save-negative` | A window covers Save and connect: nothing may be saved. Then leaving the page with "Yes" saves through the navigation path, which is not counted as a pointer pass |
| `rollback` | Covers each case below, then checks that Ben's connection, history and alarms in progress are unchanged throughout: <br>• rapid double-click <br>• cancelled history confirmation <br>• duplicate connection refused <br>• Medtrum check pending (blocked in the Sandbox) <br>• settings file locked, then one retry |
| `live` | New readings for everyone while pages are being shown and rebuilt (`--alarms --ov=off\|main\|all [--silent]`), and overlapping alarms through a save that rebuilds every page |
| `own` | Ben's Dashboard and settings, two people named Sam, an Arabic name with an emoji, a 400-character name, mmol/L, Ben turned off. Display scales other than the Sandbox's own are reported as blocked |
| `soak` | 100 cycles of the route with person switches and sidebar folding, sampling resources every 10 cycles |
| `privacy` | With `--prodcapture` ("Hide when sharing the screen" on, as GlucoWin ships it): the main window and the overlay are excluded from screen capture, and a desktop capture of the window's place does not show it (`privacy-desktop-capture.png` against `privacy-app-rendering.png`) |
| `addperson` | With `--phonebox`: adds Cleo with the People page (Add person, typed name, Nightscout chosen with the keyboard, typed address, Save and connect); her first PhoneBox request goes to her own new widget key; removing her (Remove person, applied at once) stops her sends; adding her again gives a new key, never the old one or `glucosa-0` |
| `export` | With `--dash=<name>`: the report's CSV and PDF buttons, the Windows Save dialog and GlucoWin's "Report exported to" notice; the files are kept in the evidence (`export-*`) and the CSV holds only that person's readings |
| `tray` | The real X hides the window to the tray (readings keep arriving), the tray double-click restores it (harness-invoked: the tray icon is outside pointer reach), the real minimise button, then the tray menu's Exit (harness-invoked) ends GlucoWin and removes the icon |
| `bindrace`, `bindcheck` | RC3, with `--libre` (Lia: a LibreLinkUp person, first in the list, no patient bound): a rename typed for Lia and a new server address for Ben on the People page, then the real Save and connect click. While GlucoWin asks what to do with Ben's history (the save has already built Lia's saved copy), her connection binds the account's only patient (harness-invoked through `Ui.BeforeAnswer`: the steps a poll takes, since networking is off and there is no pretend LibreLinkUp server). The binding must be on disk while the question is open and after the save. RC2 fails here (the negative control); `bindcheck` restarts and checks it again, and that the production patient choice never reads or binds another patient |
| `lostbind` | RC4 (L8), with `--libre --lost` (Lia: LibreLinkUp, no patient chosen, 40 readings already in her history, no saved binding, as after an older build lost it): LibreLinkUp's patient choice as Lia's poll makes it (the production `Source.ResolvePatient` with her live history's `DataStore.ProvablyEmpty`; harness-invoked, networking is off) must not take the account's only patient, and still takes it for an empty history (the control). Then the explicit recovery through the window: her patient is set in the People page's draft (what choosing it after **Search** does), the real **Save and connect** click, GlucoWin asks what to do with her 40 readings and the default (a new history) is applied; her old history stays on disk with its 40 readings. RC3 fails here (it has no such check) |
| `upgrade` | Needs `-OldExe` (the v2.10.8 build) and `--upgrade`: inside the Sandbox, v2.10.8 writes its own settings and histories (`tests\upgrade\driver.ps1`, scenario `sandbox`), then GlucoWin starts on them: same people, v2.10.8's PhoneBox widgets kept, histories there, nothing in plain text. A second `upgrade` step without `--upgrade` (with `--upgrade-expect=...`) checks the next start |
| `selftest-fail` | A deliberate failure: proves a failing phase exits unsuccessfully |

## Mapping to the regression tests

These tests from the handoff run in this suite:

- `Test_UI01_PeoplePointerSavePersistsExactDraft`: phases `save`, `restart` and `save-negative`
- `Test_UI01_SaveOnceAndRollback`: phase `rollback`
- `Test_PERF01_ReadingsAndAlarmsDuringNavigation` and `Test_PERF01_OverlappingAlertsSurviveRebuild`: phase `live`

These run with `tests\run-tests.bat`:

- `Test_QA01_WrongWindowAndStaleCaptureFail`
- `Test_QA01_ManifestRequiresExpectedStates`
- `Test_PERF01_NavigationBuildsOnlyNeededPages`
- `Test_PERF01_DraftsAndNavigationRemainConsistent`
- `Test_UI01_WindowOpensInsideWorkArea`

The PERF-01 navigation tests also have interactive counterparts in the `cold`, `warm` and `soak` phases.

## Diagnostics

- `--profile` samples the window thread's stack every ~16 ms during each navigation.
- `--dpiunaware` starts the harness without DPI awareness, which reproduces the geometry of the earlier evidence runs (a 96-dpi screen, with the window scaled as a bitmap). Screenshot validation fails in that mode by design. Use it only to reproduce.
