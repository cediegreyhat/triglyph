# TriGlyph v0.2.0 — "Honest Daily Driver" Design

**Date:** 2026-11-30
**Status:** Draft — awaiting owner approval
**Supersedes:** CHANGELOG `[Unreleased]` limitation "Never executed on Windows or
against real hardware" (the owner has run it daily since 2026-11-08)

## Intent

v0.2.0 closes the gap between what TriGlyph *promises* and what it *does*.
Three independent reviewers audited the codebase; the owner's machine supplied
23 days of real-hardware evidence (settings, crash log, live process). The app
works. This release makes it honest, observable, and crash-free — and only then
does it earn polish in a later version.

## Evidence base (facts, not guesses)

From the owner's machine (`%APPDATA%\TriGlyph`):

- `settings.json`: afterburner theme, 0.5 s refresh, smoothing off, no
  write-only-on-change, autostart on, AIDA64 first in source priority.
- `crash.log`: 11 entries — 10 identical duplicate-ComboBox `XamlParseException`
  crashes (fixed in c47c6e2), and **1 unfixed crash**: `WM_QUERYENDSESSION` →
  WPF `ControlsTraceLogger` → `FileNotFoundException: System.Diagnostics.Tracing,
  Version=6.0.0.0` (2026-11-08 15:24, during logoff). Code review cannot find
  this; only a real shutdown can.
- The app process was running (PID 2344, started Nov 24) throughout this audit.

From the three-reviewer audit — **38 findings: 3 High, 15 Medium, 15 Low**
(two Hermes subagents + Pi, read-only; verdicts below are static-read facts
unless marked). Pi's grades were harsher on the untested App surface
(Testing C: zero Views/Interop/sources/host coverage) — that verdict is now
folded into the Testing row above.

### High — must fix

| ID | Location | Finding |
|----|----------|---------|
| F1 | TelemetryHost.cs:228-231 | °F mode shows the **Celsius number with an F suffix** (45 °C renders "45F"). Core's tested conversion (`TemperatureUnits.Format`) is never called by the App |
| F2 | TrayIcon.cs:51,61-86; DashboardView.xaml.cs:61-68 | Same unit bug reaches the tray tooltip and tray-icon colour bands (green at 45 "F") |
| F13 | App.xaml.cs:84-87 | `OnStartup` catch swallows every startup exception into `crash.log` and continues: theme/tray failure = silent no-op process, no window, no tray, no signal |
| F14 | App.xaml.cs:28-32,35-54 | `DispatcherUnhandledException` sets `e.Handled=true` for **everything** — any future exception freezes the UI on stale state with the only trace in a log the user never sees. Directly contradicts ARCHITECTURE.md:73-82 ("failure is always reported") |

### Medium

