# Contributing to TriGlyph

Thanks for helping improve TriGlyph. The project is small and deliberately
boring: one pure core, one WPF shell, one xunit suite.

## Ground rules

- **No vendor code.** TriGlyph is clean-room. Do not copy from the vendor
  driver, its bundled HWiNFO SDK, or any binary obtained from the update
  endpoint in `docs/PROTOCOL.md`.
- **No elevation, no kernel driver.** A change that needs admin rights to work
  is the wrong change.
- **Never fabricate a temperature.** A source that cannot produce a reading
  must report itself unavailable.

## Layout

- `src/TriGlyph.Core` — pure logic, no Windows dependencies. All behaviour
  that can be tested belongs here.
- `src/TriGlyph.App` — WPF shell, HID interop, temperature sources, services.
- `tests/TriGlyph.Tests` — xunit tests over `TriGlyph.Core`.

## Development loop

```bash
dotnet test tests/TriGlyph.Tests/TriGlyph.Tests.csproj -c Release
dotnet format src/TriGlyph.Core/TriGlyph.Core.csproj --verify-no-changes
dotnet format src/TriGlyph.App/TriGlyph.App.csproj --verify-no-changes
./build.sh          # tests + self-contained win-x64 publish + PE subsystem patch
```

The build runs on Linux. The Windows CI job is the only check that the WPF
project compiles against the real desktop SDK, so keep XAML changes conservative
and read that job's result before merging.

### MSBuild question-build race

On at least one Windows host, `dotnet build -q` / `dotnet test` intermittently
fails with a garbled one-line `MSBUILD : error :` and no MSB code - a race
between one project's clean and another's build on a fresh `bin/`/`obj/`. Build
at default or `-v m` verbosity (`dotnet build -v m`, then
`dotnet test --no-build`); quiet mode only becomes reliable once `obj/` exists.

## Adding a temperature source

Add the source behind an interface in `TriGlyph.Core`, register it in the
priority chain, and cover success, unavailable and stale cases with tests.
See the `triglyph-add-temperature-source` skill in the agent workspace for the
full checklist.

## Commits and PRs

Write commit messages in `type(scope): summary` form. Keep a PR to one concern,
include the test that proves it, and update `CHANGELOG.md` under `Unreleased`.

## Where to report bugs

Open an issue with the Windows version, device VID:PID (normally `1a2c:4184`),
the TriGlyph version, and the Relevant Log excerpt from the app's log ring.