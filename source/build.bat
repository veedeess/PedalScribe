@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 goto nosdk
dotnet --list-sdks | findstr /r "^[89]\. ^1[0-9]\." >nul
if errorlevel 1 goto nosdk

echo Building PedalScribe...
dotnet publish PedalScribe.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -o "%~dp0dist"
if errorlevel 1 (
  echo.
  echo Build failed - copy the errors above and send them over.
  pause
  exit /b 1
)

echo.
echo Done:  %~dp0dist\PedalScribe.exe
echo That one .exe is all you need - copy it anywhere, no install required.
pause
exit /b 0

:nosdk
echo The .NET 8 SDK isn't installed.
echo Install it once with this command (or from https://dotnet.microsoft.com/download/dotnet/8.0):
echo.
echo     winget install Microsoft.DotNet.SDK.8
echo.
echo Then close this window and run build.bat again.
pause
exit /b 1