| ID | Location | Finding |
|----|----------|---------|
| T1 | WmiTemperatureSource.cs:204-211 | `Win32_TemperatureProbe` unit heuristic inconsistent with the (correct) ACPI path: `/10 if >1000` then a 0..150 check. Per CIM the probe reports tenths of **Kelvin** — a valid 308.1 (35 °C) becomes 308.1 and is rejected, while a Celsius-tenths 350 passes. Needs explicit `raw/10 - 273.15` (the one unverified assumption, flagged) |
| T2 | Sources × 3 | `Caveat` set on every degraded path, read by **nothing** — see Scope |
| T3 | Aida64SharedMemorySource.cs:174-250 | TOCTOU between `VirtualQuery` validation and `Marshal.Copy`: a fault there is `AccessViolationException` (corrupted-state — `catch (Exception)` cannot catch it) = process crash. Post-restart same-name section can serve a stale snapshot as a fresh reading; staleness guard is advisory only |
| T4 | HidEnumerator.cs:27-93 | Every enumeration failure silently shrinks the candidate list; a share-violation (vendor tool holds the panel) is indistinguishable from "no HID present" — the exact conflict the per-write model exists to tolerate |
| F3 | SettingsView.xaml.cs:95-105 | Invalid accent hex stored raw; `ThemeApplier.Set` swallows the `FormatException` and falls back with no explanation |
| F4 | TelemetryHost.cs:40-77 | `Rebuild()` discards the `TelemetryLoop` on **every** `Reconfigure` — smoothing window and dedup state thrown away; slider drags fire per event (a 0.5 s rig = a Rebuild per keystroke) |
| F5 | AppState.cs:30-43 | `AppendLog` caps entries at 400 but not string size; full WMI exception text lands in `Message`, and each tick re-lays-out the bound log lists |
| F6 | TelemetryHost.cs:73-77,112-118 | `writesEnabled` computed once per Rebuild; pinned-device fallback leaves a stale `_writer` and an unrefreshed match reason until Rescan |
| F7 | AppState.cs:30-54 | No thread-affinity guard on `State` mutations — safe only by the "dispatcher timer is the sole actor" accident; combined with F14 the failure mode is a silent freeze |
| F9 | DashboardView/AdvancedView/TrayIcon | Lambda `Ticked`/`PropertyChanged` subscriptions never detached; `SettingsView.Initialize` re-subscribes per Reload click (bounded duplicate today, latent leak tomorrow) |
| F10 | TrayIcon.cs:54-161 | Per-tick bitmap/icon churn correct on the normal path; residual handle-leak risk only on the exception path |
| F15 | App.xaml.cs:26-27,53 | `LogCrash` itself wrapped in an empty `catch` — a failure inside the crash logger vanishes entirely |
| F16 | DashboardView.xaml.cs:40-69 | `Refresh` returns silently when host/view not ready — stale UI indistinguishable from "no panel yet" |
| F20 | TelemetryHost.cs:53-64 | Commit 70938f7's reload fix is partly true: `ReloadSettings` never calls `RefreshDevice()`, so a changed `PinnedDevicePath` does not re-pin until manual Rescan |
| F21 | SettingsView.xaml.cs:82-271 | Half the setters persist immediately, half only reconfigure in memory — "Reload = discard" diverges from actual behavior per control |
| P1 | ThemeCatalog.cs:47 + ThemeDefinition.FromJson | **Theme clobber bug**: invalid user theme JSON falls back to a default whose Name normalizes to "glass"; `LoadFrom` then does `catalog[name] = theme`, so a broken user `themes/glass.json` overwrites the good built-in with defaults |
| P2 | AdvancedView.xaml:76 | Default payload `07 FF FF 00 2D 00` is 6 bytes but report 7 requires 64 — the default Send always fails; users must click "Fill 64 bytes" |

### Low (fix opportunistically, defer if the diff grows)

T5 `Reserved` as IntPtr in `SP_DEVICE_INTERFACE_DATA` gives cbSize=32 on x64 instead of 28 (consumed fields are inside 28, likely harmless) · T6 raw IntPtr HID handle without SafeHandle (no live leak — all consumers use `using`) · T7 AIDA64 swallows concrete exception types into a generic error · T8 1 MB alloc + UTF-8 decode per AIDA64 read (early-terminating, fine in practice) · T9 manual source accepts NaN/Infinity in the textbox (Core rejects downstream, so honesty holds — validate at the UI anyway) · T10/T8 `Thread.Sleep` retry backoff runs on the UI thread (~150 ms jank when the vendor tool holds the panel) · T11 sub-zero readings rejected without saying why · T12 HWiNFO unit check `IndexOf('C')` admits odd tokens · F8 same sleep issue, second call site · F11 no startup notice when settings.json was corrupt-and-defaulted · F12 static AIDA64 view never released across Rebuild churn · F17 settings Save/Load IO exceptions invisible · F18 `FindResource("Accent")` safe only by construction order · F19 raw console payload template hard-codes a frame in the view (knowledge belongs in `TemperatureFrame`) · F22 tray `Install` no double-install guard · P3 `TemperatureFrame.Bytes` is get-only but the array contents are mutable — hand a copy or a ReadOnlySpan · P5 `cbSize`/path-offset heuristics in `HidEnumerator`/`tools/probe` should use `Marshal.OffsetOf`-style layout; descriptor long-item encoding to be spec-checked against USB HID 1.11 §6.2.2.

### Verified correct (no action)

