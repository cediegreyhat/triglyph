# Changelog

All notable changes to TriGlyph. Format loosely follows [Keep a Changelog](https://keepachangelog.com/).

## [0.2.1] - 2026-12-06

### Changed
- Telemetry ticks run off the UI dispatcher; only the final state mutation is marshalled back, so a contended HID write can no longer freeze the window.

### Fixed
- `DiagnosticsLog.RenderBundle` no longer reads the ring count outside the lock, so the header and the rows it prints always describe the same ring.
- `AdvancedView` and `SettingsView` now attach/detach their host subscriptions consistently on `Loaded`/`Unloaded`.
- Per-source health is pruned when the loop identity changes, so a removed source cannot keep showing a stale row.
- Formatting drift in `ThemeCatalog.LoadFrom` cleaned up; CI now verifies `dotnet format` for both projects.

## [0.2.0] - 2026-11-30

"Honest Daily Driver" - the release that closes the gap between what TriGlyph
promises and what it does. Every defect fixed below has a regression test
behind it, every failure now reach a person instead of dying silently, and the
features that make a problem diagnosable are shipped, not planned.

### Added
- **Event ring + Log view.** Every tick, failover, caveat, write failure and
  device decision is recorded in a bounded ring buffer and shown on a new Log
  page. **Copy diagnostics bundle** produces version, device, settings (values
  that look like secrets are redacted) and recent events - the same shape as
  `crash.log`, plus context.
- **Source health panel.** Each configured source reports live/failed state,
  its last success time and any caveat, beside the priority list in Settings.
  Failover is a fact on screen instead of an inference.
- **Descriptor export.** One click on the Advanced page writes the connected
  panel's descriptor - identity, raw bytes, decoded inventory - to
  `%APPDATA%\TriGlyph\logs\descriptor-export.txt`. Setting
  `TRIGLYPH_DUMP_DESCRIPTOR=1` dumps every enumerated interface's capabilities
  at startup; no rebuild required.
- **Window geometry persistence.** Window size and maximized state round-trip
  through settings. Impossible values (a monitor that is no longer plugged in,
  a hand-edited file) reset to unset rather than restoring a window nobody
  can click.

### Fixed
- **Temperature display units.** Fahrenheit mode showed the Celsius reading
  with an F suffix, in the dashboard and in the tray tooltip. Conversion now
  runs once, in the shared core, before anything binds; thresholds still
  reason in Celsius.
- **Crash honesty.** A startup failure now reports and exits instead of
  zombifying into a windowless process. Unhandled dispatcher exceptions reach
  the user and the log ring. The crash logger itself can no longer fail
  silently.
- **WMI temperature probe units.** Readings were interpreted with a
  `>1000 means tenths-of-a-degree` heuristic that rejected every genuine
  reading and accepted Celsius-scaled garbage. Both WMI paths now convert
  tenths of a Kelvin in one shared, tested place.
- **Built-in themes are protected.** A malformed or nameless user theme file
  can no longer overwrite the built-in preset it named with a half-repaired
  default; invalid themes are ignored and reported.
- **AIDA64 shared memory.** The read window is guarded against the
  uncatchable `AccessViolationException`; the cached view is dropped and
  re-mapped on a fixed cadence so a restarted AIDA64 can never serve a stale
  snapshot; a registry-mirror failure now names its exception.
- **Enumeration diagnostics.** When another program holds the panel open,
  the device list says so instead of quietly shrinking to look like an
  unplugged device.
- **Settings responsiveness.** Changing a setting no longer discards the
  loop's smoothing window and deduplication state on every slider event; the
  telemetry loop rebuilds only on a genuine device change, and re-pins the
  device on reload; write permissions and the writer recompute with the
  device.
- **Settings consistency.** Every control persists on change; an invalid
  accent says why it was dropped; the manual entry box refuses NaN, Infinity
  and out-of-panel values, with the reason shown.
- **UI hygiene.** View-state mutations are thread-guarded; event subscriptions
  in the Dashboard and Settings views are detachable and actually detached
  (no more re-entrancy and double updates); an undrawn dashboard reads
  "starting up" instead of showing stale data.
- **Console payload.** The raw-report console's default payload is the
  correctly padded frame the protocol actually requires, built by the shared
  core and verified by policy, instead of a stub that could never succeed.
- **Tray.** A second instance refuses to start and reports why; the tooltip
  carries the active source's caveat in compact form.

### Removed
- `BlankOnIdle` / `BlankAfterSeconds` settings - nothing read them and
  blanking the panel is impossible per `docs/PROTOCOL.md`. Files that still
  contain the keys load fine; the keys are dropped on the next save.
- The dead `WindowsTemperatureProbe` source, from every layer it touched.

## [Unreleased]

### Fixed
- All seven shipped themes (`afterburner`, `neon`, `arctic` included) now resolve to their own presets instead of falling back to `glass`; the theme picker and catalog expose the full set.
- HWiNFO shared memory: corrected swapped header offsets; the source can now decode readings instead of always rejecting the element size.
- Telemetry: invalid readings are rejected before smoothing; a broken high-priority source no longer hides a healthy fallback or poisons EMA state.
- Settings Reload now reconfigures the telemetry host, so interval, sources and the unsafe-write gate cannot stay stale in memory.
- Only exactly identified panels are auto-written; structural matches require pinning the device path first.
- HID: fail closed when the feature-report length is unknown; validate raw-console reads and report ids.
- AIDA64: validate committed/readable memory before copying, close stale mapping handles, and return no data on partial registry reads.
- WMI result collections, theme enumeration errors, NaN EMA alpha, malformed descriptor sizes, stale report lists and autostart validation hardened.
- Docs: corrected the no-HWiNFO/no-other-process claim, binary size and verification instructions. Removed the unused `tools/rcedit.exe`; release publishes `SHA256SUMS`.

## [0.1.1-beta] - 2026-11-02

### Added
- `DiagnosticsEnabled` setting (default off) documenting TriGlyph's local-only, no-telemetry stance.
- Retry with backoff in `HidPanelWriter` for transient HID contention.
- Payload length validation in `HidFeatureChannel.TrySetFeature`.

### Changed
- Version bumped to 0.1.1-beta.

## [0.1.0-beta] - 2026-10-16

First beta. Everything below is new.

### Added

- Self-contained WPF control panel for the KF420/KF620 DGT three-digit display.
  Single `TriGlyph.exe`, no installer, no admin, no kernel driver.
- Pluggable temperature sources, tried in priority order: LibreHardwareMonitor WMI,
  OpenHardwareMonitor WMI, HWiNFO shared memory, ACPI thermal zone, Windows
  temperature probe, manual value.
  No source ever fabricates a reading - it reports unavailable instead.
- **Report descriptor decoder.** Reads the panel's undocumented 205-byte descriptor
  over `IOCTL_HID_GET_REPORT_DESCRIPTOR` and parses it, so report ids the vendor
  never published can be discovered rather than guessed.
- **Raw feature-report console** with a safety gate: report 7 is always permitted,
  any other report id requires explicitly arming unsafe writes.
- Auto-detection with a stated reason, plus manual pinning of a device path.
- Four theme presets (`glass`, `softlight`, `industrial`, `editorial`) as editable
  JSON in `themes/`; user files override built-ins. Accent override, °C/°F,
  refresh interval, optional smoothing.
- Tray icon drawn at runtime and coloured by temperature.
- Run-at-login via `HKCU\...\Run` (per-user, never elevated).
- 102 unit tests, all runnable on Linux.

### Known limitations

- **Never executed on Windows or against real hardware.** The wire protocol is
  transcribed from the independently verified `tzmrit-dgt-linux` project; the HID
  path here has not been exercised on a physical device.
- Window icon embedded as a WPF resource (0.1.0-beta refresh). No version resource
  in the published exe (`NETSDK1074`). The PE subsystem is patched to GUI so no
  console window appears.
- Display blanking is not implemented: no blank/off command is known.
- RGB and fan control are not reachable - those connect to motherboard headers, not
  to this USB device.
- Only temperature semantics are enforced (0-150 °C). The hardware itself accepts
  any three digits, so other values can be sent via the raw console.

### Security

- Replaces the vendor "JL DGT" tool, which ships HWiNFO32.DLL renamed as
  `api-ms-win-core-sysinfo-825-{32,64}.dll` and installs HWiNFO's ring-0 driver.
  TriGlyph requires no elevation and installs nothing.