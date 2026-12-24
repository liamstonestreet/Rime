# Rime setup launcher.
#
#   irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1 | iex
#
# Finds the latest Rime release (or the newest commit on main when there is no release yet),
# downloads the matching Rime Setup window and opens it. Nothing is installed until you
# choose Install in that window.
#
# Options (pass them by running the script block directly):
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1))) -Ref v1.0.0
#   -Ref <tag|branch|commit>  install a specific version
#   -NoGui                    install in this console instead of a window
#   -Spicetify, -Notifications  optional integrations (console mode)
# Environment overrides for the irm | iex form: RIME_REF, RIME_NO_GUI=1.
#
# Everything runs inside this script block, so your PowerShell session's settings are untouched.
& {
  [CmdletBinding()]
  param(
    [ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository = 'liamstonestreet/Rime',
    [ValidatePattern('^[A-Za-z0-9_.-]*$')][string]$Ref = $env:RIME_REF,
    [switch]$NoGui,
    [switch]$Notifications,
    [switch]$Spicetify,
    [switch]$ConfigureTaskbar,
    [switch]$ResetSettings,
    [switch]$Windhawk,
    [switch]$Btop,
    [switch]$Cursor,
    [switch]$VideoTools
  )
  $ErrorActionPreference = 'Stop'
  $ProgressPreference = 'SilentlyContinue'
  if ($env:RIME_NO_GUI -eq '1') { $NoGui = $true }
  if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem) { throw 'Rime needs 64-bit Windows 10 or 11.' }
  if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { throw 'PowerShell is in restricted language mode on this PC (usually a work or school policy), so Rime Setup cannot run.' }
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

  # Always run setup in 64-bit Windows PowerShell (STA for the window), whatever started us.
  $powershell = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
  if (-not [Environment]::Is64BitProcess) { $powershell = Join-Path $env:WINDIR 'Sysnative\WindowsPowerShell\v1.0\powershell.exe' }

  Write-Host 'Rime Setup' -ForegroundColor Cyan
  Write-Host '  Finding the latest version...' -ForegroundColor DarkGray
  $headers = @{ 'User-Agent' = 'RimeSetup'; 'Accept' = 'application/vnd.github+json' }
  $label = $null
  if ($Ref) { $label = $Ref }
  else {
    try {
      $release = Invoke-RestMethod -UseBasicParsing -Headers $headers -TimeoutSec 20 "https://api.github.com/repos/$Repository/releases/latest"
      $Ref = $release.tag_name; $label = $release.tag_name
    } catch {
      # No published release yet (404) or the API is unavailable: use the newest commit on main,
      # pinned by its SHA so the setup window and the installed source always match.
      try {
        $commit = Invoke-RestMethod -UseBasicParsing -Headers $headers -TimeoutSec 20 "https://api.github.com/repos/$Repository/commits/main"
        $Ref = $commit.sha; $label = "Development build (main @ $($commit.sha.Substring(0, 7)))"
      } catch { $Ref = 'main'; $label = 'Development build (main)' }
    }
  }
  Write-Host "  Version: $label" -ForegroundColor DarkGray

  # Download the setup window and its two small assets for exactly this version.
  $setupDir = Join-Path $env:LOCALAPPDATA 'Rime\setup\app'
  New-Item -ItemType Directory -Force $setupDir | Out-Null
  $files = @(
    @{ Path = 'setup/RimeSetup.ps1'; Name = 'RimeSetup.ps1'; Required = $true },
    @{ Path = 'setup/hero.jpg'; Name = 'hero.jpg'; Required = $false },
    @{ Path = 'control-center/Fonts/Sora-Regular.ttf'; Name = 'Sora-Regular.ttf'; Required = $false }
  )
  foreach ($file in $files) {
    $target = Join-Path $setupDir $file.Name
    $saved = $false
    # A release made before the setup window existed falls back to main's window, which
    # still installs the requested version.
    foreach ($candidate in @($Ref, 'main') | Select-Object -Unique) {
      try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 60 -Uri "https://raw.githubusercontent.com/$Repository/$candidate/$($file.Path)" -OutFile "$target.download"; Move-Item -Force "$target.download" $target; $saved = $true; break }
      catch { Remove-Item -LiteralPath "$target.download" -Force -ErrorAction SilentlyContinue }
    }
    if (-not $saved -and $file.Required) { throw "Could not download Rime Setup from GitHub. Check your internet connection and try again." }
  }

  $quote = { param($value) '"' + ([string]$value).Replace('"', '\"') + '"' }
  $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA')
  if (-not $NoGui) { $arguments += @('-WindowStyle', 'Hidden') }
  $arguments += @('-File', (& $quote (Join-Path $setupDir 'RimeSetup.ps1')), '-Repository', $Repository, '-Ref', $Ref, '-VersionLabel', (& $quote $label), '-AssetDir', (& $quote $setupDir))
  if ($NoGui) {
    $arguments += '-Console'
    if ($Spicetify) { $arguments += '-Spicetify' }
    if ($Notifications) { $arguments += '-Notifications' }
    if ($ConfigureTaskbar) { $arguments += '-ConfigureTaskbar' }
    if ($ResetSettings) { $arguments += '-ResetSettings' }
    if ($Windhawk) { $arguments += '-Windhawk' }
    if ($Btop) { $arguments += '-Btop' }
    if ($Cursor) { $arguments += '-Cursor' }
    if ($VideoTools) { $arguments += '-VideoTools' }
    $process = Start-Process -FilePath $powershell -ArgumentList ($arguments -join ' ') -NoNewWindow -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Rime installation failed (exit $($process.ExitCode)). Run the same command again to retry; your settings are kept." }
  } else {
    Start-Process -FilePath $powershell -ArgumentList ($arguments -join ' ') | Out-Null
    Write-Host '  Rime Setup is open in a new window. You can close this one.' -ForegroundColor Green
  }
} @args