- `SP_DEVICE_INTERFACE_DETAIL_DATA` pattern, IOCTL code, and the P/Invoke
  signature set match documented patterns; `SetLastError` exactly where the
  error is consumed.
- AIDA64 never-unmap invariant holds (`UnmapViewOfFile` = import only, zero call
  sites, consistent with commit 1d56fe8).
- No live handle leak; no fabricated-reading path; Core re-validates finite +
  0..150 before smoothing and before write.
- All shared-memory pre-copy bounds checks sound (AIDA64 1 MiB + MEM_COMMIT;
  HWiNFO element-size gate).
- XAML: every `x:Name` resolves, every StaticResource key defined, both
  historical ComboBox fixes intact.
- The whole read→smooth→encode→write pipeline genuinely lives in Core; the App
  is mostly thin. All current ticks are UI-thread; the DispatcherTimer is the
  sole actor.

## Goals

- **G1 — Nothing silent.** Every caveat, fallback, and failure a source detects
  reaches the user's eyes in plain language.
- **G2 — No unhandled exits.** Shutdown/logoff, source crashes, corrupted-state
  exceptions: handled, logged, explained.
- **G3 — Explainable state.** The user can answer "what is it showing, from
  where, and how much do I trust it?" without opening a debugger.
- **G4 — Correctness.** Every verified bug fixed, with a regression test.
- **G5 — Truthful docs.** No claim in README/CHANGELOG that the code doesn't
  back.

## Non-goals

- UI redesign, new themes, temperature history graphs → deferred to v0.3.0
  (polish over a foundation that has one unfixed crash class is wasted work).
- New temperature sources.
- Real display blanking — impossible per `docs/PROTOCOL.md` (no blank command
  exists). The dead `BlankOnIdle` setting gets removed, not faked.

## Scope

### Fixes (must ship)

1. **Shutdown crash** — reproduce (launch + logoff/logon cycles on the owner's
   machine), fix the `System.Diagnostics.Tracing` load failure, verify a week of
   clean shutdowns. Handled at minimum via the dispatcher paths in item 2;
   publish-config root cause fixed if that is what it is.
2. **Honesty handlers (F13/F14/F15)** — startup failures reach the user
   (message + shutdown, or a degraded-mode banner); `DispatcherUnhandledException`
   shows the error and only then decides `e.Handled`; `LogCrash` loses its empty
   `catch`.
3. **°F display (F1/F2)** — route `State.Display` through
   `TemperatureUnits.Format`; tray tooltip and colour bands follow automatically;
   regression tests on both units.
4. **Probe unit fix (T1)** — explicit tenths-of-Kelvin conversion plus the
   board-not-core caveat; tests over CIM examples.
5. **`Caveat` surfaced (T2)** — carried in `TelemetryTickResult`, rendered in the
   dashboard status area and tray tooltip; Core test that it travels.
6. **AIDA64 hardening (T3/T7/F12)** — staleness bound (drop-and-remap cadence),
   guarded copy region that cannot fault into an uncatchable exception, concrete
   exception types appended to the reported error.
7. **Enumerator diagnostics (T4)** — enumeration returns diagnostics alongside
   candidates; a share-violation reports "vendor tool holds the panel".
8. **Rebuild/Reconfigure discipline (F4/F6/F20)** — incremental reconfigure (no
   state discard), debounced on slider drag; `ReloadSettings` re-pins via
   `RefreshDevice`; writes-enabled recomputed on device change.
9. **Persistence + input consistency (F21/F3/T9)** — one rule per control
   (persist-on-change with immediate Save, or in-memory); invalid accent and
   manual values explain themselves instead of failing silently.
10. **Event + thread hygiene (F7/F9/F16)** — subscriptions detached on
    Unloaded/Dispose; `AppState` gains a thread-affinity guard with a loud
    failure mode; a not-ready dashboard shows "starting up", not stale data.
11. **Interop + tray Low items (T5/T6/T10/F10/F22)** where the diff stays small;
    F11/F17/F18/F19 deferred to v0.3.0 with the UI work unless trivially fixed.
12. **Dead setting removed** — `BlankOnIdle`/`BlankAfterSeconds` deleted from
    `AppSettings` with repair tolerance for files that still name it (audit found
    nothing reads it).
