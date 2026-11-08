#!/usr/bin/env bash
# Builds TriGlyph.exe: self-contained, single file, no runtime install required.
set -euo pipefail
cd "$(dirname "$0")"

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$HOME/.dotnet}"

# The .NET CLI's AnsiConsole crashes on Linux when TERM points at a missing/invalid
# terminfo entry (e.g. TERM=dumb), aborting the whole build. Force a known-good
# terminal type for this non-interactive build script.
export TERM=xterm-256color

echo "== tests =="
dotnet test tests/TriGlyph.Tests/TriGlyph.Tests.csproj -c Release

echo "== compile win32 icon resource =="
cd src/TriGlyph.App
x86_64-w64-mingw32-windres app.rc -O coff -o /tmp/app.res
cd ../..

echo "== publish win-x64 self-contained single file =="
dotnet publish src/TriGlyph.App/TriGlyph.App.csproj \
    -c Release -r win-x64 --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -o dist

echo "== embed PE icon =="
wine tools/rcedit.exe dist/TriGlyph.exe --set-icon src/TriGlyph.App/icon.ico || echo "rcedit failed, continuing"

echo "== force GUI subsystem =="
# MSBuild applies this during a Windows build; off Windows it only emits NETSDK1074,
# leaving a console-subsystem apphost that would flash a console window on launch.
python3 tools/patch-subsystem.py dist/TriGlyph.exe

echo
echo "Output:"
ls -la dist/TriGlyph.exe
file dist/TriGlyph.exe
