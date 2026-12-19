@echo off
rem Rime Setup. Double-click to open the installer window.
rem Next to the Rime source (an extracted download or a clone), it installs that folder.
rem On its own (for example, downloaded from GitHub Releases), it downloads the latest release.
setlocal
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"

if exist "%~dp0setup\RimeSetup.ps1" if exist "%~dp0install.ps1" (
  start "" "%PS%" -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File "%~dp0setup\RimeSetup.ps1" -SourceDir "%~dp0."
  exit /b 0
)

echo Starting Rime Setup...
"%PS%" -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; [Net.ServicePointManager]::SecurityProtocol=[Net.ServicePointManager]::SecurityProtocol -bor 3072; try { & ([scriptblock]::Create((Invoke-RestMethod -UseBasicParsing 'https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1'))) } catch { Write-Host ''; Write-Host $_.Exception.Message -ForegroundColor Red; Write-Host ''; Read-Host 'Press Enter to close'; exit 1 }"
