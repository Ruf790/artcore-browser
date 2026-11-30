@echo off
rem ArtCore Browser: build the program and the installer on Windows.
rem Needs the .NET SDK 8 (with the .NET Framework 4.8 targeting pack) and Inno Setup 6.
setlocal
cd /d "%~dp0"

dotnet run -c Release --project tests\Core.Tests || goto :error
dotnet build src\Browser\ArtCoreBrowser.csproj -c Release -o dist\ArtCoreBrowser || goto :error
copy /y "%WINDIR%\System32\msvcp140.dll" dist\ArtCoreBrowser\ >nul
copy /y "%WINDIR%\System32\vcruntime140.dll" dist\ArtCoreBrowser\ >nul
copy /y "%WINDIR%\System32\vcruntime140_1.dll" dist\ArtCoreBrowser\ >nul

start "" /wait dist\ArtCoreBrowser\ArtCoreBrowser.exe --selftest
if errorlevel 1 (
  type "%TEMP%\artcore_browser_selftest.txt"
  goto :error
)
type "%TEMP%\artcore_browser_selftest.txt"

set ISCC="%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist %ISCC% set ISCC="%ProgramFiles%\Inno Setup 6\ISCC.exe"
%ISCC% setup.iss || goto :error
echo.
echo Done: installer\
exit /b 0

:error
echo Build failed.
exit /b 1
