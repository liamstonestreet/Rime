<#
.SYNOPSIS
  Rime Setup: the graphical installer for Rime.

.DESCRIPTION
  A WPF wizard (Welcome > System check > Options > Install > Finish) around install.ps1.
  It checks the PC before changing anything, downloads a pinned Rime source (or uses a
  local folder), runs install.ps1 in a child process and shows its progress.

  Normally started by bootstrap.ps1 or Rime-Setup.cmd. Run directly from a source tree:
    powershell -NoProfile -ExecutionPolicy Bypass -STA -File .\setup\RimeSetup.ps1 -SourceDir .

  -Console runs the same checks and installation in this console without a window.
#>
[CmdletBinding()]
param(
  # Local Rime source tree. When omitted, setup downloads $Repository at $Ref.
  [string]$SourceDir,
  [ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository = 'liamstonestreet/Rime',
  [ValidatePattern('^[A-Za-z0-9_.-]+$')][string]$Ref = 'main',
  # Shown to the user, for example "v1.2.0" or "Development build (main @ 1a2b3c4)".
  [string]$VersionLabel,
  # Folder holding hero.jpg and Sora-Regular.ttf. Defaults to this script's folder.
  [string]$AssetDir,
  [string]$PackDir = (Join-Path $env:USERPROFILE '.glzr\zebar\rime'),
  # Run without a window (also used when WPF is unavailable).
  [switch]$Console,
  # Console-mode options; the window offers these as toggles.
  [switch]$Notifications,
  [switch]$Spicetify,
  [switch]$NoRestart,
  [switch]$ConfigureTaskbar,
  [switch]$ResetSettings,
  [switch]$Windhawk,
  [switch]$Btop,
  [switch]$Cursor,
  [switch]$VideoTools,
  # Development: replace install.ps1 with another script (for example a simulated installer).
  [string]$InstallScript,
  # Development: click through every page, save a PNG of each to this folder, then exit.
  [string]$SelfTest
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Off

# --------------------------------------------------------------------------------------------
# Shared state
# --------------------------------------------------------------------------------------------
$here = $PSScriptRoot
if (-not $AssetDir) { $AssetDir = $here }
if ($SourceDir) { $SourceDir = [IO.Path]::GetFullPath($SourceDir.TrimEnd('\', '"')) }
$PackDir = [IO.Path]::GetFullPath($PackDir)
$rimeData = Join-Path $env:LOCALAPPDATA 'Rime'
$logDir = Join-Path $rimeData 'setup\logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$logPath = Join-Path $logDir ("setup-{0:yyyyMMdd-HHmmss}.log" -f (Get-Date))
$isLocal = [bool]$SourceDir
if (-not $VersionLabel) { $VersionLabel = if ($isLocal) { 'Local source' } else { "Rime ($Ref)" } }
$powershellExe = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
if (-not [Environment]::Is64BitProcess -and [Environment]::Is64BitOperatingSystem) { $powershellExe = Join-Path $env:WINDIR 'Sysnative\WindowsPowerShell\v1.0\powershell.exe' }

$sync = [hashtable]::Synchronized(@{ Checks = [hashtable]::Synchronized(@{}); Facts = [hashtable]::Synchronized(@{}); ChecksDone = $false; Cancel = $false; ProcessId = 0 })
$queue = New-Object 'System.Collections.Concurrent.ConcurrentQueue[object]'

$existingInfo = $null
$existingInstall = Test-Path -LiteralPath (Join-Path $PackDir 'RimeControlCenter.exe')
try { $existingInfo = Get-Content -LiteralPath (Join-Path $PackDir 'install-info.json') -Raw | ConvertFrom-Json } catch {}
# A release tag (v0.1.1-beta) has release notes; a commit SHA or 'main' does not.
$isRelease = -not $isLocal -and $Ref -and $Ref -notmatch '^(main|[0-9a-f]{40})$'
$upToDate = $existingInstall -and -not $isLocal -and $existingInfo -and $existingInfo.source -eq 'github' -and [string]$existingInfo.ref -eq $Ref

function Write-SetupLog([string]$text) { try { [IO.File]::AppendAllText($logPath, $text + "`r`n", [Text.Encoding]::UTF8) } catch {} }
Write-SetupLog "Rime Setup started $(Get-Date -Format o)"
Write-SetupLog "Version: $VersionLabel | Repository: $Repository | Ref: $Ref | Source: $(if ($isLocal) { $SourceDir } else { 'download' }) | Pack: $PackDir"

function Start-Worker([scriptblock]$work, [object[]]$arguments) {
  $runspace = [RunspaceFactory]::CreateRunspace()
  $runspace.ApartmentState = 'STA'
  $runspace.Open()
  $shell = [PowerShell]::Create()
  $shell.Runspace = $runspace
  [void]$shell.AddScript($work)
  foreach ($argument in $arguments) { [void]$shell.AddArgument($argument) }
  return @{ Shell = $shell; Handle = $shell.BeginInvoke(); Runspace = $runspace }
}

# --------------------------------------------------------------------------------------------
# System check (runs in a background runspace; never changes anything)
# --------------------------------------------------------------------------------------------
$checkOrder = @(
  @{ id = 'windows'; title = 'Windows' },
  @{ id = 'dotnet'; title = '.NET Framework 4.8' },
  @{ id = 'network'; title = 'Internet connection' },
  @{ id = 'disk'; title = 'Disk space' },
  @{ id = 'node'; title = 'Node.js' },
  @{ id = 'glazewm'; title = 'GlazeWM' },
  @{ id = 'zebar'; title = 'Zebar' },
  @{ id = 'winget'; title = 'Windows Package Manager' },
  @{ id = 'account'; title = 'User account' },
  @{ id = 'smartapp'; title = 'Smart App Control' },
  @{ id = 'rime'; title = 'Rime' }
)

$CheckWorker = {
  param($sync, $opt)
  $ErrorActionPreference = 'Stop'
  function Set-Check([string]$id, [string]$status, [string]$detail, [string]$action) { $sync.Checks[$id] = @{ status = $status; detail = $detail; action = $action } }
  function Find-Exe([string]$name, [string[]]$candidates) {
    $found = Get-Command $name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { return $found.Source }
    return $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
  }
  function Get-FileVersionText([string]$path) { try { $v = (Get-Item -LiteralPath $path).VersionInfo; if ($v.ProductVersion) { return 'v' + ($v.ProductVersion -replace '[+\s].*$', '') } } catch {}; return 'installed' }
  $env:Path = [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('Path', 'User')
  $missing = New-Object System.Collections.ArrayList
  try {
    # Windows
    try {
      $nt = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
      $build = [int]$nt.CurrentBuildNumber
      $name = [string]$nt.ProductName; if ($build -ge 22000) { $name = $name -replace 'Windows 10', 'Windows 11' }
      $text = "$name $($nt.DisplayVersion) (build $build)".Replace('  ', ' ')
      if (-not [Environment]::Is64BitOperatingSystem) { Set-Check 'windows' 'fail' "$text. Rime needs 64-bit Windows 10 or 11." }
      elseif ($build -lt 17763) { Set-Check 'windows' 'fail' "$text. Rime needs Windows 10 version 1809 or newer." }
      else { Set-Check 'windows' 'pass' $text }
    } catch { Set-Check 'windows' 'warn' "Could not read the Windows version: $($_.Exception.Message)" }

    # .NET Framework 4.8 and its compiler (helpers are compiled on this PC)
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $release = 0; try { $release = [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release } catch {}
    if (-not (Test-Path -LiteralPath $csc)) { Set-Check 'dotnet' 'fail' 'The 64-bit .NET Framework compiler is missing. Turn on .NET Framework 4.8 in Windows Features, then check again.' 'features' }
    elseif ($release -lt 528040) { Set-Check 'dotnet' 'fail' '.NET Framework 4.8 is not installed. Install it from Microsoft, then check again.' 'dotnet' }
    else { Set-Check 'dotnet' 'pass' 'Installed, with the compiler Rime uses to build its helpers' }

    # Applications. Detection mirrors setup-prerequisites.ps1.
    $npm = Find-Exe 'npm.cmd' @("$env:ProgramFiles\nodejs\npm.cmd")
    $node = if ($npm) { Join-Path (Split-Path $npm) 'node.exe' } else { $null }
    if ($node -and (Test-Path -LiteralPath $node)) {
      $nodeVersion = $null; try { $nodeVersion = [version]((& $node --version 2>$null) -replace '^v', '').Trim() } catch {}
      if ($nodeVersion -and $nodeVersion.Major -lt 18) { Set-Check 'node' 'fail' "Node.js v$nodeVersion is too old; Rime's bar needs version 18 or newer. Update Node.js, then check again." 'node' }
      else { Set-Check 'node' 'pass' $(if ($nodeVersion) { "v$nodeVersion" } else { 'Installed' }) }
    } else { [void]$missing.Add('Node.js LTS'); Set-Check 'node' 'install' 'Not found. Setup will install Node.js LTS with WinGet.' }

    $glazePaths = @("$env:ProgramFiles\glzr.io\GlazeWM\glazewm.exe", "$env:LOCALAPPDATA\Programs\glzr.io\GlazeWM\glazewm.exe")
    $glaze = Find-Exe 'glazewm.exe' $glazePaths
    if ($glaze -and $glaze -match '\\cli\\') { $main = Join-Path (Split-Path (Split-Path $glaze)) 'glazewm.exe'; if (Test-Path -LiteralPath $main) { $glaze = $main } }
    $sync.Facts.glazePath = $glaze
    $glazeConfig = Join-Path $env:USERPROFILE '.glzr\glazewm\config.yaml'
    $sync.Facts.glazeConfigExists = Test-Path -LiteralPath $glazeConfig
    if ($glaze) {
      $configText = if ($sync.Facts.glazeConfigExists) { 'Your config will be backed up, then updated for Rime.' } else { 'Setup will create its first config.' }
      Set-Check 'glazewm' 'pass' "$(Get-FileVersionText $glaze). $configText"
    } else { [void]$missing.Add('GlazeWM'); Set-Check 'glazewm' 'install' 'Not found. Setup will install GlazeWM with WinGet.' }

    $zebar = Find-Exe 'zebar.exe' @("$env:ProgramFiles\glzr.io\Zebar\zebar.exe", "$env:LOCALAPPDATA\Programs\glzr.io\Zebar\zebar.exe")
    if ($zebar) { Set-Check 'zebar' 'pass' "$(Get-FileVersionText $zebar). Rime's bar will be added to its startup list." }
    else { [void]$missing.Add('Zebar'); Set-Check 'zebar' 'install' 'Not found. Setup will install Zebar with WinGet.' }
    $sync.Facts.missing = @($missing)

    $winget = Get-Command winget.exe -ErrorAction SilentlyContinue
    if (-not $missing.Count) { Set-Check 'winget' 'pass' $(if ($winget) { 'Available (not needed: everything is installed)' } else { 'Not needed: everything is installed' }) }
    elseif ($winget) { Set-Check 'winget' 'pass' "Available to install $($missing -join ', ')" }
    else { Set-Check 'winget' 'warn' 'Not found. Setup will try to repair it. If that fails, install App Installer from the Microsoft Store.' 'winget' }

    # Network: only the hosts this run actually needs.
    $hosts = New-Object System.Collections.ArrayList
    if (-not $opt.IsLocal) { [void]$hosts.Add('https://codeload.github.com') }
    $sourceRoot = if ($opt.IsLocal) { $opt.SourceDir } else { Join-Path $env:LOCALAPPDATA 'Rime\source\current' }
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot 'control-center\refs'))) { [void]$hosts.Add('https://www.nuget.org') }
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot 'node_modules'))) { [void]$hosts.Add('https://registry.npmjs.org') }
    if ($missing.Count) { [void]$hosts.Add('https://cdn.winget.microsoft.com') }
    if (-not $hosts.Count) { Set-Check 'network' 'pass' 'Not needed: everything is already downloaded' }
    else {
      [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
      $failed = @()
      foreach ($url in $hosts) {
        try {
          $request = [Net.WebRequest]::Create($url); $request.Method = 'HEAD'; $request.Timeout = 8000
          $response = $request.GetResponse(); $response.Close()
        } catch [Net.WebException] { if (-not $_.Exception.Response) { $failed += ([Uri]$url).Host } }
        catch { $failed += ([Uri]$url).Host }
      }
      if ($failed.Count) { Set-Check 'network' 'fail' "Can't reach $($failed -join ', '). Check your connection, proxy or firewall, then check again." }
      else { Set-Check 'network' 'pass' "Connected ($((@($hosts) | ForEach-Object { ([Uri]$_).Host }) -join ', '))" }
    }

    # Disk space on the profile drive (source, node_modules, apps, build output)
    try {
      $drive = New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($env:LOCALAPPDATA))
      $free = [Math]::Round($drive.AvailableFreeSpace / 1GB, 1)
      if ($free -lt 1) { Set-Check 'disk' 'fail' "$free GB free on $($drive.Name). Setup needs about 1.5 GB; free some space, then check again." }
      elseif ($free -lt 3) { Set-Check 'disk' 'warn' "$free GB free on $($drive.Name). Setup needs about 1.5 GB." }
      else { Set-Check 'disk' 'pass' "$free GB free on $($drive.Name)" }
    } catch { Set-Check 'disk' 'warn' 'Could not read free disk space.' }

    # Account: installing elevated puts Rime and GlazeWM in an elevated, possibly different, context.
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $admin = (New-Object Security.Principal.WindowsPrincipal $identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    if ($admin) { Set-Check 'account' 'warn' "Setup is running as administrator. Close it and run it as yourself so Rime installs for $env:USERNAME, not an elevated session." }
    else { Set-Check 'account' 'pass' "Installing for $env:USERNAME. Windows may ask for approval to install apps." }

    # Smart App Control can block helpers compiled on this PC.
    $sac = $null; try { $sac = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -Name VerifiedAndReputablePolicyState -ErrorAction Stop).VerifiedAndReputablePolicyState } catch {}
    switch ($sac) {
      1 { Set-Check 'smartapp' 'warn' 'On. It may block helpers that Rime builds on this PC. If a helper does not start, setup tells you how to rebuild it.' }
      2 { Set-Check 'smartapp' 'info' 'In evaluation mode. Windows may block unrecognized helpers later.' }
      default { Set-Check 'smartapp' 'pass' 'Not blocking locally built apps' }
    }

    # Rime itself
    $running = $null
    try { $running = [Threading.Mutex]::OpenExisting('Local\RimeInstall') } catch {}
    if ($running) { $running.Dispose(); Set-Check 'rime' 'fail' 'Another Rime installation is running. Wait for it to finish, then check again.' }
    elseif ($opt.ExistingInstall) { Set-Check 'rime' 'info' "Installed in $($opt.PackDir). Setup will update it and keep your settings, wallpapers and workspaces." }
    else { Set-Check 'rime' 'pass' "Not installed yet. It will be installed to $($opt.PackDir)" }

    # Optional integrations and startup, for the Options page
    $spicetify = Get-Command spicetify -ErrorAction SilentlyContinue
    $sync.Facts.spicetify = [bool]($spicetify -or (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'spicetify\spicetify.exe')))
    $sync.Facts.windowsSdk = [bool]((Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue | Select-Object -First 1) -or (Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Rime\tools\sdk-buildtools-*\makeappx.exe') -ErrorAction SilentlyContinue | Select-Object -First 1))
    $startup = $false
    try {
      $shell = New-Object -ComObject WScript.Shell
      foreach ($folder in @([Environment]::GetFolderPath('Startup'), [Environment]::GetFolderPath('CommonStartup'))) {
        foreach ($link in @(Get-ChildItem -LiteralPath $folder -Filter *.lnk -ErrorAction SilentlyContinue)) {
          if ([IO.Path]::GetFileName($shell.CreateShortcut($link.FullName).TargetPath) -ieq 'glazewm.exe') { $startup = $true }
        }
      }
    } catch {}
    foreach ($key in 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Run') {
      try { $values = Get-ItemProperty -LiteralPath $key -ErrorAction Stop; foreach ($p in $values.PSObject.Properties) { if ([string]$p.Value -match 'glazewm\.exe') { $startup = $true } } } catch {}
    }
    try { if (Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { @($_.Actions | Where-Object { [string]$_.Execute -match 'glazewm\.exe' }).Count }) { $startup = $true } } catch {}
    $sync.Facts.startupConfigured = $startup

    # Optional features already set up by an earlier install, so an update need not redo them.
    $extension = Join-Path $env:APPDATA 'spicetify\Extensions\rime-media-link.js'
    $spicetifyConfig = Join-Path $env:APPDATA 'spicetify\config-xpui.ini'
    $sync.Facts.spicetifyInstalled = [bool]((Test-Path -LiteralPath $extension) -and (Test-Path -LiteralPath $spicetifyConfig) -and (Select-String -LiteralPath $spicetifyConfig -Pattern '^\s*extensions\s*=.*\brime-media-link\.js\b' -Quiet))
    $sync.Facts.windhawkInstalled = [bool](@("$env:ProgramFiles\Windhawk\windhawk.exe", "${env:ProgramFiles(x86)}\Windhawk\windhawk.exe") | Where-Object { Test-Path -LiteralPath $_ })
    $btopFound = @(Get-Command btop4win.exe -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages') -Directory -Filter '*btop4win*' -ErrorAction SilentlyContinue) +
      @("$env:USERPROFILE\Apps\btop4win\btop4win.exe", "$env:LOCALAPPDATA\Programs\btop4win\btop4win.exe", "$env:USERPROFILE\scoop\apps\btop4win\current\btop4win.exe" | Where-Object { Test-Path -LiteralPath $_ })
    $sync.Facts.btopInstalled = [bool]$btopFound.Count
    $hasTool = { param($exe, $filter) [bool](@(Get-Command $exe -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages') -Directory -Filter $filter -ErrorAction SilentlyContinue)).Count }
    $sync.Facts.videoToolsInstalled = (& $hasTool 'yt-dlp.exe' 'yt-dlp.yt-dlp_*') -and (& $hasTool 'ffmpeg.exe' '*FFmpeg*')
    $sync.Facts.cursorApplied = [string](Get-ItemProperty -LiteralPath 'HKCU:\Control Panel\Cursors' -ErrorAction SilentlyContinue).'(default)' -eq 'Bibata Modern Classic'
    try { $sync.Facts.notificationsInstalled = [bool](Get-AppxPackage -Name 'NordRice.Notifications' -ErrorAction Stop | Select-Object -First 1) } catch { $sync.Facts.notificationsInstalled = $false }
    try {
      $bar = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3' -Name Settings -ErrorAction Stop).Settings
      $animations = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -Name TaskbarAnimations -ErrorAction SilentlyContinue).TaskbarAnimations
      $mask = (Get-ItemProperty 'HKCU:\Control Panel\Desktop' -Name UserPreferencesMask -ErrorAction SilentlyContinue).UserPreferencesMask
      $menuFade = [bool]($mask -and ($mask[0] -band 0x02))
      $sync.Facts.taskbarConfigured = [bool]($bar.Length -gt 12 -and $bar[12] -eq 3 -and ($bar[8] -band 1) -and $animations -eq 0 -and -not $menuFade)
    } catch { $sync.Facts.taskbarConfigured = $false }
  } catch {
    $sync.Facts.error = $_.Exception.Message
  } finally { $sync.ChecksDone = $true }
}

# --------------------------------------------------------------------------------------------
# Installation (runs in a background runspace; reports through $queue)
# --------------------------------------------------------------------------------------------
$InstallWorker = {
  param($sync, $queue, $opt)
  $ErrorActionPreference = 'Stop'
  $ProgressPreference = 'SilentlyContinue'
  function Emit([string]$type, $data) { $queue.Enqueue(@{ type = $type; data = $data }) }
  function Log([string]$text) { Emit 'log' $text; try { [IO.File]::AppendAllText($opt.LogPath, $text + "`r`n", [Text.Encoding]::UTF8) } catch {} }
  function Phase([string]$id, [string]$detail) { Emit 'phase' @{ id = $id; detail = $detail }; Log "--- $detail" }
  function Assert-NotCancelled { if ($sync.Cancel) { throw 'Setup was cancelled.' } }
  function Get-PhaseFor([string]$step) {
    if ($step -match '^Installing$|^Windows app packaging|^Windows taskbar|^Installing Windhawk|^Installing btop4win|^Installing video tools|^Bibata cursors|^GlazeWM config|^Skipping GlazeWM|^Session recovery|^Zebar startup|^Spicetify') { return 'configure' }
    if ($step -match '^Checking prerequisites|^Installing |^Creating the initial') { return 'prereq' }
    if ($step -match '^Build dependencies|^Bridge tokens|^Building') { return 'build' }
    if ($step -match '^Starting|^Done') { return 'start' }
    return $null
  }
  function Get-FriendlyStep([string]$step) {
    $names = @{ 'OpenJS.NodeJS.LTS' = 'Node.js LTS'; 'glzr-io.glazewm' = 'GlazeWM'; 'glzr-io.zebar' = 'Zebar' }
    if ($step -match '^Installing (\S+\.\S+)$') { $id = $Matches[1]; $name = if ($names.ContainsKey($id)) { $names[$id] } else { $id }; return "Installing $name. Approve the Windows prompt if one appears." }
    switch -regex ($step) {
      '^Checking prerequisites' { return 'Checking required apps' }
      '^Installing Windows Package Manager' { return 'Repairing Windows Package Manager' }
      '^Creating the initial' { return 'Creating the first GlazeWM config' }
      '^Build dependencies' { return 'Downloading build tools' }
      '^Bridge tokens' { return 'Preparing settings' }
      '^Building the bar' { return 'Building the bar (this is the longest step)' }
      '^Building the helpers' { return 'Building Control Center, Spotlight and helpers' }
      '^Installing$' { return 'Copying Rime into place' }
      '^GlazeWM config' { return 'Updating the GlazeWM config (backup first)' }
      '^Session recovery' { return 'Setting up recovery' }
      '^Zebar startup' { return 'Adding Rime to Zebar startup' }
      '^Spicetify update' { return 'Checking for a Spicetify update' }
      '^Spicetify' { return 'Installing the Spotify extension' }
      '^Windows app packaging' { return 'Downloading Microsoft''s app packaging tools' }
      '^Installing Windhawk' { return 'Installing Windhawk (Windows may ask for approval)' }
      '^Installing btop4win' { return 'Installing btop4win' }
      '^Installing video tools' { return 'Installing yt-dlp and ffmpeg' }
      '^Bibata cursors' { return 'Installing the Bibata cursors' }
      '^Windows taskbar' { return 'Setting up the Windows taskbar (Explorer may restart)' }
      '^Starting' { return 'Starting Rime' }
    }
    return $step
  }

  try {
    # ---- Source ------------------------------------------------------------------------------
    if ($opt.IsLocal) {
      Phase 'source' 'Using local source files'
      $source = $opt.SourceDir
      Log "Source: $source"
    } else {
      Phase 'source' 'Downloading Rime'
      $root = Join-Path $env:LOCALAPPDATA 'Rime\source'
      $current = Join-Path $root 'current'
      $marker = Join-Path $current '.rime-ref'
      New-Item -ItemType Directory -Force $root | Out-Null
      $sameRef = (Test-Path -LiteralPath $marker) -and ((Get-Content -LiteralPath $marker -Raw).Trim() -eq $opt.Ref) -and ($opt.Ref -ne 'main') -and (Test-Path -LiteralPath (Join-Path $current 'install.ps1'))
      if ($sameRef) { Log "Rime $($opt.Ref) is already downloaded" }
      else {
        $token = [Guid]::NewGuid().ToString('N').Substring(0, 8)
        $zip = Join-Path $root "download-$token.zip"
        $staging = Join-Path $root "staging-$token"
        try {
          [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
          $url = "https://codeload.github.com/$($opt.Repository)/zip/$($opt.Ref)"
          Log "Downloading $url"
          $request = [Net.HttpWebRequest]::Create($url); $request.UserAgent = 'RimeSetup'; $request.Timeout = 30000; $request.ReadWriteTimeout = 30000
          $response = $request.GetResponse()
          try {
            $total = $response.ContentLength
            $in = $response.GetResponseStream(); $out = [IO.File]::Create($zip)
            try {
              $buffer = New-Object byte[] 262144; $read = 0L; $lastReport = [DateTime]::MinValue
              while (($n = $in.Read($buffer, 0, $buffer.Length)) -gt 0) {
                Assert-NotCancelled
                $out.Write($buffer, 0, $n); $read += $n
                if (([DateTime]::UtcNow - $lastReport).TotalMilliseconds -gt 200) {
                  $lastReport = [DateTime]::UtcNow
                  $mb = [Math]::Round($read / 1MB, 1)
                  $fraction = if ($total -gt 0) { $read / $total } else { 1 - [Math]::Exp(-$read / 40MB) }
                  Emit 'progress' @{ fraction = [Math]::Min(0.9, $fraction * 0.9); detail = $(if ($total -gt 0) { "Downloading Rime: $mb of $([Math]::Round($total / 1MB, 1)) MB" } else { "Downloading Rime: $mb MB" }) }
                }
              }
            } finally { $out.Dispose(); $in.Dispose() }
          } finally { $response.Close() }
          Log "Downloaded $([Math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1)) MB"
          Emit 'progress' @{ fraction = 0.92; detail = 'Unpacking' }
          Expand-Archive -LiteralPath $zip -DestinationPath $staging -Force
          $top = Get-ChildItem -LiteralPath $staging -Directory | Select-Object -First 1
          if (-not $top -or -not (Test-Path -LiteralPath (Join-Path $top.FullName 'install.ps1'))) { throw "The download of $($opt.Ref) does not contain install.ps1." }
          # Update one stable folder in place: node_modules, build tools, unchanged helper builds and
          # local backups survive, so updates are faster and Smart App Control sees the same helpers.
          $lock = Join-Path $current 'package-lock.json'
          $lockBefore = if (Test-Path -LiteralPath $lock) { (Get-FileHash -LiteralPath $lock).Hash } else { '' }
          Emit 'progress' @{ fraction = 0.96; detail = 'Updating source files' }
          $robocopy = Join-Path $env:WINDIR 'System32\robocopy.exe'
          & $robocopy $top.FullName $current /MIR /XD node_modules naudio refs backups dist /XF *.exe *.dll .build-stamp *.generated.ts .rime-ref /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
          if ($LASTEXITCODE -ge 8) { throw "Could not update the source folder $current (robocopy exit $LASTEXITCODE)." }
          $lockAfter = if (Test-Path -LiteralPath $lock) { (Get-FileHash -LiteralPath $lock).Hash } else { '' }
          if ($lockBefore -and $lockBefore -ne $lockAfter -and (Test-Path -LiteralPath (Join-Path $current 'node_modules'))) {
            Log 'Bar dependencies changed; they will be reinstalled'
            Remove-Item -LiteralPath (Join-Path $current 'node_modules') -Recurse -Force
          }
          [IO.File]::WriteAllText($marker, $opt.Ref)
        } finally {
          Remove-Item -LiteralPath $zip -Force -ErrorAction SilentlyContinue
          Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
        }
      }
      $source = $current
    }
    Assert-NotCancelled

    # ---- install.ps1 -------------------------------------------------------------------------
    Phase 'prereq' 'Checking required apps'
    $script = if ($opt.InstallScript) { $opt.InstallScript } else { Join-Path $source 'install.ps1' }
    if (-not (Test-Path -LiteralPath $script)) { throw "install.ps1 was not found in $source." }
    $quote = { param($text) "'" + ([string]$text).Replace("'", "''") + "'" }
    $invoke = "& $(& $quote $script) -CleanDefaults -PackDir $(& $quote $opt.PackDir)"
    if ($opt.BackupDir) { $invoke += " -BackupDir $(& $quote $opt.BackupDir)" }
    if ($opt.Spicetify) { $invoke += ' -Spicetify' }
    if ($opt.Notifications) { $invoke += ' -Notifications' }
    if ($opt.NoRestart) { $invoke += ' -NoRestart' }
    if ($opt.Taskbar) { $invoke += ' -ConfigureTaskbar' }
    if ($opt.ResetSettings) { $invoke += ' -ResetSettings' }
    if ($opt.Windhawk) { $invoke += ' -Windhawk' }
    if ($opt.Btop) { $invoke += ' -Btop' }
    if ($opt.Cursor) { $invoke += ' -Cursor' }
    if ($opt.VideoTools) { $invoke += ' -VideoTools' }
    $wrapper = "[Console]::OutputEncoding = New-Object Text.UTF8Encoding `$false; `$global:ProgressPreference = 'SilentlyContinue'; try { $invoke; exit 0 } catch { Write-Host ('##RIME-ERROR## ' + `$_.Exception.Message); exit 1 }"
    Log "Running: $invoke"
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $opt.PowerShell
    # A -File script (not -EncodedCommand) so errors reach stderr as plain text, not CLIXML.
    $runner = Join-Path (Split-Path (Split-Path $opt.LogPath)) 'run-install.ps1'
    [IO.File]::WriteAllText($runner, $wrapper, (New-Object Text.UTF8Encoding $true))
    $info.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$runner`""
    $info.WorkingDirectory = $source
    $info.UseShellExecute = $false; $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true; $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = [Text.Encoding]::UTF8; $info.StandardErrorEncoding = [Text.Encoding]::UTF8
    $process = [Diagnostics.Process]::Start($info)
    $sync.ProcessId = $process.Id
    $errors = $process.StandardError.ReadToEndAsync()
    $lastError = $null; $phase = 'prereq'; $warnings = New-Object System.Collections.ArrayList
    while ($null -ne ($raw = $process.StandardOutput.ReadLine())) {
      $line = ($raw -replace '\x1b\[[0-9;?]*[A-Za-z]', '')
      if ($line.Contains("`r")) { $line = ($line.Split("`r") | Where-Object { $_.Trim() } | Select-Object -Last 1) }
      $line = ([string]$line).TrimEnd()
      # Drop spinner and progress-bar redraws (winget, npm); keep everything else.
      if (-not $line.Trim() -or $line -match '^[\s\-\\|/\u2580-\u259F\u25A0-\u25FF.%0-9KMGBi]*$' -or $line -match '^\s*\S*\s+\d{1,3}\s?%\s*$' -or $line -match '^\s*\S*\s*[\d.]+\s*[KMG]?B\s*/\s*[\d.]+\s*[KMG]?B\s*$') { continue }
      if ($line.StartsWith('##RIME-ERROR## ')) { $lastError = $line.Substring(15); Log "ERROR: $lastError"; continue }
      if ($line -match '^==> (.+)$') {
        $step = $Matches[1].Trim()
        $next = Get-PhaseFor $step
        if ($next) { $phase = $next }
        Emit 'phase' @{ id = $phase; detail = (Get-FriendlyStep $step) }
      } elseif ($line -match '^\s+! (.+)$') { [void]$warnings.Add($Matches[1]); Emit 'tick' $null }
      else { Emit 'tick' $null }
      Log $line
    }
    $process.WaitForExit()
    $stderr = $errors.Result
    if ($stderr -and $stderr.Trim()) { foreach ($l in ($stderr -split "\r?\n" | Where-Object { $_.Trim() })) { Log "stderr: $l" } }
    $code = $process.ExitCode; $process.Dispose(); $sync.ProcessId = 0
    Assert-NotCancelled
    if ($code -ne 0) { if ($lastError) { throw $lastError } else { throw "The installer stopped unexpectedly (exit code $code)." } }

    # ---- Finish up ---------------------------------------------------------------------------
    if ($opt.StartAtSignIn) {
      $glaze = @("$env:ProgramFiles\glzr.io\GlazeWM\glazewm.exe", "$env:LOCALAPPDATA\Programs\glzr.io\GlazeWM\glazewm.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
      if ($glaze) {
        $link = Join-Path ([Environment]::GetFolderPath('Startup')) 'GlazeWM.lnk'
        $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
        $shortcut.TargetPath = $glaze; $shortcut.WorkingDirectory = Split-Path $glaze; $shortcut.Description = 'Starts GlazeWM, which starts Rime'
        $shortcut.Save()
        Log "Added GlazeWM to startup apps: $link"
      } else { [void]$warnings.Add('GlazeWM was not found, so it was not added to your startup apps.') }
    }
    try {
      # "Rime Setup" in the Start menu downloads the newest release, so installing and updating
      # always start in the same place.
      $launcher = Join-Path (Split-Path $opt.LogPath | Split-Path | Split-Path) 'Rime-Setup.cmd'
      Copy-Item -LiteralPath (Join-Path $source 'Rime-Setup.cmd') -Destination $launcher -Force
      $menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Rime Setup.lnk'
      $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($menu)
      $shortcut.TargetPath = $launcher; $shortcut.WorkingDirectory = Split-Path $launcher; $shortcut.WindowStyle = 7
      $shortcut.Description = 'Install or update Rime'
      $icon = Join-Path $opt.PackDir 'RimeControlCenter.exe'; if (Test-Path -LiteralPath $icon) { $shortcut.IconLocation = "$icon,0" }
      $shortcut.Save()
      Log "Start menu: $menu -> $launcher"
    } catch { Log "Could not add Rime Setup to the Start menu: $($_.Exception.Message)" }
    try {
      $record = [ordered]@{ version = $opt.VersionLabel; ref = $opt.Ref; repository = $opt.Repository; source = $(if ($opt.IsLocal) { $opt.SourceDir } else { 'github' }); installedAt = (Get-Date).ToString('o') }
      [IO.File]::WriteAllText((Join-Path $opt.PackDir 'install-info.json'), (ConvertTo-Json $record), (New-Object Text.UTF8Encoding $false))
    } catch { Log "Could not record the installed version: $($_.Exception.Message)" }
    Emit 'done' @{ warnings = @($warnings) }
  } catch {
    $message = $_.Exception.Message
    Log "FAILED: $message"
    Emit 'failed' @{ message = $message }
  }
}

function New-InstallOptions([bool]$startAtSignIn, [bool]$spicetifyOn, [bool]$notificationsOn, [bool]$noRestartOn, [bool]$taskbarOn, [bool]$resetOn, [bool]$windhawkOn, [bool]$btopOn, [bool]$cursorOn, [bool]$videoToolsOn) {
  return @{
    IsLocal = $isLocal; SourceDir = $SourceDir; Repository = $Repository; Ref = $Ref; VersionLabel = $VersionLabel
    PackDir = $PackDir; LogPath = $logPath; PowerShell = $powershellExe; InstallScript = $InstallScript
    BackupDir = $(if ($isLocal) { $null } else { Join-Path $rimeData 'backups' })
    StartAtSignIn = $startAtSignIn; Spicetify = $spicetifyOn; Notifications = $notificationsOn; NoRestart = $noRestartOn; Taskbar = $taskbarOn; ResetSettings = $resetOn; Windhawk = $windhawkOn; Btop = $btopOn; Cursor = $cursorOn; VideoTools = $videoToolsOn
  }
}

# --------------------------------------------------------------------------------------------
# Console mode
# --------------------------------------------------------------------------------------------
function Invoke-ConsoleSetup {
  Write-Host "`nRime Setup  ($VersionLabel)" -ForegroundColor Cyan
  Write-Host 'Checking this PC...' -ForegroundColor Cyan
  $checks = Start-Worker $CheckWorker @($sync, @{ IsLocal = $isLocal; SourceDir = $SourceDir; PackDir = $PackDir; ExistingInstall = $existingInstall })
  while (-not $sync.ChecksDone) { Start-Sleep -Milliseconds 100 }
  $checks.Shell.Dispose(); $checks.Runspace.Dispose()
  $blocked = $false
  foreach ($check in $checkOrder) {
    $result = $sync.Checks[$check.id]; if (-not $result) { continue }
    $mark, $color = switch ($result.status) { 'pass' { 'ok  ', 'Green' } 'install' { 'add ', 'Cyan' } 'info' { 'info', 'Gray' } 'warn' { 'warn', 'Yellow' } default { 'FAIL', 'Red' } }
    if ($result.status -eq 'fail') { $blocked = $true }
    Write-Host ("  [{0}] {1}: {2}" -f $mark, $check.title, $result.detail) -ForegroundColor $color
  }
  if ($blocked) { throw 'Fix the items marked FAIL, then run setup again.' }
  $worker = Start-Worker $InstallWorker @($sync, $queue, (New-InstallOptions $false $Spicetify.IsPresent $Notifications.IsPresent $NoRestart.IsPresent $ConfigureTaskbar.IsPresent $ResetSettings.IsPresent $Windhawk.IsPresent $Btop.IsPresent $Cursor.IsPresent $VideoTools.IsPresent))
  $outcome = $null
  while (-not $outcome) {
    $item = $null
    while ($queue.TryDequeue([ref]$item)) {
      switch ($item.type) {
        'phase' { if ($item.data.detail -and $item.data.detail -ne $lastPhase) { Write-Host "==> $($item.data.detail)" -ForegroundColor Cyan }; $lastPhase = $item.data.detail }
        'log' { if (-not $item.data.StartsWith('---') -and -not $item.data.StartsWith('==>')) { Write-Host "    $($item.data)" -ForegroundColor DarkGray } }
        'done' { $outcome = $item }
        'failed' { $outcome = $item }
      }
    }
    if (-not $outcome) { Start-Sleep -Milliseconds 100 }
  }
  $worker.Shell.Dispose(); $worker.Runspace.Dispose()
  if ($outcome.type -eq 'failed') { throw "$($outcome.data.message)  (log: $logPath)" }
  foreach ($warning in $outcome.data.warnings) { Write-Host "  ! $warning" -ForegroundColor Yellow }
  Write-Host "`nRime is installed. Hover the bar's clock to open Control Center.  (log: $logPath)" -ForegroundColor Green
}

if ($Console) { Invoke-ConsoleSetup; return }

# --------------------------------------------------------------------------------------------
# Window
# --------------------------------------------------------------------------------------------
try {
  Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml
} catch {
  Write-Warning "The setup window is unavailable ($($_.Exception.Message)). Continuing in this console."
  Invoke-ConsoleSetup; return
}

$heroPath = @((Join-Path $AssetDir 'hero.jpg'), $(if ($SourceDir) { Join-Path $SourceDir 'setup\hero.jpg' })) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
$soraPath = @((Join-Path $AssetDir 'Sora-Regular.ttf'), $(if ($SourceDir) { Join-Path $SourceDir 'control-center\Fonts\Sora-Regular.ttf' })) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
$displayFont = if ($soraPath) { 'file:///' + (Split-Path $soraPath).Replace('\', '/') + '/#Sora, Segoe UI Variable Display, Segoe UI' } else { 'Segoe UI Variable Display, Segoe UI' }

$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Rime Setup" Width="980" Height="660" MinWidth="820" MinHeight="580" WindowStartupLocation="CenterScreen"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent" ResizeMode="CanMinimize"
        FontFamily="Segoe UI Variable Text, Segoe UI" FontSize="13.5" Foreground="#F3EEF5" UseLayoutRounding="True" TextOptions.TextFormattingMode="Display">
 <Window.Resources>
  <SolidColorBrush x:Key="Text" Color="#F3EEF5"/>
  <SolidColorBrush x:Key="Muted" Color="#A79FB2"/>
  <SolidColorBrush x:Key="Faint" Color="#6F6879"/>
  <SolidColorBrush x:Key="Surface" Color="#0EFFFFFF"/>
  <SolidColorBrush x:Key="SurfaceHover" Color="#18FFFFFF"/>
  <SolidColorBrush x:Key="Line" Color="#1CFFFFFF"/>
  <SolidColorBrush x:Key="Accent" Color="#F28CA0"/>
  <SolidColorBrush x:Key="AccentSoft" Color="#33F28CA0"/>
  <SolidColorBrush x:Key="Good" Color="#86D9AE"/>
  <SolidColorBrush x:Key="GoodSoft" Color="#2486D9AE"/>
  <SolidColorBrush x:Key="Warn" Color="#F3C677"/>
  <SolidColorBrush x:Key="WarnSoft" Color="#26F3C677"/>
  <SolidColorBrush x:Key="Bad" Color="#F38383"/>
  <SolidColorBrush x:Key="BadSoft" Color="#2AF38383"/>
  <SolidColorBrush x:Key="Info" Color="#9DB8F5"/>
  <SolidColorBrush x:Key="InfoSoft" Color="#249DB8F5"/>
  <LinearGradientBrush x:Key="AccentFill" StartPoint="0,0" EndPoint="1,0"><GradientStop Color="#F6A6B4" Offset="0"/><GradientStop Color="#E07996" Offset="1"/></LinearGradientBrush>
  <FontFamily x:Key="Display">__DISPLAYFONT__</FontFamily>
  <FontFamily x:Key="Icons">Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>

  <Style x:Key="FocusRing"><Setter Property="Control.Template"><Setter.Value><ControlTemplate><Border CornerRadius="9" BorderThickness="2" BorderBrush="#CCFFFFFF" Margin="-3"/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key="Primary" TargetType="Button">
   <Setter Property="Foreground" Value="#2A0F18"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="Padding" Value="22,9"/><Setter Property="MinWidth" Value="112"/><Setter Property="Cursor" Value="Hand"/>
   <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="Face" CornerRadius="8" Background="{StaticResource AccentFill}"><ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Face" Property="Opacity" Value="0.9"/></Trigger>
     <Trigger Property="IsPressed" Value="True"><Setter TargetName="Face" Property="Opacity" Value="0.78"/></Trigger>
     <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Face" Property="Opacity" Value="0.35"/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Secondary" TargetType="Button">
   <Setter Property="Foreground" Value="{StaticResource Text}"/><Setter Property="Padding" Value="18,9"/><Setter Property="MinWidth" Value="96"/><Setter Property="Cursor" Value="Hand"/>
   <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="Face" CornerRadius="8" Background="{StaticResource Surface}" BorderBrush="{StaticResource Line}" BorderThickness="1"><ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers>
     <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Face" Property="Background" Value="{StaticResource SurfaceHover}"/></Trigger>
     <Trigger Property="IsPressed" Value="True"><Setter TargetName="Face" Property="Background" Value="#0AFFFFFF"/></Trigger>
     <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Link" TargetType="Button">
   <Setter Property="Foreground" Value="{StaticResource Accent}"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Padding" Value="8,4"/>
   <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="Face" CornerRadius="6" Background="Transparent"><ContentPresenter Margin="{TemplateBinding Padding}" VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Face" Property="Background" Value="{StaticResource AccentSoft}"/></Trigger></ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Chrome" TargetType="Button">
   <Setter Property="Width" Value="46"/><Setter Property="Height" Value="34"/><Setter Property="Foreground" Value="{StaticResource Muted}"/><Setter Property="FontFamily" Value="{StaticResource Icons}"/><Setter Property="FontSize" Value="10"/><Setter Property="Focusable" Value="False"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="Face" Background="Transparent"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Face" Property="Background" Value="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}"/><Setter Property="Foreground" Value="White"/></Trigger></ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Switch" TargetType="CheckBox">
   <Setter Property="Cursor" Value="Hand"/><Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
    <Border x:Name="Track" Width="40" Height="22" CornerRadius="11" Background="#14FFFFFF" BorderBrush="#4DFFFFFF" BorderThickness="1">
     <Ellipse x:Name="Knob" Width="12" Height="12" Fill="#C8C0D0" HorizontalAlignment="Left" Margin="4,0,0,0"/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property="IsChecked" Value="True"><Setter TargetName="Track" Property="Background" Value="{StaticResource AccentFill}"/><Setter TargetName="Track" Property="BorderBrush" Value="Transparent"/><Setter TargetName="Knob" Property="Fill" Value="#2A0F18"/><Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="Knob" Property="Margin" Value="0,0,4,0"/><Setter TargetName="Knob" Property="Width" Value="14"/><Setter TargetName="Knob" Property="Height" Value="14"/></Trigger>
     <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Track" Property="BorderBrush" Value="#80FFFFFF"/></Trigger>
     <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.35"/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType="ProgressBar">
   <Setter Property="Height" Value="6"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ProgressBar">
    <Grid><Border x:Name="PART_Track" CornerRadius="3" Background="#1AFFFFFF"/><Border x:Name="PART_Indicator" CornerRadius="3" HorizontalAlignment="Left" Background="{StaticResource AccentFill}"/></Grid>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType="ScrollBar">
   <Setter Property="Width" Value="8"/><Setter Property="MinWidth" Value="8"/>
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
    <Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="4" Background="#33FFFFFF" Margin="1,0"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
   </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Card" TargetType="Border"><Setter Property="Background" Value="{StaticResource Surface}"/><Setter Property="BorderBrush" Value="{StaticResource Line}"/><Setter Property="BorderThickness" Value="1"/><Setter Property="CornerRadius" Value="12"/><Setter Property="Padding" Value="18,14"/></Style>
  <Style x:Key="PageTitle" TargetType="TextBlock"><Setter Property="FontFamily" Value="{StaticResource Display}"/><Setter Property="FontSize" Value="27"/><Setter Property="Foreground" Value="{StaticResource Text}"/><Setter Property="TextWrapping" Value="Wrap"/></Style>
  <Style x:Key="Lead" TargetType="TextBlock"><Setter Property="FontSize" Value="14.5"/><Setter Property="Foreground" Value="{StaticResource Muted}"/><Setter Property="TextWrapping" Value="Wrap"/><Setter Property="Margin" Value="0,8,0,0"/><Setter Property="LineHeight" Value="21"/></Style>
  <Style x:Key="Eyebrow" TargetType="TextBlock"><Setter Property="FontSize" Value="11"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="Foreground" Value="{StaticResource Faint}"/><Setter Property="Margin" Value="0,0,0,10"/></Style>
 </Window.Resources>

 <Border x:Name="Frame" Margin="14" CornerRadius="16" Background="#F2131016" BorderBrush="#26FFFFFF" BorderThickness="1">
  <Border.Effect><DropShadowEffect BlurRadius="24" ShadowDepth="4" Opacity="0.55" Color="Black"/></Border.Effect>
  <Grid>
   <Grid.ColumnDefinitions><ColumnDefinition Width="300"/><ColumnDefinition/></Grid.ColumnDefinitions>

   <!-- Left rail: the desktop you are installing, and where you are in setup -->
   <Border x:Name="Rail" CornerRadius="15,0,0,15" ClipToBounds="True" Background="Transparent">
    <Grid>
     <Border CornerRadius="15,0,0,15"><Border.Background><ImageBrush x:Name="Hero" Stretch="UniformToFill" AlignmentX="Center" Opacity="0.95" Viewbox="0,0.05,1,0.95"/></Border.Background></Border>
     <Border CornerRadius="15,0,0,15"><Border.Background><LinearGradientBrush StartPoint="0,0" EndPoint="0,1"><GradientStop Color="#55130F17" Offset="0"/><GradientStop Color="#A6130F17" Offset="0.38"/><GradientStop Color="#F7130F17" Offset="0.72"/></LinearGradientBrush></Border.Background></Border>
     <Border CornerRadius="15,0,0,15" BorderBrush="#14FFFFFF" BorderThickness="0,0,1,0"/>
     <DockPanel Margin="28,26,24,26">
      <StackPanel DockPanel.Dock="Top">
       <StackPanel Orientation="Horizontal">
        <TextBlock Text="Rime" FontFamily="{StaticResource Display}" FontSize="30" Foreground="White"/>
        <Border Margin="10,0,0,0" VerticalAlignment="Center" CornerRadius="6" Padding="7,2" Background="#33FFFFFF"><TextBlock Text="BETA" FontSize="10" FontWeight="Bold" Foreground="White"/></Border>
       </StackPanel>
       <TextBlock Text="A wallpaper-driven Windows rice" Foreground="#D9FFFFFF" Margin="0,2,0,0"/>
      </StackPanel>
      <StackPanel DockPanel.Dock="Bottom">
       <TextBlock x:Name="VersionText" Foreground="{StaticResource Muted}" FontSize="12" TextWrapping="Wrap"/>
      </StackPanel>
      <StackPanel x:Name="StepList" VerticalAlignment="Bottom" Margin="0,0,0,26"/>
     </DockPanel>
    </Grid>
   </Border>

   <!-- Right side: title bar, page, buttons -->
   <Grid Grid.Column="1">
    <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
    <Grid x:Name="TitleBar" Background="Transparent">
     <StackPanel Orientation="Horizontal" HorizontalAlignment="Right">
      <Button x:Name="MinButton" Style="{StaticResource Chrome}" Content="&#xE921;" Tag="#1FFFFFFF" ToolTip="Minimize"/>
      <Button x:Name="CloseButton" Style="{StaticResource Chrome}" Content="&#xE8BB;" Tag="#E81123" ToolTip="Close"/>
     </StackPanel>
    </Grid>

    <Grid Grid.Row="1" Margin="44,6,44,0">
     <!-- Welcome -->
     <ScrollViewer x:Name="PageWelcome" VerticalScrollBarVisibility="Auto">
      <StackPanel>
       <TextBlock x:Name="WelcomeEyebrow" Style="{StaticResource Eyebrow}" Text="WELCOME"/>
       <TextBlock x:Name="WelcomeTitle" Style="{StaticResource PageTitle}" Text="Set up Rime on this PC"/>
       <TextBlock x:Name="WelcomeLead" Style="{StaticResource Lead}" Text="Rime turns GlazeWM and Zebar into a frosted, wallpaper-matched desktop with Control Center, Spotlight search and workspace tools. Setup takes about 5 to 10 minutes."/>
       <Border Style="{StaticResource Card}" Margin="0,22,0,0">
        <StackPanel x:Name="PlanList"/>
       </Border>
       <Border Margin="0,14,0,0" CornerRadius="12" Padding="16,12" Background="{StaticResource WarnSoft}" BorderBrush="#40F3C677" BorderThickness="1">
        <DockPanel>
         <TextBlock DockPanel.Dock="Left" FontFamily="{StaticResource Icons}" Text="&#xE7BA;" Foreground="{StaticResource Warn}" FontSize="16" Margin="0,1,12,0"/>
         <TextBlock TextWrapping="Wrap" Foreground="#E8DDC6" LineHeight="20"><Run FontWeight="SemiBold" Foreground="{StaticResource Warn}">Rime is in beta.</Run> It changes how your desktop starts and looks. Try it in a virtual machine first, or make sure you are comfortable undoing it. Your current GlazeWM and Zebar settings are backed up before anything changes.</TextBlock>
        </DockPanel>
       </Border>
      </StackPanel>
     </ScrollViewer>

     <!-- System check -->
     <DockPanel x:Name="PageCheck" Visibility="Collapsed">
      <StackPanel DockPanel.Dock="Top">
       <TextBlock Style="{StaticResource Eyebrow}" Text="STEP 1 OF 3"/>
       <TextBlock Style="{StaticResource PageTitle}" Text="Checking your PC"/>
       <TextBlock x:Name="CheckLead" Style="{StaticResource Lead}" Text="Nothing is changed yet. Setup is making sure Rime can install."/>
      </StackPanel>
      <ScrollViewer Margin="0,18,0,0" VerticalScrollBarVisibility="Auto">
       <Border Style="{StaticResource Card}" Padding="6,6"><StackPanel x:Name="CheckList"/></Border>
      </ScrollViewer>
     </DockPanel>

     <!-- Options -->
     <ScrollViewer x:Name="PageOptions" Visibility="Collapsed" VerticalScrollBarVisibility="Auto">
      <StackPanel>
       <TextBlock Style="{StaticResource Eyebrow}" Text="STEP 2 OF 3"/>
       <TextBlock Style="{StaticResource PageTitle}" Text="Choose your options"/>
       <TextBlock Style="{StaticResource Lead}" Text="You can change everything later in Control Center."/>
       <StackPanel x:Name="UpdateSection" Visibility="Collapsed">
        <TextBlock Style="{StaticResource Eyebrow}" Text="YOUR SETTINGS" Margin="0,22,0,8"/>
        <Border Style="{StaticResource Card}" Padding="0"><StackPanel x:Name="UpdateOptions"/></Border>
       </StackPanel>
       <TextBlock Style="{StaticResource Eyebrow}" Text="STARTUP" Margin="0,22,0,8"/>
       <Border Style="{StaticResource Card}" Padding="0"><StackPanel x:Name="StartupOptions"/></Border>
       <TextBlock Style="{StaticResource Eyebrow}" Text="OPTIONAL INTEGRATIONS" Margin="0,20,0,8"/>
       <Border Style="{StaticResource Card}" Padding="0"><StackPanel x:Name="IntegrationOptions"/></Border>
       <TextBlock Style="{StaticResource Eyebrow}" Text="WHAT SETUP WILL CHANGE" Margin="0,20,0,8"/>
       <Border Style="{StaticResource Card}"><StackPanel x:Name="ChangeList"/></Border>
      </StackPanel>
     </ScrollViewer>

     <!-- Installing -->
     <DockPanel x:Name="PageInstall" Visibility="Collapsed">
      <StackPanel DockPanel.Dock="Top">
       <TextBlock Style="{StaticResource Eyebrow}" Text="STEP 3 OF 3"/>
       <TextBlock x:Name="InstallTitle" Style="{StaticResource PageTitle}" Text="Installing Rime"/>
       <TextBlock x:Name="InstallLead" Style="{StaticResource Lead}" Text="You can keep using your PC. If Windows asks for permission to install an app, approve it; prompts may appear in the taskbar."/>
       <Grid Margin="0,22,0,0">
        <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
        <TextBlock x:Name="InstallStatus" Text="Starting" Foreground="{StaticResource Text}" TextTrimming="CharacterEllipsis"/>
        <TextBlock x:Name="InstallPercent" Grid.Column="1" Text="0%" Foreground="{StaticResource Muted}" Margin="12,0,0,0"/>
       </Grid>
       <ProgressBar x:Name="InstallProgress" Margin="0,10,0,0" Minimum="0" Maximum="100"/>
       <Border x:Name="PhaseCard" Style="{StaticResource Card}" Margin="0,20,0,0" Padding="16,10"><StackPanel x:Name="PhaseList"/></Border>
       <Button x:Name="DetailsButton" Style="{StaticResource Link}" HorizontalAlignment="Left" Margin="-8,12,0,0">
        <StackPanel Orientation="Horizontal"><TextBlock x:Name="DetailsChevron" FontFamily="{StaticResource Icons}" Text="&#xE76C;" FontSize="10" VerticalAlignment="Center" Margin="0,1,8,0"/><TextBlock x:Name="DetailsLabel" Text="Show details"/></StackPanel>
       </Button>
      </StackPanel>
      <Border x:Name="DetailsPanel" Visibility="Collapsed" Margin="0,6,0,0" CornerRadius="10" Background="#40000000" BorderBrush="{StaticResource Line}" BorderThickness="1">
       <TextBox x:Name="LogBox" IsReadOnly="True" Background="Transparent" BorderThickness="0" Foreground="#B9B1C4" FontFamily="Cascadia Mono, Consolas" FontSize="11.5" Padding="10,8" TextWrapping="Wrap" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" SelectionBrush="#66F28CA0"/>
      </Border>
     </DockPanel>

     <!-- Finished -->
     <ScrollViewer x:Name="PageDone" Visibility="Collapsed" VerticalScrollBarVisibility="Auto">
      <StackPanel>
       <Border x:Name="DoneBadge" Width="52" Height="52" CornerRadius="26" HorizontalAlignment="Left" Background="{StaticResource GoodSoft}">
        <TextBlock x:Name="DoneGlyph" FontFamily="{StaticResource Icons}" Text="&#xE73E;" FontSize="22" Foreground="{StaticResource Good}" HorizontalAlignment="Center" VerticalAlignment="Center"/>
       </Border>
       <TextBlock x:Name="DoneTitle" Style="{StaticResource PageTitle}" Margin="0,18,0,0" Text="Rime is ready"/>
       <TextBlock x:Name="DoneLead" Style="{StaticResource Lead}"/>
       <StackPanel x:Name="DoneNotes" Margin="0,16,0,0"/>
       <StackPanel x:Name="SuccessPanel">
        <TextBlock Style="{StaticResource Eyebrow}" Text="GET STARTED" Margin="0,20,0,10"/>
        <UniformGrid x:Name="TipGrid" Columns="2"/>
        <StackPanel x:Name="ModsPanel" Visibility="Collapsed">
         <DockPanel Margin="0,12,0,4">
          <Button x:Name="OpenWindhawkButton" DockPanel.Dock="Right" Style="{StaticResource Link}" Content="Open Windhawk" VerticalAlignment="Center"/>
          <TextBlock Style="{StaticResource Eyebrow}" Text="RECOMMENDED WINDHAWK MODS" VerticalAlignment="Center"/>
         </DockPanel>
         <TextBlock TextWrapping="Wrap" Foreground="{StaticResource Muted}" Margin="0,0,0,10" Text="Mods that suit Rime. In Windhawk, open Explore, search for a mod's name and choose Install, then set it up as described here."/>
         <Border Style="{StaticResource Card}" Padding="0"><StackPanel x:Name="ModList"/></Border>
        </StackPanel>
       </StackPanel>
       <StackPanel x:Name="FailurePanel" Visibility="Collapsed" Margin="0,18,0,0">
        <Border CornerRadius="12" Padding="16,12" Background="{StaticResource BadSoft}" BorderBrush="#40F38383" BorderThickness="1">
         <StackPanel>
          <TextBlock Text="What went wrong" FontWeight="SemiBold" Foreground="{StaticResource Bad}"/>
          <TextBox x:Name="ErrorText" Margin="0,6,0,0" IsReadOnly="True" Background="Transparent" BorderThickness="0" Foreground="#F1DADA" TextWrapping="Wrap" Padding="0"/>
         </StackPanel>
        </Border>
        <TextBlock Style="{StaticResource Lead}" Margin="0,14,0,0" Text="Setup is safe to run again: it keeps your settings and skips work that is already done. Fix the problem above if you can, then choose Try again. If it keeps failing, copy the details into a GitHub issue."/>
        <StackPanel Orientation="Horizontal" Margin="-8,10,0,0">
         <Button x:Name="CopyButton" Style="{StaticResource Link}" Content="Copy details"/>
         <Button x:Name="LogButton" Style="{StaticResource Link}" Content="Open log file" Margin="6,0,0,0"/>
         <Button x:Name="IssueButton" Style="{StaticResource Link}" Content="Report a problem" Margin="6,0,0,0"/>
        </StackPanel>
       </StackPanel>
      </StackPanel>
     </ScrollViewer>
    </Grid>

    <!-- Footer -->
    <Border Grid.Row="2" Margin="0,18,0,0" Padding="44,16,28,22" BorderBrush="{StaticResource Line}" BorderThickness="0,1,0,0">
     <DockPanel>
      <Button x:Name="FooterLink" DockPanel.Dock="Left" Style="{StaticResource Link}" Margin="-8,0,0,0" VerticalAlignment="Center"/>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Right">
       <Button x:Name="BackButton" Style="{StaticResource Secondary}" Content="Back" Margin="0,0,10,0"/>
       <Button x:Name="NextButton" Style="{StaticResource Primary}" Content="Get started" IsDefault="True"/>
       <Button x:Name="CancelButton" Style="{StaticResource Secondary}" Content="Cancel" Margin="10,0,0,0"/>
      </StackPanel>
     </DockPanel>
    </Border>
   </Grid>

   <!-- Confirmation overlay -->
   <Border x:Name="Overlay" Grid.ColumnSpan="2" CornerRadius="15" Background="#B30B090D" Visibility="Collapsed">
    <Border Width="420" CornerRadius="14" Padding="26,22" Background="#FF1E1A23" BorderBrush="#2EFFFFFF" BorderThickness="1" VerticalAlignment="Center" HorizontalAlignment="Center">
     <StackPanel>
      <TextBlock x:Name="ConfirmTitle" FontFamily="{StaticResource Display}" FontSize="19" TextWrapping="Wrap"/>
      <TextBlock x:Name="ConfirmText" Style="{StaticResource Lead}"/>
      <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,22,0,0">
       <Button x:Name="ConfirmNo" Style="{StaticResource Secondary}" Margin="0,0,10,0"/>
       <Button x:Name="ConfirmYes" Style="{StaticResource Primary}"/>
      </StackPanel>
     </StackPanel>
    </Border>
   </Border>
  </Grid>
 </Border>
</Window>
'@

$window = [Windows.Markup.XamlReader]::Parse($xaml.Replace('__DISPLAYFONT__', [Security.SecurityElement]::Escape($displayFont)))
$ui = @{}
foreach ($name in 'UpdateSection', 'UpdateOptions', 'Hero', 'VersionText', 'StepList', 'TitleBar', 'MinButton', 'CloseButton', 'PageWelcome', 'WelcomeEyebrow', 'WelcomeTitle', 'WelcomeLead', 'PlanList',
  'PageCheck', 'CheckLead', 'CheckList', 'PageOptions', 'StartupOptions', 'IntegrationOptions', 'ChangeList', 'PageInstall', 'InstallTitle', 'InstallLead', 'InstallStatus',
  'InstallPercent', 'InstallProgress', 'PhaseCard', 'PhaseList', 'DetailsButton', 'DetailsChevron', 'DetailsLabel', 'DetailsPanel', 'LogBox', 'PageDone', 'DoneBadge', 'DoneGlyph', 'ModsPanel', 'ModList', 'OpenWindhawkButton',
  'DoneTitle', 'DoneLead', 'DoneNotes', 'SuccessPanel', 'TipGrid', 'FailurePanel', 'ErrorText', 'CopyButton', 'LogButton', 'IssueButton', 'FooterLink', 'BackButton',
  'NextButton', 'CancelButton', 'Overlay', 'ConfirmTitle', 'ConfirmText', 'ConfirmNo', 'ConfirmYes') {
  $ui[$name] = $window.FindName($name)
}

if ($heroPath) {
  try {
    $bitmap = New-Object Windows.Media.Imaging.BitmapImage
    $bitmap.BeginInit(); $bitmap.CacheOption = 'OnLoad'; $bitmap.UriSource = New-Object Uri $heroPath; $bitmap.DecodePixelWidth = 900; $bitmap.EndInit(); $bitmap.Freeze()
    $ui.Hero.ImageSource = $bitmap
  } catch {}
}

# Small XAML fragments for rows built at run time. The wrapper keeps x:Name lookups working.
function New-Fragment([string]$body) {
  return [Windows.Markup.XamlReader]::Parse("<Border xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>$body</Border>")
}
function X([string]$text) { [Security.SecurityElement]::Escape([string]$text) }
function Get-Brush([string]$key) { $window.FindResource($key) }

function New-Spinner([double]$size) {
  $path = New-Object Windows.Shapes.Path
  $r = $size / 2 - 1.5
  $path.Data = [Windows.Media.Geometry]::Parse("M $($size/2),1.5 A $r,$r 0 0 1 $($size - 1.5),$($size/2)")
  $path.Stroke = Get-Brush 'Accent'; $path.StrokeThickness = 2; $path.StrokeStartLineCap = 'Round'; $path.StrokeEndLineCap = 'Round'
  $path.Width = $size; $path.Height = $size
  $rotate = New-Object Windows.Media.RotateTransform 0, ($size / 2), ($size / 2)
  $path.RenderTransform = $rotate
  $spin = New-Object Windows.Media.Animation.DoubleAnimation 0, 360, (New-Object Windows.Duration ([TimeSpan]::FromSeconds(0.9)))
  $spin.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
  $rotate.BeginAnimation([Windows.Media.RotateTransform]::AngleProperty, $spin)
  return $path
}

# Badge: a tinted circle with an icon, or a spinner while busy.
$badgeStyles = @{
  pass    = @{ glyph = [char]0xE73E; fg = 'Good'; bg = 'GoodSoft' }
  install = @{ glyph = [char]0xE896; fg = 'Info'; bg = 'InfoSoft' }
  info    = @{ glyph = [char]0xE946; fg = 'Info'; bg = 'InfoSoft' }
  warn    = @{ glyph = [char]0xE7BA; fg = 'Warn'; bg = 'WarnSoft' }
  fail    = @{ glyph = [char]0xE711; fg = 'Bad'; bg = 'BadSoft' }
  done    = @{ glyph = [char]0xE73E; fg = 'Good'; bg = 'GoodSoft' }
}
function Set-Badge($border, [string]$state, [string]$number) {
  if ($state -eq 'busy') { $border.Background = [Windows.Media.Brushes]::Transparent; $border.BorderThickness = 0; $border.Child = New-Spinner 20; return }
  if ($state -eq 'pending') {
    $border.Background = [Windows.Media.Brushes]::Transparent; $border.BorderBrush = Get-Brush 'Line'; $border.BorderThickness = 1
    $text = New-Object Windows.Controls.TextBlock; $text.Text = $number; $text.FontSize = 11; $text.Foreground = Get-Brush 'Faint'; $text.HorizontalAlignment = 'Center'; $text.VerticalAlignment = 'Center'
    $border.Child = $text; return
  }
  $style = $badgeStyles[$state]
  $border.BorderThickness = 0; $border.Background = Get-Brush $style.bg
  $glyph = New-Object Windows.Controls.TextBlock; $glyph.Text = [string]$style.glyph; $glyph.FontFamily = Get-Brush 'Icons'; $glyph.FontSize = 11; $glyph.Foreground = Get-Brush $style.fg
  $glyph.HorizontalAlignment = 'Center'; $glyph.VerticalAlignment = 'Center'
  $border.Child = $glyph
}

# ---- Left rail steps ------------------------------------------------------------------------
$railSteps = @('Welcome', 'System check', 'Options', 'Install', 'Finish')
$railRows = @()
for ($i = 0; $i -lt $railSteps.Count; $i++) {
  $row = New-Fragment "<Grid Margin='0,5'><Grid.ColumnDefinitions><ColumnDefinition Width='30'/><ColumnDefinition/></Grid.ColumnDefinitions><Border x:Name='Dot' Width='20' Height='20' CornerRadius='10' HorizontalAlignment='Left'/><TextBlock x:Name='Label' Grid.Column='1' VerticalAlignment='Center' Text='$(X $railSteps[$i])'/></Grid>"
  [void]$ui.StepList.Children.Add($row); $railRows += $row
}
function Update-Rail([int]$current, [bool]$failed) {
  if ($failed) { $current = 3 }  # a failed run stops at Install, not Finish
  for ($i = 0; $i -lt $railRows.Count; $i++) {
    $dot = $railRows[$i].FindName('Dot'); $label = $railRows[$i].FindName('Label')
    if ($i -lt $current -or ($i -eq $current -and $i -eq $railRows.Count - 1 -and -not $failed)) { Set-Badge $dot 'done' ''; $label.Foreground = Get-Brush 'Muted'; $label.FontWeight = 'Normal' }
    elseif ($i -eq $current) {
      if ($failed) { Set-Badge $dot 'fail' '' } else { $dot.Background = Get-Brush 'AccentFill'; $dot.BorderThickness = 0; $dot.Child = $null }
      $label.Foreground = [Windows.Media.Brushes]::White; $label.FontWeight = 'SemiBold'
    } else { Set-Badge $dot 'pending' ([string]($i + 1)); $label.Foreground = Get-Brush 'Faint'; $label.FontWeight = 'Normal' }
  }
}

# ---- Welcome --------------------------------------------------------------------------------
$ui.VersionText.Text = if ($isLocal) { "$VersionLabel`n$SourceDir" } elseif ($existingInstall) { "Updating to $VersionLabel`nfrom github.com/$Repository" } else { "Installing $VersionLabel`nfrom github.com/$Repository" }
if ($existingInstall) {
  $ui.WelcomeEyebrow.Text = 'UPDATE'
  $ui.WelcomeTitle.Text = 'Update Rime'
  $from = if ($existingInfo -and $existingInfo.version) { " from $($existingInfo.version)" } else { '' }
  $ui.WelcomeLead.Text = "Rime is already installed on this PC. Setup will update it$from to $VersionLabel. Your appearance, bar layout, wallpapers, workspaces and connections are kept, and saved to a backup first."
  if ($upToDate) {
    $ui.WelcomeEyebrow.Text = 'UP TO DATE'
    $ui.WelcomeTitle.Text = 'Rime is up to date'
    $ui.WelcomeLead.Text = "You have the newest version, $VersionLabel. You can still run setup to repair Rime, change its options or start fresh with the default settings."
  }
}
$plan = @(
  @{ glyph = [char]0xE9D9; title = 'Check your PC'; text = 'Confirms Windows, .NET and network access before changing anything.' },
  @{ glyph = [char]0xE896; title = 'Install what is missing'; text = 'Adds GlazeWM, Zebar and Node.js with WinGet only if you do not have them.' },
  @{ glyph = [char]0xE90F; title = 'Build Rime on this PC'; text = 'Compiles the bar and native helpers locally. No Visual Studio or Git needed.' },
  @{ glyph = [char]0xE713; title = 'Configure and start'; text = 'Backs up and updates your GlazeWM and Zebar settings, then starts Rime.' }
)
foreach ($item in $plan) {
  $row = New-Fragment "<DockPanel Margin='0,7'><Border DockPanel.Dock='Left' Width='34' Height='34' CornerRadius='9' Background='{DynamicResource AccentSoft}' VerticalAlignment='Top'><TextBlock FontFamily='{DynamicResource Icons}' Text='$($item.glyph)' FontSize='15' Foreground='{DynamicResource Accent}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><StackPanel Margin='14,0,0,0'><TextBlock Text='$(X $item.title)' FontWeight='SemiBold'/><TextBlock Text='$(X $item.text)' Foreground='{DynamicResource Muted}' TextWrapping='Wrap' Margin='0,2,0,0'/></StackPanel></DockPanel>"
  [void]$ui.PlanList.Children.Add($row)
}

# ---- System check ---------------------------------------------------------------------------
$checkRows = @{}
$actions = @{
  features = @{ label = 'Open Windows Features'; run = { Start-Process 'optionalfeatures.exe' } }
  dotnet   = @{ label = 'Get .NET Framework'; run = { Start-Process 'https://dotnet.microsoft.com/download/dotnet-framework/net48' } }
  node     = @{ label = 'Get Node.js'; run = { Start-Process 'https://nodejs.org/en/download' } }
  winget   = @{ label = 'Get App Installer'; run = { Start-Process 'https://aka.ms/getwinget' } }
}
foreach ($check in $checkOrder) {
  $row = New-Fragment "<Grid Margin='10,9'><Grid.ColumnDefinitions><ColumnDefinition Width='38'/><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions><Border x:Name='Badge' Width='24' Height='24' CornerRadius='12' HorizontalAlignment='Left' VerticalAlignment='Top'/><StackPanel Grid.Column='1'><TextBlock Text='$(X $check.title)' FontWeight='SemiBold'/><TextBlock x:Name='Detail' Text='Checking' Foreground='{DynamicResource Muted}' TextWrapping='Wrap' Margin='0,2,0,0' FontSize='12.5'/></StackPanel><Button x:Name='Action' Grid.Column='2' Style='{DynamicResource Link}' Visibility='Collapsed' VerticalAlignment='Center' Margin='10,0,0,0'/></Grid>"
  Set-Badge $row.FindName('Badge') 'busy' ''
  $row.FindName('Action').Add_Click({ param($sender, $e) if ($sender.Tag -and $actions.ContainsKey([string]$sender.Tag)) { & $actions[[string]$sender.Tag].run } })
  [void]$ui.CheckList.Children.Add($row)
  $checkRows[$check.id] = $row
}

$script:state = @{ Page = 0; ChecksRunning = $false; ChecksShown = @{}; Blocked = $false; Installing = $false; Outcome = $null; Phase = $null; PhaseIndex = -1; Ticks = 0; Worker = $null; CheckWorker = $null; Log = New-Object Text.StringBuilder; LogLines = 0; ConfirmAction = $null; DisplayedProgress = 0.0; Target = 0.0 }

function Start-Checks {
  $sync.ChecksDone = $false; $sync.Checks.Clear(); $sync.Facts.Clear()
  $state.ChecksShown = @{}; $state.ChecksRunning = $true
  foreach ($check in $checkOrder) {
    $row = $checkRows[$check.id]
    Set-Badge $row.FindName('Badge') 'busy' ''; $row.FindName('Detail').Text = 'Checking'; $row.FindName('Action').Visibility = 'Collapsed'
  }
  $ui.CheckLead.Text = 'Nothing is changed yet. Setup is making sure Rime can install.'
  $ui.CheckLead.Foreground = Get-Brush 'Muted'
  $state.CheckWorker = Start-Worker $CheckWorker @($sync, @{ IsLocal = $isLocal; SourceDir = $SourceDir; PackDir = $PackDir; ExistingInstall = $existingInstall })
  Update-Buttons
}

function Update-CheckRows {
  foreach ($check in $checkOrder) {
    if ($state.ChecksShown[$check.id]) { continue }
    $result = $sync.Checks[$check.id]
    if (-not $result) { continue }
    $state.ChecksShown[$check.id] = $true
    $row = $checkRows[$check.id]
    Set-Badge $row.FindName('Badge') $result.status ''
    $detail = $row.FindName('Detail'); $detail.Text = $result.detail
    if ($result.status -eq 'fail') { $detail.Foreground = Get-Brush 'Bad' } elseif ($result.status -eq 'warn') { $detail.Foreground = Get-Brush 'Warn' } else { $detail.Foreground = Get-Brush 'Muted' }
    if ($result.action -and $actions.ContainsKey($result.action)) {
      $button = $row.FindName('Action'); $button.Content = $actions[$result.action].label; $button.Tag = $result.action; $button.Visibility = 'Visible'
    }
  }
  if ($sync.ChecksDone -and $state.ChecksRunning) {
    $state.ChecksRunning = $false
    foreach ($check in $checkOrder) { if (-not $sync.Checks[$check.id]) { $sync.Checks[$check.id] = @{ status = 'warn'; detail = "Could not check: $($sync.Facts.error)" } } }
    Update-CheckRows
    $fails = @($checkOrder | Where-Object { $sync.Checks[$_.id].status -eq 'fail' }).Count
    $warns = @($checkOrder | Where-Object { $sync.Checks[$_.id].status -eq 'warn' }).Count
    $state.Blocked = $fails -gt 0
    if ($fails) { $ui.CheckLead.Text = "$fails $(if ($fails -eq 1) { 'item needs' } else { 'items need' }) attention before Rime can install. Fix it, then choose Check again."; $ui.CheckLead.Foreground = Get-Brush 'Bad' }
    elseif ($warns) { $ui.CheckLead.Text = "Ready to continue. Review the $(if ($warns -eq 1) { 'note' } else { "$warns notes" }) below."; $ui.CheckLead.Foreground = Get-Brush 'Warn' }
    else { $ui.CheckLead.Text = 'Everything looks good. Rime is ready to install.'; $ui.CheckLead.Foreground = Get-Brush 'Good' }
    foreach ($check in $checkOrder) { Write-SetupLog ("check {0}: {1} - {2}" -f $check.id, $sync.Checks[$check.id].status, $sync.Checks[$check.id].detail) }
    if ($state.CheckWorker) { $state.CheckWorker.Shell.Dispose(); $state.CheckWorker.Runspace.Dispose(); $state.CheckWorker = $null }
    Build-Options
    Update-Buttons
  }
}

# ---- Options --------------------------------------------------------------------------------
$toggles = @{}
function Add-OptionRow($panel, [string]$key, [string]$title, [string]$text, [bool]$checked, [bool]$enabled, [bool]$divider, [string]$badge) {
  $border = if ($divider) { "BorderBrush='{DynamicResource Line}' BorderThickness='0,1,0,0'" } else { '' }
  $row = New-Fragment "<Border $border Padding='18,14'><DockPanel><CheckBox x:Name='Toggle' DockPanel.Dock='Right' Style='{DynamicResource Switch}' VerticalAlignment='Center' Margin='16,0,0,0'/><StackPanel><StackPanel Orientation='Horizontal'><TextBlock Text='$(X $title)' FontWeight='SemiBold' VerticalAlignment='Center'/>$(if ($badge) { "<Border Margin='10,0,0,0' Padding='8,1' CornerRadius='9' Background='{DynamicResource AccentSoft}' VerticalAlignment='Center'><TextBlock Text='$(X $badge)' FontSize='11' FontWeight='SemiBold' Foreground='{DynamicResource Accent}'/></Border>" })</StackPanel><TextBlock Text='$(X $text)' Foreground='{DynamicResource Muted}' TextWrapping='Wrap' Margin='0,3,0,0' FontSize='12.5'/></StackPanel></DockPanel></Border>"
  $toggle = $row.FindName('Toggle'); $toggle.IsChecked = $checked; $toggle.IsEnabled = $enabled
  [Windows.Automation.AutomationProperties]::SetName($toggle, $title)
  $toggle.Add_Click({ Update-Changes })
  [void]$panel.Children.Add($row); $toggles[$key] = $toggle
}
function Build-Options {
  $ui.StartupOptions.Children.Clear(); $ui.IntegrationOptions.Children.Clear(); $toggles.Clear()
  $facts = $sync.Facts
  if ($facts.startupConfigured) { Add-OptionRow $ui.StartupOptions 'signin' 'Start Rime when I sign in' 'Already on: GlazeWM starts with Windows, and it starts Rime.' $true $false $false 'Done' }
  else { Add-OptionRow $ui.StartupOptions 'signin' 'Start Rime when I sign in' 'Adds GlazeWM to your startup apps. GlazeWM starts the bar and Rime helpers. Turn it off later in Settings > Apps > Startup.' $true $true $false }
  Add-OptionRow $ui.StartupOptions 'launch' 'Start Rime when setup finishes' 'Restarts the bar and helpers so you can use Rime right away.' $true $true $true
  if ($facts.taskbarConfigured) { Add-OptionRow $ui.StartupOptions 'taskbar' 'Hide the Windows taskbar' 'Already set up: on the bottom edge, hidden until you point there, with no slide or menu animations.' $true $false $true 'Done' }
  else { Add-OptionRow $ui.StartupOptions 'taskbar' 'Hide the Windows taskbar' 'Keeps it on the bottom edge, hides it until you point there, and turns off its slide and menu fade animations, so Rime''s bar is the only one on screen. Explorer restarts once; your windows stay open. Your current settings are backed up.' (-not $existingInstall) $true $true }
  $ui.UpdateSection.Visibility = $(if ($existingInstall) { 'Visible' } else { 'Collapsed' })
  if ($existingInstall) {
    $ui.UpdateOptions.Children.Clear()
    Add-OptionRow $ui.UpdateOptions 'reset' 'Start fresh with the default settings' 'Replaces your bar layout, appearance, workspaces and Spotlight settings with this version''s defaults, including app categories for your workspaces. Off: your settings are kept, and new features use their defaults. Either way, a copy of your settings is saved first. Wallpapers and connections are always kept.' $false $true $false
  }
  if ($facts.spicetifyInstalled) { Add-OptionRow $ui.IntegrationOptions 'spicetify' 'Spotify link copying' 'Updates keep the extension current. Turn on only to repair it, for example if a Spotify update removed it.' $false $true $false 'Installed' }
  elseif ($facts.spicetify) { Add-OptionRow $ui.IntegrationOptions 'spicetify' 'Spotify link copying' 'Installs a Spicetify extension for copying track, album and playlist links, and refreshes your Spotify patch.' $false $true $false }
  else { Add-OptionRow $ui.IntegrationOptions 'spicetify' 'Spotify link copying' 'Needs Spotify and Spicetify, which were not found. Lyrics and playback controls work without it.' $false $false $false }
  $notificationText = 'Installs a small companion app so Rime can show your Windows notifications. Windows asks for administrator approval once, to trust the package.'
  if (-not $facts.windowsSdk) { $notificationText += ' Also downloads Microsoft''s app packaging tools (about 21 MB).' }
  if ($facts.notificationsInstalled) { Add-OptionRow $ui.IntegrationOptions 'notifications' 'Windows notifications in Rime' 'Updates rebuild the companion app automatically when a release changes it. Turn on only to reinstall it.' $false $true $true 'Installed' }
  else { Add-OptionRow $ui.IntegrationOptions 'notifications' 'Windows notifications in Rime' $notificationText $false $true $true }
  if ($facts.windhawkInstalled) { Add-OptionRow $ui.IntegrationOptions 'windhawk' 'Windhawk' 'Mods that customize Windows, such as the taskbar, Start menu and File Explorer. Already on this PC.' $true $false $true 'Installed' }
  else { Add-OptionRow $ui.IntegrationOptions 'windhawk' 'Windhawk' 'Installs Windhawk with WinGet, for mods that customize Windows, such as the taskbar, Start menu and File Explorer. Windows asks for administrator approval.' $false $true $true }
  if ($facts.btopInstalled) { Add-OptionRow $ui.IntegrationOptions 'btop' 'btop4win system monitor' 'Clicking the CPU or memory widget opens btop4win, in a CPU or a memory view. Already on this PC.' $true $false $true 'Installed' }
  else { Add-OptionRow $ui.IntegrationOptions 'btop' 'btop4win system monitor' 'Installs btop4win with WinGet. Clicking the CPU or memory widget then opens it in a CPU or a memory view instead of Task Manager.' $false $true $true }
  if ($facts.videoToolsInstalled) { Add-OptionRow $ui.IntegrationOptions 'videotools' 'Video tools' 'For Spotlight''s /fetchvid, /compress and /record. Already on this PC.' $true $false $true 'Installed' }
  else { Add-OptionRow $ui.IntegrationOptions 'videotools' 'Video tools' 'Installs yt-dlp and ffmpeg with WinGet for Spotlight''s /fetchvid, /compress and /record. You can also do this later, the first time you use one.' $false $true $true }
  if ($facts.cursorApplied) { Add-OptionRow $ui.IntegrationOptions 'cursor' 'Bibata cursors' 'Already applied. Change pointers any time in Settings > Bluetooth & devices > Mouse > Mouse pointer.' $true $false $true 'Done' }
  else { Add-OptionRow $ui.IntegrationOptions 'cursor' 'Bibata cursors' 'Downloads the Bibata Modern Classic cursors (about 11 MB) and applies them, for a softer, rounded pointer. No administrator approval. Your current pointers are backed up, and Windows'' mouse pointer settings can switch back any time.' $false $true $true }
  Update-Changes
}
function Update-Changes {
  $ui.ChangeList.Children.Clear()
  $facts = $sync.Facts
  $items = New-Object System.Collections.ArrayList
  $missing = @($facts.missing)
  if ($missing.Count) { [void]$items.Add(@([char]0xE896, "Install $($missing -join ', ') with WinGet")) }
  [void]$items.Add(@([char]0xE8B7, "$(if ($existingInstall) { 'Update' } else { 'Install' }) Rime in $PackDir"))
  $backups = if ($isLocal) { 'the source folder''s backups folder' } else { Join-Path $rimeData 'backups' }
  if ($existingInstall) {
    if ($toggles['reset'] -and $toggles['reset'].IsChecked) { [void]$items.Add(@([char]0xE777, "Save a copy of your Rime settings to $backups, then replace them with the defaults")) }
    else { [void]$items.Add(@([char]0xE74E, "Keep your Rime settings. A copy is saved to $backups first.")) }
  }
  if ($facts.glazeConfigExists) { [void]$items.Add(@([char]0xE70F, "Update your GlazeWM config. The original is saved to $backups first.")) }
  else { [void]$items.Add(@([char]0xE70F, 'Start GlazeWM once to create its config, then add Rime to it')) }
  [void]$items.Add(@([char]0xE7F4, 'Add the Rime bar to Zebar''s startup list (other Zebar widgets are kept)'))
  if ($toggles['signin'] -and $toggles['signin'].IsEnabled -and $toggles['signin'].IsChecked) { [void]$items.Add(@([char]0xE7E8, 'Add GlazeWM to your startup apps')) }
  if ($toggles['taskbar'] -and $toggles['taskbar'].IsEnabled -and $toggles['taskbar'].IsChecked) { [void]$items.Add(@([char]0xE75B, 'Set the Windows taskbar to bottom, auto-hide and no animation, then restart Explorer')) }
  if ($toggles['windhawk'] -and $toggles['windhawk'].IsEnabled -and $toggles['windhawk'].IsChecked) { [void]$items.Add(@([char]0xE896, 'Install Windhawk with WinGet (administrator approval)')) }
  if ($toggles['cursor'] -and $toggles['cursor'].IsEnabled -and $toggles['cursor'].IsChecked) { [void]$items.Add(@([char]0xE7C9, 'Download the Bibata Modern Classic cursors and apply them. Your current pointers are backed up.')) }
  if ($toggles['videotools'] -and $toggles['videotools'].IsEnabled -and $toggles['videotools'].IsChecked) { [void]$items.Add(@([char]0xE714, 'Install yt-dlp, ffmpeg and Deno with WinGet for video downloads, compression and screen recording')) }
  if ($toggles['btop'] -and $toggles['btop'].IsEnabled -and $toggles['btop'].IsChecked) { [void]$items.Add(@([char]0xE896, 'Install btop4win with WinGet for the CPU and memory widgets')) }
  if ($toggles['spicetify'] -and $toggles['spicetify'].IsChecked) { [void]$items.Add(@([char]0xE8D6, $(if ($facts.spicetifyInstalled) { 'Repair Spotify link copying and re-apply Spicetify' } else { 'Install the Spotify link extension and apply Spicetify' }))) }
  if ($facts.notificationsInstalled -and $toggles['notifications'] -and $toggles['notifications'].IsChecked) { [void]$items.Add(@([char]0xE7EF, 'Reinstall the Windows notifications companion')) }
  elseif ($toggles['notifications'] -and $toggles['notifications'].IsChecked) {
    if (-not $facts.windowsSdk) { [void]$items.Add(@([char]0xE896, "Download Microsoft's app packaging tools (about 21 MB) to $(Join-Path $rimeData 'tools')")) }
    [void]$items.Add(@([char]0xE7EF, 'Trust a certificate made on this PC for the notification companion (administrator approval)'))
  }
  [void]$items.Add(@([char]0xE8FC, 'Add Rime Setup to the Start menu, for updates'))
  if (-not $isLocal) { [void]$items.Add(@([char]0xE8F1, "Keep the downloaded source in $(Join-Path $rimeData 'source') for faster updates")) }
  foreach ($item in $items) {
    $row = New-Fragment "<DockPanel Margin='0,5'><TextBlock DockPanel.Dock='Left' FontFamily='{DynamicResource Icons}' Text='$($item[0])' Foreground='{DynamicResource Accent}' FontSize='13' Margin='0,2,14,0'/><TextBlock Text='$(X $item[1])' TextWrapping='Wrap' Foreground='{DynamicResource Text}'/></DockPanel>"
    [void]$ui.ChangeList.Children.Add($row)
  }
}

# ---- Install --------------------------------------------------------------------------------
$phases = @(
  @{ id = 'source'; title = $(if ($isLocal) { 'Prepare source files' } else { 'Download Rime' }); from = 0; to = $(if ($isLocal) { 2 } else { 12 }) },
  @{ id = 'prereq'; title = 'Install required apps'; from = $(if ($isLocal) { 2 } else { 12 }); to = 30 },
  @{ id = 'build'; title = 'Build Rime'; from = 30; to = 80 },
  @{ id = 'configure'; title = 'Install and configure'; from = 80; to = 93 },
  @{ id = 'start'; title = 'Start Rime'; from = 93; to = 100 }
)
$phaseRows = @{}
for ($i = 0; $i -lt $phases.Count; $i++) {
  $row = New-Fragment "<Grid Margin='2,7'><Grid.ColumnDefinitions><ColumnDefinition Width='36'/><ColumnDefinition/></Grid.ColumnDefinitions><Border x:Name='Badge' Width='22' Height='22' CornerRadius='11' HorizontalAlignment='Left'/><StackPanel Grid.Column='1' VerticalAlignment='Center'><TextBlock x:Name='Title' Text='$(X $phases[$i].title)'/><TextBlock x:Name='Detail' Foreground='{DynamicResource Muted}' FontSize='12' Visibility='Collapsed' TextTrimming='CharacterEllipsis' Margin='0,1,0,0'/></StackPanel></Grid>"
  [void]$ui.PhaseList.Children.Add($row); $phaseRows[$phases[$i].id] = $row
}
function Reset-Phases {
  for ($i = 0; $i -lt $phases.Count; $i++) {
    $row = $phaseRows[$phases[$i].id]
    Set-Badge $row.FindName('Badge') 'pending' ([string]($i + 1)); $row.FindName('Title').Foreground = Get-Brush 'Faint'; $row.FindName('Detail').Visibility = 'Collapsed'
  }
  $state.PhaseIndex = -1; $state.Ticks = 0; $state.DisplayedProgress = 0; $state.Target = 0
  $ui.InstallProgress.Value = 0; $ui.InstallPercent.Text = '0%'
}
function Enter-Phase([string]$id, [string]$detail) {
  $index = -1; for ($i = 0; $i -lt $phases.Count; $i++) { if ($phases[$i].id -eq $id) { $index = $i } }
  if ($index -lt 0) { return }
  if ($index -gt $state.PhaseIndex) {
    for ($i = 0; $i -lt $index; $i++) { $row = $phaseRows[$phases[$i].id]; Set-Badge $row.FindName('Badge') 'done' ''; $row.FindName('Title').Foreground = Get-Brush 'Muted'; $row.FindName('Detail').Visibility = 'Collapsed' }
    $row = $phaseRows[$id]; Set-Badge $row.FindName('Badge') 'busy' ''; $row.FindName('Title').Foreground = [Windows.Media.Brushes]::White
    $state.PhaseIndex = $index; $state.Ticks = 0
    $state.Target = [Math]::Max($state.Target, $phases[$index].from)
  }
  if ($detail) { $ui.InstallStatus.Text = $detail; $d = $phaseRows[$phases[$state.PhaseIndex].id].FindName('Detail'); $d.Text = $detail; $d.Visibility = 'Visible' }
}
function Set-PhaseFraction([double]$fraction) {
  if ($state.PhaseIndex -lt 0) { return }
  $p = $phases[$state.PhaseIndex]
  $state.Target = [Math]::Max($state.Target, $p.from + ($p.to - $p.from) * [Math]::Min(0.97, $fraction))
}
function Add-LogLine([string]$text) {
  [void]$state.Log.AppendLine($text); $state.LogLines++
  if ($ui.DetailsPanel.Visibility -eq 'Visible') {
    $atEnd = $ui.LogBox.VerticalOffset + $ui.LogBox.ViewportHeight -ge $ui.LogBox.ExtentHeight - 4
    $ui.LogBox.AppendText($text + "`n"); if ($atEnd) { $ui.LogBox.ScrollToEnd() }
  }
}

function Start-Install {
  $state.Installing = $true; $state.Outcome = $null; $sync.Cancel = $false
  [void]$state.Log.Clear(); $ui.LogBox.Clear(); $state.LogLines = 0
  Reset-Phases
  $ui.InstallTitle.Text = if ($existingInstall) { 'Updating Rime' } else { 'Installing Rime' }
  $ui.InstallStatus.Text = 'Starting'
  $opt = New-InstallOptions ([bool]($toggles['signin'].IsEnabled -and $toggles['signin'].IsChecked)) ([bool]$toggles['spicetify'].IsChecked) ([bool]$toggles['notifications'].IsChecked) (-not [bool]$toggles['launch'].IsChecked) ([bool]($toggles['taskbar'].IsEnabled -and $toggles['taskbar'].IsChecked)) ([bool]($toggles['reset'] -and $toggles['reset'].IsChecked)) ([bool]($toggles['windhawk'].IsEnabled -and $toggles['windhawk'].IsChecked)) ([bool]($toggles['btop'].IsEnabled -and $toggles['btop'].IsChecked)) ([bool]($toggles['cursor'].IsEnabled -and $toggles['cursor'].IsChecked)) ([bool]($toggles['videotools'].IsEnabled -and $toggles['videotools'].IsChecked))
  $phaseRows['start'].FindName('Title').Text = if ($opt.NoRestart) { 'Finish up' } else { 'Start Rime' }
  Write-SetupLog ("options: signin={0} spicetify={1} notifications={2} noRestart={3} taskbar={4} resetSettings={5} windhawk={6} btop={7} cursor={8} videoTools={9}" -f $opt.StartAtSignIn, $opt.Spicetify, $opt.Notifications, $opt.NoRestart, $opt.Taskbar, $opt.ResetSettings, $opt.Windhawk, $opt.Btop, $opt.Cursor, $opt.VideoTools)
  $state.Worker = Start-Worker $InstallWorker @($sync, $queue, $opt)
  Show-Page 3
}

function Stop-Install {
  $sync.Cancel = $true
  $id = $sync.ProcessId
  if ($id) { & taskkill.exe /PID $id /T /F 2>&1 | Out-Null }
  $ui.InstallStatus.Text = 'Cancelling'
}

function Complete-Install($item) {
  $state.Installing = $false; $state.Outcome = $item
  if ($state.Worker) { $state.Worker.Shell.Dispose(); $state.Worker.Runspace.Dispose(); $state.Worker = $null }
  $ui.DoneNotes.Children.Clear()
  if ($item.type -eq 'done') {
    Enter-Phase 'start' $null
    foreach ($p in $phases) { Set-Badge $phaseRows[$p.id].FindName('Badge') 'done' '' }
    $state.Target = 100
    $ui.DoneBadge.Background = Get-Brush 'GoodSoft'; $ui.DoneGlyph.Text = [string][char]0xE73E; $ui.DoneGlyph.Foreground = Get-Brush 'Good'
    $ui.DoneTitle.Text = if ($existingInstall) { 'Rime is up to date' } else { 'Rime is ready' }
    $ui.DoneLead.Text = if ($toggles['launch'].IsChecked) { 'Rime is running. Your bar should appear at the top of the screen in a few seconds.' } else { 'Rime is installed. Start GlazeWM to start Rime.' }
    foreach ($warning in @($item.data.warnings)) {
      if (-not $warning) { continue }
      $note = New-Fragment "<DockPanel Margin='0,4'><TextBlock DockPanel.Dock='Left' FontFamily='{DynamicResource Icons}' Text='&#xE7BA;' Foreground='{DynamicResource Warn}' Margin='0,2,10,0'/><TextBlock Text='$(X $warning)' TextWrapping='Wrap' Foreground='{DynamicResource Warn}'/></DockPanel>"
      [void]$ui.DoneNotes.Children.Add($note)
    }
    $ui.SuccessPanel.Visibility = 'Visible'; $ui.FailurePanel.Visibility = 'Collapsed'
    $ui.ModsPanel.Visibility = $(if (Get-WindhawkPath) { 'Visible' } else { 'Collapsed' })
    Write-SetupLog 'Setup finished successfully'
  } else {
    if ($state.PhaseIndex -ge 0) { Set-Badge $phaseRows[$phases[$state.PhaseIndex].id].FindName('Badge') 'fail' '' }
    $cancelled = $item.data.message -eq 'Setup was cancelled.'
    $ui.DoneBadge.Background = Get-Brush 'BadSoft'; $ui.DoneGlyph.Text = [string][char]0xE711; $ui.DoneGlyph.Foreground = Get-Brush 'Bad'
    $ui.DoneTitle.Text = if ($cancelled) { 'Setup was cancelled' } else { 'Setup could not finish' }
    $stage = if ($state.PhaseIndex -ge 0) { $phases[$state.PhaseIndex].title } else { 'starting' }
    $ui.DoneLead.Text = "It stopped during: $stage."
    $ui.ErrorText.Text = $item.data.message
    $ui.SuccessPanel.Visibility = 'Collapsed'; $ui.FailurePanel.Visibility = 'Visible'
  }
  Show-Page 4
}

# Windhawk mods that suit Rime. Windhawk compiles and installs mods only through its own app, so
# setup recommends them rather than installing them.
function Get-WindhawkPath { @("$env:ProgramFiles\Windhawk\windhawk.exe", "${env:ProgramFiles(x86)}\Windhawk\windhawk.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1 }
$windhawkMods = @(
  @{ id = 'windows-animations'; name = 'Windows Animations'; text = 'Smooth animations when apps open, minimize, restore and close.'; setup = 'Turn on "Animate app launches", and "Animate windows hidden to the tray" for apps such as browsers and Discord.' },
  @{ id = 'taskbar-autohide-instant-show'; name = 'Taskbar Auto-Hide Instant Show'; text = 'The hidden taskbar appears and drops away right away, without the pause.'; setup = 'Set "Animation type" to "No animation (instant)".' },
  @{ id = 'windows-11-taskbar-styler'; name = 'Windows 11 Taskbar Styler'; text = 'Restyles the taskbar with themes, for a minimal, clean look.'; setup = 'Choose a theme such as CleanSlate, SimplyTransparent or Borderless. The mod''s page shows each one.' }
)
$first = $true
foreach ($mod in $windhawkMods) {
  $border = if ($first) { '' } else { "BorderBrush='{DynamicResource Line}' BorderThickness='0,1,0,0'" }; $first = $false
  $row = New-Fragment "<Border $border Padding='18,12'><DockPanel><Button x:Name='View' DockPanel.Dock='Right' Style='{DynamicResource Link}' Content='View mod' VerticalAlignment='Center' Margin='12,0,0,0'/><StackPanel><TextBlock Text='$(X $mod.name)' FontWeight='SemiBold'/><TextBlock Text='$(X $mod.text)' Foreground='{DynamicResource Muted}' TextWrapping='Wrap' Margin='0,2,0,0'/><TextBlock Text='$(X $mod.setup)' Foreground='{DynamicResource Faint}' FontSize='12' TextWrapping='Wrap' Margin='0,3,0,0'/></StackPanel></DockPanel></Border>"
  $view = $row.FindName('View'); $view.Tag = "https://windhawk.net/mods/$($mod.id)"
  [Windows.Automation.AutomationProperties]::SetName($view, "View $($mod.name)")
  $view.Add_Click({ param($sender, $e) Start-Process ([string]$sender.Tag) })
  [void]$ui.ModList.Children.Add($row)
}
$ui.OpenWindhawkButton.Add_Click({ $windhawk = Get-WindhawkPath; if ($windhawk) { Start-Process $windhawk } })

$tips = @(
  @('Hover the clock', 'Opens Control Center. Click it to keep it open.'),
  @('Right Ctrl', 'Hold to browse wallpapers. Release to apply.'),
  @('Ctrl + Space', 'Spotlight: apps, files, windows and math.'),
  @('Left Alt', 'Hold to see your workspaces.')
)
foreach ($tip in $tips) {
  $card = New-Fragment "<Border Margin='0,0,10,10' CornerRadius='12' Padding='16,12' Background='{DynamicResource Surface}' BorderBrush='{DynamicResource Line}' BorderThickness='1'><StackPanel><Border HorizontalAlignment='Left' CornerRadius='6' Padding='8,3' Background='{DynamicResource AccentSoft}'><TextBlock Text='$(X $tip[0])' FontWeight='SemiBold' Foreground='{DynamicResource Accent}' FontSize='12'/></Border><TextBlock Text='$(X $tip[1])' Foreground='{DynamicResource Muted}' TextWrapping='Wrap' Margin='0,8,0,0' FontSize='12.5'/></StackPanel></Border>"
  [void]$ui.TipGrid.Children.Add($card)
}

# ---- Navigation -----------------------------------------------------------------------------
$pages = @($ui.PageWelcome, $ui.PageCheck, $ui.PageOptions, $ui.PageInstall, $ui.PageDone)
function Show-Page([int]$index) {
  $state.Page = $index
  for ($i = 0; $i -lt $pages.Count; $i++) { $pages[$i].Visibility = if ($i -eq $index) { 'Visible' } else { 'Collapsed' } }
  $page = $pages[$index]
  $page.Opacity = 0
  $fade = New-Object Windows.Media.Animation.DoubleAnimation 0, 1, (New-Object Windows.Duration ([TimeSpan]::FromMilliseconds(220)))
  $page.BeginAnimation([Windows.UIElement]::OpacityProperty, $fade)
  if ($page -is [Windows.Controls.ScrollViewer]) { $page.ScrollToTop() }
  Update-Rail $index ($index -eq 4 -and $state.Outcome -and $state.Outcome.type -eq 'failed')
  Update-Buttons
}
function Update-Buttons {
  $ui.BackButton.Visibility = 'Visible'; $ui.CancelButton.Visibility = 'Visible'; $ui.NextButton.Visibility = 'Visible'; $ui.FooterLink.Visibility = 'Collapsed'
  $ui.NextButton.IsEnabled = $true; $ui.BackButton.IsEnabled = $true; $ui.CancelButton.Content = 'Cancel'
  switch ($state.Page) {
    0 {
      $ui.BackButton.Visibility = 'Collapsed'; $ui.FooterLink.Visibility = 'Visible'
      $ui.NextButton.Content = $(if ($upToDate) { 'Repair or change' } elseif ($existingInstall) { 'Update' } else { 'Get started' })
      $ui.FooterLink.Content = $(if ($existingInstall -and $isRelease) { "What's new in $Ref" } else { 'Read about Rime on GitHub' })
    }
    1 {
      $ui.NextButton.Content = 'Next'; $ui.NextButton.IsEnabled = -not $state.ChecksRunning -and -not $state.Blocked
      $ui.FooterLink.Content = 'Check again'; $ui.FooterLink.Visibility = 'Visible'; $ui.FooterLink.IsEnabled = -not $state.ChecksRunning
    }
    2 { $ui.NextButton.Content = $(if ($upToDate) { 'Repair' } elseif ($existingInstall) { 'Update' } else { 'Install' }) }
    3 { $ui.BackButton.Visibility = 'Collapsed'; $ui.NextButton.Visibility = 'Collapsed'; $ui.CancelButton.IsEnabled = $state.Installing -and -not $sync.Cancel }
    4 {
      $ui.BackButton.Visibility = 'Collapsed'
      if ($state.Outcome -and $state.Outcome.type -eq 'failed') { $ui.NextButton.Content = 'Try again'; $ui.CancelButton.Content = 'Close' }
      else { $ui.NextButton.Content = 'Finish'; $ui.CancelButton.Visibility = 'Collapsed'; $ui.FooterLink.Content = 'Open the Rime guide'; $ui.FooterLink.Visibility = 'Visible' }
    }
  }
}

function Show-Confirm([string]$title, [string]$text, [string]$yes, [string]$no, [scriptblock]$onYes) {
  $ui.ConfirmTitle.Text = $title; $ui.ConfirmText.Text = $text; $ui.ConfirmYes.Content = $yes; $ui.ConfirmNo.Content = $no
  $state.ConfirmAction = $onYes
  $ui.Overlay.Visibility = 'Visible'; [void]$ui.ConfirmNo.Focus()
}
function Hide-Confirm { $ui.Overlay.Visibility = 'Collapsed'; $state.ConfirmAction = $null }
$ui.ConfirmNo.Add_Click({ Hide-Confirm })
$ui.ConfirmYes.Add_Click({ $action = $state.ConfirmAction; Hide-Confirm; if ($action) { & $action } })

function Request-Close {
  if ($state.Installing) {
    Show-Confirm 'Stop the installation?' 'Rime is partly installed. Your settings and backups are kept, and you can run setup again later to finish.' 'Stop installing' 'Keep installing' { Stop-Install; Update-Buttons }
  } elseif ($state.Page -in 1, 2) {
    Show-Confirm 'Exit Rime Setup?' 'Nothing has been changed on your PC.' 'Exit setup' 'Keep going' { $state.AllowClose = $true; $window.Close() }
  } else { $state.AllowClose = $true; $window.Close() }
}

$ui.NextButton.Add_Click({
  switch ($state.Page) {
    0 { Show-Page 1; if (-not $state.ChecksShown.Count -and -not $state.ChecksRunning) { Start-Checks } }
    1 { Show-Page 2 }
    2 { Start-Install }
    4 { if ($state.Outcome.type -eq 'failed') { Start-Install } else { $state.AllowClose = $true; $window.Close() } }
  }
})
$ui.BackButton.Add_Click({ if ($state.Page -gt 0 -and $state.Page -lt 3) { Show-Page ($state.Page - 1) } })
$ui.CancelButton.Add_Click({ Request-Close })
$ui.CloseButton.Add_Click({ Request-Close })
$ui.MinButton.Add_Click({ $window.WindowState = 'Minimized' })
$ui.FooterLink.Add_Click({
  switch ($state.Page) {
    0 { if ($existingInstall -and $isRelease) { Start-Process "https://github.com/$Repository/releases/tag/$Ref" } else { Start-Process "https://github.com/$Repository" } }
    1 { Start-Checks }
    4 { Start-Process "https://github.com/$Repository#make-it-yours" }
  }
})
$ui.TitleBar.Add_MouseLeftButtonDown({ try { $window.DragMove() } catch {} })
$window.FindName('Rail').Add_MouseLeftButtonDown({ try { $window.DragMove() } catch {} })
$ui.DetailsButton.Add_Click({
  # The log replaces the step list (and the intro text) so it has room to be readable.
  if ($ui.DetailsPanel.Visibility -eq 'Visible') { $ui.DetailsPanel.Visibility = 'Collapsed'; $ui.PhaseCard.Visibility = 'Visible'; $ui.InstallLead.Visibility = 'Visible'; $ui.DetailsLabel.Text = 'Show details'; $ui.DetailsChevron.Text = [string][char]0xE76C }
  else { $ui.DetailsPanel.Visibility = 'Visible'; $ui.PhaseCard.Visibility = 'Collapsed'; $ui.InstallLead.Visibility = 'Collapsed'; $ui.DetailsLabel.Text = 'Hide details'; $ui.DetailsChevron.Text = [string][char]0xE70D; $ui.LogBox.Text = $state.Log.ToString(); $ui.LogBox.ScrollToEnd() }
})
$ui.CopyButton.Add_Click({
  $details = "Rime Setup failed`r`nVersion: $VersionLabel ($Repository@$Ref)`r`nWindows: $([Environment]::OSVersion.VersionString)`r`nError: $($ui.ErrorText.Text)`r`n`r`nLast log lines:`r`n" + (($state.Log.ToString() -split "\r?\n" | Select-Object -Last 40) -join "`r`n")
  try { [Windows.Clipboard]::SetText($details); $ui.CopyButton.Content = 'Copied' } catch {}
})
$ui.LogButton.Add_Click({ Start-Process notepad.exe -ArgumentList "`"$logPath`"" })
$ui.IssueButton.Add_Click({ Start-Process "https://github.com/$Repository/issues/new" })
$window.Add_Closing({ param($sender, $e) if (-not $state.AllowClose) { $e.Cancel = $true; Request-Close } })
$window.Add_KeyDown({ param($sender, $e) if ($e.Key -eq 'Escape') { if ($ui.Overlay.Visibility -eq 'Visible') { Hide-Confirm } else { Request-Close } } })

# ---- Pump: background results -> UI ----------------------------------------------------------
$timer = New-Object Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds(60)
$timer.Add_Tick({
  if ($state.ChecksRunning) { Update-CheckRows }
  $item = $null; $budget = 400
  while ($budget-- -gt 0 -and $queue.TryDequeue([ref]$item)) {
    switch ($item.type) {
      'phase' { Enter-Phase $item.data.id $item.data.detail }
      'progress' { Set-PhaseFraction $item.data.fraction; if ($item.data.detail) { $ui.InstallStatus.Text = $item.data.detail } }
      'tick' { $state.Ticks++; Set-PhaseFraction (1 - [Math]::Exp(-$state.Ticks / 45.0)) }
      'log' { Add-LogLine $item.data }
      'done' { Complete-Install $item }
      'failed' { Complete-Install $item }
    }
  }
  # Ease the bar toward its target so it never jumps or stalls visibly.
  if ($state.DisplayedProgress -lt $state.Target) {
    $state.DisplayedProgress = [Math]::Min($state.Target, $state.DisplayedProgress + [Math]::Max(0.15, ($state.Target - $state.DisplayedProgress) * 0.12))
    $ui.InstallProgress.Value = $state.DisplayedProgress
    $ui.InstallPercent.Text = '{0:0}%' -f [Math]::Floor($state.DisplayedProgress)
  }
})
$timer.Start()

# ---- Development self-test: walk the pages and save screenshots ------------------------------
if ($SelfTest) {
  New-Item -ItemType Directory -Force $SelfTest | Out-Null
  $state.SelfStep = 0; $state.SelfWait = 0
  function Save-Shot([string]$name) {
    $root = $window
    $dpi = [Windows.Media.VisualTreeHelper]::GetDpi($root)
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($root.ActualWidth * $dpi.DpiScaleX)), ([int]($root.ActualHeight * $dpi.DpiScaleY)), (96 * $dpi.DpiScaleX), (96 * $dpi.DpiScaleY), ([Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($root)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder; $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $file = [IO.File]::Create((Join-Path $SelfTest "$name.png")); try { $encoder.Save($file) } finally { $file.Dispose() }
  }
  $selfTimer = New-Object Windows.Threading.DispatcherTimer
  $selfTimer.Interval = [TimeSpan]::FromMilliseconds(500)
  $selfTimer.Add_Tick({
    $state.SelfWait++
    switch ($state.SelfStep) {
      0 { if ($state.SelfWait -ge 2) { Save-Shot '1-welcome'; $ui.NextButton.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Button]::ClickEvent))); $state.SelfStep = 1; $state.SelfWait = 0 } }
      1 { if ($state.SelfWait -eq 1) { Save-Shot '2-check-running' }; if (-not $state.ChecksRunning -and $state.SelfWait -ge 2) { Save-Shot '3-check-done'; Show-Page 2; $state.SelfStep = 2; $state.SelfWait = 0 } }
      2 { if ($state.SelfWait -ge 2) { Save-Shot '4-options'; $ui.PageOptions.ScrollToEnd(); $ui.PageOptions.UpdateLayout(); Save-Shot '4-options-end'; $ui.PageOptions.ScrollToHome(); if ($InstallScript) { $toggles['signin'].IsChecked = $false; $toggles['taskbar'].IsChecked = $false; Start-Install; $state.SelfStep = 3 } else { $state.SelfStep = 9 }; $state.SelfWait = 0 } }
      3 { if ($state.SelfWait -eq 4) { Save-Shot '5-installing' }; if ($state.SelfWait -eq 6) { $ui.DetailsButton.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Button]::ClickEvent))) }; if ($state.SelfWait -eq 8) { Save-Shot '6-installing-details' }; if ($state.Page -eq 4) { $state.SelfStep = 4; $state.SelfWait = 0 } }
      4 { if ($state.SelfWait -ge 2) { Save-Shot '7-done'; $ui.PageDone.ScrollToEnd(); $ui.PageDone.UpdateLayout(); Save-Shot '7-done-end'; $ui.PageDone.ScrollToHome(); $state.SelfStep = 9 } }
      9 { $selfTimer.Stop(); $state.AllowClose = $true; $window.Close() }
    }
  })
  $window.Add_ContentRendered({ $selfTimer.Start() })
}

Show-Page 0
try {
  [void]$window.ShowDialog()
} catch {
  Write-SetupLog "Window error: $($_.Exception)"
  [void][Windows.MessageBox]::Show("Rime Setup hit an unexpected error:`n`n$($_.Exception.Message)`n`nLog: $logPath", 'Rime Setup', 'OK', 'Error')
} finally {
  $timer.Stop()
  if ($state.Installing) { Stop-Install }
}
