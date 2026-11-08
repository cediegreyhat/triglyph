@echo off
setlocal
cd /d "%~dp0"

echo == tests ==
dotnet test tests\TriGlyph.Tests\TriGlyph.Tests.csproj -c Release
if errorlevel 1 exit /b 1

echo == publish win-x64 self-contained single file ==
dotnet publish src\TriGlyph.App\TriGlyph.App.csproj ^
    -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -o dist
if errorlevel 1 exit /b 1

echo == done ==
dir dist\TriGlyph.exe
