# Changelog

All notable changes to TriGlyph. Format loosely follows [Keep a Changelog](https://keepachangelog.com/).

## [0.2.0] - 2026-11-30

"Honest Daily Driver" - the release that closes the gap between what
TriGlyph promises and what it does. Three independent audits found 38
findings; the owner's machine supplied 23 days of real-hardware evidence.
Every verified bug is fixed with a regression test, every silent failure
now speaks, and the two features that produce data the project needs -
the structured log ring and the descriptor exports - are in.

### Added
- **Event ring + Log view.** A bounded, structured ring of ticks, failovers, caveats, write failures and device decisions (`TriGlyph.Core.DiagnosticsLog`), rendered in a new Log page, with a **Copy diagnostics bundle** button producing version, device, settings (secret-shaped lines redacted) and recent events - the same shape as `crash.log` plus context.
- **Source health panel.** Per-source live/failed state, last success time and caveat beside the priority list in Settings, so failover is a fact on screen instead of an inference.
- **Descriptor export.** One click on the Advanced page writes the connected panel's descriptor (identity, raw bytes, decoded inventory) to `%APPDATA%\TriGlyph\logs\descriptor-export.txt`; `TRIGLYPH_DUMP_DESCRIPTOR=1` dumps every enumerated interface's capabilities at startup without a rebuild.
- **Window geometry persistence.** Size and maximized state round-trip through settings; impossible values (unplugged monitor, hand-edited file) reset to unset rather than restoring a window nobody can click.

### Fixed
- **°F display (F1/F2).** Fahrenheit mode showed the Celsius number with an F suffix, in the dashboard and the tray tooltip. Conversion now happens in Core before anything binds; thresholds still reason in Celsius.
- **Startup and dispatch honesty (F13/F14/F15).** A startup failure reports and exits instead of zombifying as a windowless process; dispatcher exceptions surface to the user and the log ring; the crash logger itself can no longer fail silently.
- **WMI units (T1).** `Win32_TemperatureProbe` readings were interpreted with a `>1000 means tenths` heuristic that rejected every genuine reading and accepted Celsius-scaled garbage; both WMI paths convert tenths of Kelvin in one tested place (`ThermalUnits`).
- **Theme clobber (P1).** A malformed or nameless user `themes/*.json` overwrote the built-in preset it named with a half-repaired default; strict `TryFromJson` plus a de-defaulted `Name` initializer close both doors.
- **AIDA64 (T3/T7).** The VirtualQuery->Copy window is guarded against the uncatchable `AccessViolationException`; the cached view is dropped and re-mapped on a cadence so a restarted AIDA64 cannot serve a stale snapshot; the registry mirror failure names its exception.
- **Enumeration diagnostics (T4).** A share-violation now reports "another program holds it open" instead of silently shrinking the candidate list to look like an unplugged panel.
- **Reconfigure discipline (F4/F6/F20).** A settings change no longer discards the loop's smoothing window and dedup state per slider event; `ReloadSettings` re-pins the device; the writer and write-permission recompute on device change.
- **Settings consistency (F21/F3/T9).** Every control persists on change; an invalid accent says why it was dropped; the manual box refuses NaN/Infinity and out-of-panel values with the reason.
- **Hygiene (F7/F9/F16).** `AppState` mutations are thread-guarded; view subscriptions are detachable and detached; an undrawn dashboard says "starting up" instead of showing stale data.
- **Console default (P2).** The raw-report console's default payload is the legal padded frame, built by Core and verified by policy, instead of a 6-byte stub that always failed.
- **Tray (F22 + honesty).** Double-install guard; the tooltip carries the source caveat in a compact form.

### Removed
- `BlankOnIdle`/`BlankAfterSeconds` - nothing read them and blanking is impossible per `docs/PROTOCOL.md`; files naming them still load, keys dropped on next save.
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