13. **Theme clobber (P1)** — an invalid/unparseable user theme file must not
    overwrite the built-in it names: on parse failure, either keep the built-in
    or load the file under a distinct name; regression test for the
    `themes/glass.json` case (the owner's machine has a user themes dir).
14. **Raw console default payload (P2)** — default `PayloadBox` to a full 64-byte
    report-7 frame or auto-fill on report selection; test through
    `ReportConsolePolicy` that the shipped default evaluates Allowed.

### Features (ship in v0.2.0)

1. **Log ring + Log view** — bounded in-memory ring of structured events
   (ticks, failovers, caveats, write failures, device decisions) in
   `TriGlyph.Core`, rendered in a new Log view with a **Copy diagnostics
   bundle** button producing the same shape as `crash.log` plus recent ticks and
   the current settings minus secrets. This is what `DiagnosticsEnabled` was
   supposed to be; the setting becomes vestigial-but-honest (documented as
   on-by-default for the ring) rather than a mystery flag.
2. **Descriptor dump** — one-click export of the decoded 205-byte report
   inventory (report ids, kinds, byte lengths) to a file, so the first real
   characterization data leaves the machine even if the user never opens a
   console. Directly serves `docs/PROTOCOL.md`'s "other report ids may exist".
3. **Source health panel** — per-source state (live / last error / caveat /
   when it last succeeded) in Settings, so failover is visible instead of
   inferred.

### Tests to add (Pi's enumerated Core gaps)

`TemperaturePolicy.ToDisplayUnit` (zero tests today — the °F bug's root);
staleness boundary at `now - takenAt == StaleAfter`; write-failure *after* a
successful write stays non-stale; `TemperatureFrame.FromFahrenheit` out-of-range
(1000 °F must throw) and non-finite; descriptor `ReportCount > 1`,
`MaxAccumulatedBits` overflow, local-item reset; `ReportConsolePolicy` armed
write on `Output`-kind reports and null read buffer; `AppSettings`
`BlankAfterSeconds` clamps and `SchemaVersion` absence; `SourceFactory` unknown
names skipped/manual appended last/nulls ignored; theme clobber (P1).

### Docs

- README/CHANGELOG: replace the "never executed" limitation with the real one
  (single 205-byte descriptor inventory still unknown; blanking unavailable),
  version bump to 0.2.0, test-count sync — including the stale 0.1.0-beta
  entries ("102 unit tests", "four theme presets") and the "control transfers"
  wording (feature reports are HID transfers, not control transfers).
- CONTRIBUTING: development loop unchanged; note the `-v m` verbosity workaround
  for the MSBuild question-build race seen on at least one machine.

## Constraints

- All behaviour that can be tested stays in `TriGlyph.Core`; App changes keep
  the thin-adapter discipline.
- Every fix ships with its regression test (repo rule from `AuditRegressionTests`).
- CI must stay green: tests (Ubuntu) + WPF build/publish (Windows) + subsystem
  check.
- No elevation, no kernel driver, no vendor code — unchanged.

## Approaches considered

1. **UI-first delight release** (themes polish, graphs, mini mode): rejected —
  the app has an unfixed crash class and honest-failure gaps; decorating
  unvalidated behaviour multiplies rework.
2. **Test-only hardening release**: rejected — fixes user harm without making
  the improvement visible; the ring log costs little and pays every day.
3. **Honest Daily Driver (chosen)**: fix what is provably broken, surface what
  is provably silent, add the two features that most directly produce data the
  project needs (log ring, descriptor dump). Defer all visual redesign.

## Success criteria

- 113 + new tests green; CI green.
- Logoff/logon cycles produce zero `crash.log` entries over a day of use.
- °F toggle shows a converted number (spot-checked against the panel).
- A corrupt file in the owner's `themes/` dir cannot degrade a built-in preset.
- AIDA64 restarted while running does not crash the process and does not show a
  stale reading as fresh.
- ACPI fallback on a machine without AIDA64 shows the motherboard caveat
  visibly in the UI.
- `Copy diagnostics bundle` produces a report an issue-filer can paste.