<#
.SYNOPSIS
  Builds and installs the rime Zebar bar and its helpers for GlazeWM, in one step.

.DESCRIPTION
  1. Checks prerequisites (GlazeWM, Zebar, Node.js, .NET Framework 4.8 compiler).
  2. Downloads pinned NuGet build dependencies once and verifies their SHA-256.
  3. Creates per-install bridge tokens (kept on reinstall) and builds the bar and helpers.
  4. Installs into the Zebar pack folder, merges the GlazeWM and Zebar settings it needs
     (backing both up first), and restarts the bar.
  Safe to re-run: it updates the install in place and keeps your settings.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\install.ps1
#>
[CmdletBinding()]
param(
  # Where the pack is installed. Zebar loads every folder under ~/.glzr/zebar.
  [string]$PackDir = (Join-Path $env:USERPROFILE '.glzr\zebar\rime'),
  # btop4win.exe opened by the CPU/memory widgets. Default: auto-detect, else Task Manager.
  [string]$BtopPath,
  # A previous install folder to copy settings and bridge tokens from (e.g. an older pack).
  [string]$MigrateFrom,
  # Where backups go. Default: ..\backups when it exists (parent-folder layout), else .\backups.
  [string]$BackupDir,
  # Leave ~/.glzr/glazewm/config.yaml untouched (you then add the entries from the README yourself).
  [switch]$SkipGlazeConfig,
  # Install the Spotify link extension and repair Spicetify after Spotify updates.
  [switch]$Spicetify,
  # Build/register the optional Windows notification listener (per-user package and signing trust).
  [switch]$Notifications,
  # Do not restart Zebar and the helpers at the end.
  [switch]$NoRestart,
  # Neutral defaults on a fresh account; existing settings are always preserved.
  [switch]$CleanDefaults,
  [switch]$SkipPrerequisiteInstall,
  # Recompile every helper, even if its sources are unchanged.
  [switch]$Rebuild,
  # Windows taskbar on the bottom edge, auto-hidden, without its slide animation (backed up first).
  [switch]$ConfigureTaskbar,
  # Replace your Rime settings with this version's defaults. They are backed up first.
  [switch]$ResetSettings,
  # Install Windhawk (Windows customization mods) with WinGet if it is missing.
  [switch]$Windhawk,
  # Install btop4win with WinGet if it is missing, for the CPU and memory widgets.
  [switch]$Btop,
  # Install the Bibata Modern Classic cursors for this user and apply them. The old pointers are backed up.
  [switch]$Cursor,
  # Install yt-dlp and ffmpeg with WinGet if they are missing, for Spotlight's /fetchvid, /compress and /record.
  [switch]$VideoTools
)
$ErrorActionPreference = 'Stop'
$installMutex = New-Object Threading.Mutex($false, 'Local\RimeInstall')
$installOwned = $false
try {
  try { $installOwned = $installMutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $installOwned = $true }
  if (-not $installOwned) { throw 'Another rice installation is already running.' }
$repo = $PSScriptRoot
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
function Step([string]$message) { Write-Host "==> $message" -ForegroundColor Cyan }
function Note([string]$message) { Write-Host "    $message" -ForegroundColor DarkGray }
function Warn([string]$message) { Write-Host "    ! $message" -ForegroundColor Yellow }
# npm prints warnings on stderr; PowerShell 5.1 would turn those into errors when output is redirected. Judge by exit code instead.
function Invoke-Native([string]$failure, [scriptblock]$command) { $saved = $ErrorActionPreference; $ErrorActionPreference = 'Continue'; try { & $command 2>&1 | ForEach-Object { "$_" } } finally { $ErrorActionPreference = $saved }; if ($LASTEXITCODE) { throw $failure } }
function Write-Utf8([string]$path, [string]$text) { [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false))) }

if (-not $BackupDir) {
  $parent = Join-Path $repo '..\backups'
  $BackupDir = if (Test-Path $parent) { [IO.Path]::GetFullPath($parent) } else { Join-Path $repo 'backups' }
}
$PackDir = [IO.Path]::GetFullPath($PackDir)
. (Join-Path $repo 'legacy-upgrade.ps1')
$MigrateFrom = Resolve-RimeLegacyPack $PackDir $MigrateFrom

# ---------------------------------------------------------------------------------------------
Step 'Checking prerequisites'
if (-not $SkipPrerequisiteInstall) { . (Join-Path $repo 'setup-prerequisites.ps1'); Ensure-RicePrerequisites }
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$missing = @()
if (-not (Test-Path "$fx\csc.exe")) { $missing += '.NET Framework 4.8 (built into Windows 10/11; enable it in Windows Features)' }
if (-not (Get-Command npm -ErrorAction SilentlyContinue)) { $missing += 'Node.js LTS:  winget install OpenJS.NodeJS.LTS' }
$glazeCli = @("$env:ProgramFiles\glzr.io\GlazeWM\cli\glazewm.exe") + @(Get-Command glazewm -ErrorAction SilentlyContinue | ForEach-Object Source) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $glazeCli) { $missing += 'GlazeWM:  winget install glzr-io.glazewm' }
$zebarExe = @("$env:ProgramFiles\glzr.io\Zebar\zebar.exe") + @(Get-Command zebar -ErrorAction SilentlyContinue | ForEach-Object Source) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $zebarExe) { $missing += 'Zebar:  winget install glzr-io.zebar' }
$glazeConfig = Join-Path $env:USERPROFILE '.glzr\glazewm\config.yaml'
if (-not $SkipGlazeConfig -and -not (Test-Path $glazeConfig)) { $missing += "GlazeWM config at $glazeConfig (start GlazeWM once to create it)" }
if ($missing.Count) { $missing | ForEach-Object { Warn "Missing: $_" }; throw 'Install the missing prerequisites, then run install.ps1 again.' }
Note "Pack folder: $PackDir"

# ---------------------------------------------------------------------------------------------
Step 'Build dependencies'
# Pinned NuGet packages for the control center build. Downloaded once, verified, then reused.
$deps = @(
  @{ Id = 'NAudio'; Version = '1.10.0'; Dir = 'naudio'; Sha256 = 'E4A80EED41DAD794695F9C114432DE4667D20BDFA80825AA94D159708CF29217' },
  @{ Id = 'Microsoft.NETFramework.ReferenceAssemblies.net48'; Version = '1.0.3'; Dir = 'refs'; Sha256 = '8A7E348538E7EB91351696911689F49E3D4F63F8BAB517432BBE159B8B1104A2' }
)
foreach ($dep in $deps) {
  $target = Join-Path $repo "control-center\$($dep.Dir)"
  if (Test-Path $target) { Note "$($dep.Id) $($dep.Version): present"; continue }
  $download = Join-Path $env:TEMP "$($dep.Id).$($dep.Version).zip"
  Note "Downloading $($dep.Id) $($dep.Version) from nuget.org"
  [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest -UseBasicParsing "https://www.nuget.org/api/v2/package/$($dep.Id)/$($dep.Version)" -OutFile $download
  $hash = (Get-FileHash $download -Algorithm SHA256).Hash
  if ($hash -ne $dep.Sha256) { Remove-Item $download -Force; throw "Checksum mismatch for $($dep.Id) ($hash). Refusing to use it." }
  Expand-Archive -LiteralPath $download -DestinationPath $target
  Remove-Item $download -Force
}

# ---------------------------------------------------------------------------------------------
Step 'Bridge tokens and install settings'
# Random per-install keys for the local WebSocket bridges (bar <-> helpers). Kept on reinstall so
# the Spicetify extension keeps working; taken from -MigrateFrom on a first install.
New-Item -ItemType Directory -Force $PackDir | Out-Null
$tokensFile = Join-Path $PackDir 'bridge-tokens.json'
if (-not (Test-Path $tokensFile) -and $MigrateFrom -and (Test-Path (Join-Path $MigrateFrom 'bridge-tokens.json'))) { Copy-Item (Join-Path $MigrateFrom 'bridge-tokens.json') $tokensFile }
$tokens = $null
if (Test-Path $tokensFile) { try { $tokens = Get-Content $tokensFile -Raw | ConvertFrom-Json } catch { } }
$hex64 = '^[0-9a-f]{64}$'
if (-not $tokens -or $tokens.center -notmatch $hex64 -or $tokens.spotlight -notmatch $hex64) {
  $rng = New-Object Security.Cryptography.RNGCryptoServiceProvider
  $newToken = { $bytes = New-Object byte[] 32; $rng.GetBytes($bytes); -join ($bytes | ForEach-Object { $_.ToString('x2') }) }
  $tokens = [pscustomobject]@{ center = (& $newToken); spotlight = (& $newToken) }
  Write-Utf8 $tokensFile (ConvertTo-Json $tokens)
  Note 'Generated new bridge tokens'
} else { Note 'Reusing existing bridge tokens' }

if ($VideoTools) {
  $packages = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'
  $hasTool = { param($exe, $filter) [bool](@(Get-Command $exe -ErrorAction SilentlyContinue) + @(Get-ChildItem $packages -Directory -Filter $filter -ErrorAction SilentlyContinue)).Count }
  # yt-dlp's package brings ffmpeg and Deno with it.
  $wanted = @(if (-not (& $hasTool 'yt-dlp.exe' 'yt-dlp.yt-dlp_*')) { 'yt-dlp.yt-dlp' } elseif (-not (& $hasTool 'ffmpeg.exe' '*FFmpeg*')) { 'yt-dlp.FFmpeg' })
  if (-not $wanted.Count) { Note 'Video tools: already installed' }
  elseif (-not (Get-Command winget.exe -ErrorAction SilentlyContinue)) { Warn 'The video tools were not installed: WinGet is missing.' }
  else {
    Step 'Installing video tools'
    & winget.exe install --id $wanted[0] --exact --source winget --accept-source-agreements --accept-package-agreements --silent --disable-interactivity | Out-Host
    if ($LASTEXITCODE -eq 0) { Note 'Video tools installed (yt-dlp, ffmpeg)' }
    else { Warn ("The video tools were not installed (WinGet 0x{0:X8}). /fetchvid, /compress and /record offer to install them when first used." -f $LASTEXITCODE) }
  }
}
if ($Btop -and -not $BtopPath) {
  $installed = @(Get-Command btop4win.exe -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages') -Directory -Filter '*btop4win*' -ErrorAction SilentlyContinue)
  if ($installed.Count) { Note 'btop4win: already installed' }
  elseif (-not (Get-Command winget.exe -ErrorAction SilentlyContinue)) { Warn 'btop4win was not installed: WinGet is missing.' }
  else {
    Step 'Installing btop4win'
    # A portable package: WinGet unpacks it under your user profile, so no administrator approval is needed.
    & winget.exe install --id aristocratos.btop4win --exact --source winget --accept-source-agreements --accept-package-agreements --silent --disable-interactivity | Out-Host
    if ($LASTEXITCODE -eq 0) { Note 'btop4win installed' }
    else { Warn ("btop4win was not installed (WinGet 0x{0:X8}). The CPU and memory widgets open Task Manager instead. To retry, run: winget install --id aristocratos.btop4win --exact" -f $LASTEXITCODE) }
  }
}
if (-not $BtopPath) {
  $candidates = @(Get-Command btop4win.exe, btop4win -ErrorAction SilentlyContinue | ForEach-Object Source) + @(
    "$env:USERPROFILE\Apps\btop4win\btop4win.exe", "$env:LOCALAPPDATA\Programs\btop4win\btop4win.exe",
    "$env:USERPROFILE\scoop\apps\btop4win\current\btop4win.exe")
  $winget = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Packages'
  if (Test-Path $winget) { $candidates += @(Get-ChildItem $winget -Directory -Filter '*btop4win*' | ForEach-Object { Get-ChildItem $_.FullName -Recurse -Filter btop4win.exe -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName }) }
  $BtopPath = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if ($BtopPath) { Note "btop4win: $BtopPath" } else { Note 'btop4win not found: CPU/memory widgets will open Task Manager (pass -BtopPath to change)' }
# btop4win starts in a chosen layout with -p <preset>. The CPU widget opens the CPU graph with the
# process list and the memory widget opens memory with the process list. Presets live in btop.conf
# next to btop4win.exe; they are found by their boxes, so a user's own presets keep working. A
# missing one is appended (btop allows 9) and nothing else in the file changes.
$btopPresets = [ordered]@{ cpu = 0; mem = 0 }
if ($BtopPath) {
  try {
    $btopConf = Join-Path (Split-Path $BtopPath) 'btop.conf'
    $wanted = [ordered]@{ cpu = 'cpu:1:default,proc:0:default'; mem = 'mem:0:default,proc:0:default' }
    $btopDefaults = 'cpu:1:default,proc:0:default cpu:0:default,mem:0:default,net:0:default cpu:0:block,net:0:tty'
    $confText = if (Test-Path -LiteralPath $btopConf) { [IO.File]::ReadAllText($btopConf) } else { '' }
    $presetMatch = [regex]::Match($confText, '(?m)^[ \t]*presets[ \t]*=[ \t]*"([^"]*)"[ \t]*\r?$')
    $entries = [Collections.Generic.List[string]]@(($(if ($presetMatch.Success) { $presetMatch.Groups[1].Value } else { $btopDefaults })) -split '\s+' | Where-Object { $_ })
    $boxes = { param($entry) ((@($entry -split ',' | ForEach-Object { ($_ -split ':')[0].ToLowerInvariant() }) | Sort-Object) -join ',') }
    $changed = $false
    foreach ($view in @($wanted.Keys)) {
      $target = & $boxes $wanted[$view]
      $index = -1; for ($i = 0; $i -lt $entries.Count; $i++) { if ((& $boxes $entries[$i]) -eq $target) { $index = $i; break } }
      if ($index -lt 0 -and $entries.Count -lt 9) { $entries.Add($wanted[$view]); $index = $entries.Count - 1; $changed = $true }
      if ($index -ge 0) { $btopPresets[$view] = $index + 1 }
    }
    if ($changed) {
      $line = 'presets = "' + ($entries -join ' ') + '"'
      if ($presetMatch.Success) { $confText = $confText.Substring(0, $presetMatch.Index) + $line + $confText.Substring($presetMatch.Index + $presetMatch.Length) }
      else { $confText = $confText.TrimEnd() + $(if ($confText.Trim()) { "`r`n`r`n" } else { '' }) + "#* Presets added by Rime: the CPU and memory widgets open btop4win with these.`r`n" + $line + "`r`n" }
      [IO.File]::WriteAllText($btopConf, $confText, (New-Object Text.UTF8Encoding $false))
      Note "btop4win: added Rime's presets to $btopConf"
    }
    Note ("btop4win presets: CPU widget {0}, memory widget {1}" -f $btopPresets.cpu, $btopPresets.mem)
  } catch { Warn "Could not set up btop4win presets; the widgets open btop's full view: $($_.Exception.Message)" }
}
# The bar's browser media player follows the default browser (name, media-session ID and icon).
. (Join-Path $repo 'scripts\default-browser.ps1')
$browser = $null
try { $browser = Get-RimeDefaultBrowser } catch { Warn "Could not detect the default browser: $($_.Exception.Message)" }
if ($browser) {
  Note "Default browser: $($browser.name)"
  Write-Utf8 (Join-Path $PackDir 'default-browser.json') (ConvertTo-Json ([pscustomobject]@{ name = $browser.name; appId = $browser.appId; exe = $browser.exe; process = $browser.process }))
} else { Note 'Default browser not detected: the browser player uses Helium' }
$jsString = { param($value) '"' + ([string]$value).Replace('\', '\\').Replace('"', '\"') + '"' }
Write-Utf8 (Join-Path $repo 'src\lib\install-config.generated.ts') @"
// Generated by install.ps1 for this machine. Do not edit or commit.
export const bridgeTokens = { center: $(& $jsString $tokens.center), spotlight: $(& $jsString $tokens.spotlight) };
export const btopPath = $(& $jsString $BtopPath);
export const btopPresets = { cpu: $([int]$btopPresets.cpu), mem: $([int]$btopPresets.mem) };
export const defaultBrowser = { name: $(& $jsString $(if ($browser) { $browser.name } else { 'Helium' })), sessionPattern: $(& $jsString $(if ($browser) { $browser.sessionPattern } else { '^helium(?:\.|!|$)' })), icon: $(& $jsString $(if ($browser) { $browser.icon } else { '' })) };
// The daily-note quick action opens this folder's notes, so it shows only where the folder exists.
export const reflectionNotes = $(if (Test-Path (Join-Path $env:USERPROFILE 'Repos\ObsidianBackup\Reflection')) { 'true' } else { 'false' });
"@

# ---------------------------------------------------------------------------------------------
Step 'Building the bar'
Push-Location $repo
try {
  if (-not (Test-Path 'node_modules')) { Note 'npm ci'; Invoke-Native 'npm ci failed' { npm.cmd ci --no-audit --no-fund } }
  Invoke-Native 'Bar build failed' { npm.cmd run build:glazewm --silent -- --configLoader runner }
} finally { Pop-Location }

Step 'Building the helpers'
# The .NET Framework compiler stamps every build differently, and Smart App Control judges unsigned
# programs per build, so a needless rebuild can turn an allowed helper into a blocked one. Rebuild a
# helper only when its sources change (or with -Rebuild).
foreach ($helper in @(@{dir='control-center';exe='RimeControlCenter.exe'}, @{dir='spotlight';exe='RimeSpotlight.exe'}, @{dir='workspace-indicator';exe='RimeWorkspaceIndicator.exe'}, @{dir='runtime';exe='RimeRuntime.exe'})) {
  $folder = Join-Path $repo $helper.dir
  $sources = @(Get-ChildItem $folder -File | Where-Object { $_.Extension -in '.cs', '.ps1', '.xaml' }) + @(Get-ChildItem (Join-Path $repo 'shared') -Filter *.cs -File)
  $sourceStamp = ($sources | Sort-Object FullName | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash }) -join ''
  $stampFile = Join-Path $folder '.build-stamp'
  if (-not $Rebuild -and (Test-Path (Join-Path $folder $helper.exe)) -and (Test-Path $stampFile) -and (Get-Content $stampFile -Raw).Trim() -eq $sourceStamp) { Note "$($helper.dir): unchanged, keeping the existing build"; continue }
  Note "$($helper.dir)\build.ps1"
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $folder 'build.ps1')
  if ($LASTEXITCODE) { throw "$($helper.dir)\build.ps1 failed" }
  Write-Utf8 $stampFile $sourceStamp
}

# ---------------------------------------------------------------------------------------------
Step 'Installing'
Stop-RimeLegacyHelpers
# Helpers are single-instance (named mutexes, fixed ports), so stop any running copy first,
# including one started from an older pack folder.
Get-Process RimeRuntime -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force; $_.WaitForExit() }
Get-Process RimeControlCenter, RimeSpotlight, RimeWorkspaceIndicator -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.Id -Force; $_.WaitForExit() }
Start-Sleep -Milliseconds 500
Copy-RimeLegacySettings $MigrateFrom $PackDir
Copy-RimeLegacyProfile

$live = Join-Path $PackDir 'dist\glazewm'
if (Test-Path $live) {
  $backup = Join-Path $BackupDir "bar-installs\rime-before-install-$stamp"
  New-Item -ItemType Directory -Force $backup | Out-Null
  Copy-Item $live (Join-Path $backup 'glazewm') -Recurse
  if (Test-Path (Join-Path $PackDir 'zpack.json')) { Copy-Item (Join-Path $PackDir 'zpack.json') $backup }
  Note "Backed up the previous bar to $backup"
}
# Bar files: copy the new build, then drop anything it no longer has (old hashed bundles).
$built = Join-Path $repo 'dist\glazewm'
New-Item -ItemType Directory -Force $live | Out-Null
Copy-Item (Join-Path $built '*') $live -Recurse -Force
Get-ChildItem $live -Recurse -File | Where-Object { $_.Name -ne 'rice-widgets.json' -and -not (Test-Path (Join-Path $built $_.FullName.Substring($live.Length + 1))) } | Remove-Item -Force
Get-ChildItem $live -Recurse -Directory | Sort-Object FullName -Descending | Where-Object { -not (Get-ChildItem $_.FullName -Force) } | Remove-Item -Force

# Helpers, their assets and scripts.
$files = @{
  'runtime\RimeRuntime.exe' = 'RimeRuntime.exe'
  'control-center\RimeControlCenter.exe' = 'RimeControlCenter.exe'; 'control-center\NAudio.dll' = 'NAudio.dll'
  'control-center\control-center-styles.xaml' = 'control-center-styles.xaml'
  'spotlight\RimeSpotlight.exe' = 'RimeSpotlight.exe'; 'spotlight\launch-apps.ps1' = 'launch-apps.ps1'
  'workspace-indicator\RimeWorkspaceIndicator.exe' = 'RimeWorkspaceIndicator.exe'
  'open-player.ps1' = 'open-player.ps1'
}
foreach ($entry in $files.GetEnumerator()) { Copy-Item (Join-Path $repo $entry.Key) (Join-Path $PackDir $entry.Value) -Force }
# The control center now writes GlazeWM's workspace config itself; the old script is no longer used.
Remove-Item (Join-Path $PackDir 'workspace-rules.ps1') -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force (Join-Path $PackDir 'Fonts') | Out-Null
Copy-Item (Join-Path $repo 'control-center\Fonts\*') (Join-Path $PackDir 'Fonts') -Force

# User settings: keep existing ones, take them from -MigrateFrom, else install the defaults.
# workspaces.json replaced workspace-apps.json: carry an older install's app list into the new
# format (labels and monitors start from the defaults), and keep the old file as .migrated.
$oldApps = Join-Path $PackDir 'workspace-apps.json'
if (-not (Test-Path (Join-Path $PackDir 'workspaces.json')) -and (Test-Path $oldApps)) {
  $legacy = @((Get-Content $oldApps -Raw | ConvertFrom-Json) | ForEach-Object { $_ })
  $model = Get-Content (Join-Path $repo 'workspaces.json') -Raw | ConvertFrom-Json
  foreach ($ws in $model.workspaces) {
    $apps = @($legacy | Where-Object { [string]$_.workspace -eq [string]$ws.name } | ForEach-Object {
      $app = [ordered]@{ id = $_.id; catalogPattern = $_.catalogPattern; processPattern = $_.processPattern }
      if ($_.titlePattern) { $app.titlePattern = $_.titlePattern }
      [pscustomobject]$app
    })
    $ws | Add-Member -NotePropertyName apps -NotePropertyValue $apps -Force
  }
  Write-Utf8 (Join-Path $PackDir 'workspaces.json') (ConvertTo-Json $model -Depth 6)
  Move-Item $oldApps "$oldApps.migrated" -Force
  Note 'Migrated workspace-apps.json into workspaces.json'
}
. (Join-Path $repo 'scripts\workspace-defaults.ps1')
$startApps = @(Get-StartApps)
# Your Rime settings. An update never overwrites them: the bar and helpers fill in defaults for any
# setting a file does not have, so new features work with old files. Each update first saves a
# snapshot of them (the 10 newest are kept); -ResetSettings swaps them for this version's defaults.
$settings = @{
  'bar-appearance.json' = 'presets\appearance.json'
  'workspaces.json' = 'workspaces.json'
  'rice-widgets.json' = 'public\rice-widgets.json'; 'control-center-layout.json' = 'control-center\control-center-layout.json'
  'launch-apps.json' = 'spotlight\launch-apps.json'; 'focus-mode.json' = 'control-center\focus-mode.json'
  'wallpapers.json' = 'wallpapers.json'
  'indicator-keys.json' = 'indicator-keys.json'
  'glaze-exclusions.json' = 'control-center\glaze-exclusions.json'
  'section-order.json' = 'control-center\section-order.json'
  'spotlight-settings.json' = 'spotlight\default-settings.json'
}
$existingSettings = @($settings.Keys | Where-Object { Test-Path (Join-Path $PackDir $_) })
if ($existingSettings.Count) {
  $snapshots = Join-Path $BackupDir 'rime-settings\snapshots'
  $snapshot = Join-Path $snapshots $stamp
  New-Item -ItemType Directory -Force $snapshot | Out-Null
  foreach ($name in $existingSettings) { Copy-Item (Join-Path $PackDir $name) (Join-Path $snapshot $name) -Force }
  Get-ChildItem $snapshots -Directory | Sort-Object Name -Descending | Select-Object -Skip 10 | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
  Note "Saved your settings: $snapshot"
  if ($ResetSettings) {
    foreach ($name in $existingSettings) { Remove-Item (Join-Path $PackDir $name) -Force }
    Note 'Reset settings to this version''s defaults (your previous settings are in the snapshot above)'
  }
}
# Earlier installers wrote an empty workspace layout. If it was never customized, replace it with the
# app categories (backed up first); a layout someone edited is always kept.
$workspacesFile = Join-Path $PackDir 'workspaces.json'
if ($CleanDefaults -and (Test-Path $workspacesFile) -and (Test-RimeNeutralWorkspaces $workspacesFile)) {
  $saved = Join-Path $BackupDir "rime-settings\workspaces-before-categories-$stamp.json"
  New-Item -ItemType Directory -Force (Split-Path $saved) | Out-Null
  Copy-Item $workspacesFile $saved; Remove-Item $workspacesFile
  Note "Replacing the empty workspace layout with app categories (backup: $saved)"
}
# The same for the bar layout and appearance v0.1 installed: replaced only while they are exactly as shipped.
if ($CleanDefaults) {
  foreach ($name in 'rice-widgets.json', 'bar-appearance.json') {
    $file = Join-Path $PackDir $name
    if (-not (Test-RimeEarlierDefault $file $name)) { continue }
    $saved = Join-Path $BackupDir "rime-settings\earlier-defaults-$stamp\$name"
    New-Item -ItemType Directory -Force (Split-Path $saved) | Out-Null
    Copy-Item $file $saved; Remove-Item $file
    Note "Replacing v0.1's unchanged $name with this version's defaults (backup: $saved)"
  }
}
foreach ($entry in $settings.GetEnumerator()) {
  $dest = Join-Path $PackDir $entry.Key
  if (Test-Path $dest) { continue }
  if ($CleanDefaults -and -not $MigrateFrom) {
    if ($entry.Key -eq 'workspaces.json') {
      $categories = New-RimeWorkspaceDefaults $startApps $browser
      Write-Utf8 $dest (ConvertTo-Json $categories -Depth 6)
      Note "Workspaces: $((@($categories.workspaces) | Where-Object { @($_.apps).Count } | ForEach-Object { "$($_.name) $($_.label) ($((@($_.apps) | ForEach-Object id) -join ', '))" }) -join '; ')"
      continue
    }
    if ($entry.Key -eq 'launch-apps.json') { Write-Utf8 $dest '{"apps":[]}'; continue }
    if ($entry.Key -eq 'wallpapers.json') { Write-Utf8 $dest '{"folder":"presets/wallpapers"}'; continue }
  }
  $old = if ($MigrateFrom) { Join-Path $MigrateFrom $entry.Key } else { $null }
  if ($old -and (Test-Path $old)) { Copy-Item $old $dest; Note "Migrated $($entry.Key)" } else { Copy-Item (Join-Path $repo $entry.Value) $dest }
}
Copy-Item (Join-Path $PackDir 'rice-widgets.json') (Join-Path $live 'rice-widgets.json') -Force

# Copy bundled wallpaper categories without overwriting user-edited installed images.
$presetSource=Join-Path $repo 'presets\wallpapers'
if(Test-Path -LiteralPath $presetSource){
  $presetSource=[IO.Path]::GetFullPath($presetSource)
  foreach($image in Get-ChildItem -LiteralPath $presetSource -Recurse -File){
    $relative=$image.FullName.Substring($presetSource.Length).TrimStart('\')
    $destination=Join-Path (Join-Path $PackDir 'presets\wallpapers') $relative
    if(-not (Test-Path -LiteralPath $destination)){New-Item -ItemType Directory -Force (Split-Path $destination) | Out-Null;Copy-Item -LiteralPath $image.FullName -Destination $destination}
  }
}

# Spotlight's app catalog comes from the Windows Start menu (no arbitrary commands).
$shellCatalog = New-Object -ComObject Shell.Application
$appFolder = $shellCatalog.Namespace('shell:AppsFolder')
$apps = @(Get-StartApps | Sort-Object Name, AppID -Unique | ForEach-Object {
  $target = ''; try { $item = $appFolder.ParseName($_.AppID); if ($item) { $target = [string]$item.ExtendedProperty('System.Link.TargetParsingPath') } } catch {}
  [pscustomobject]@{ Name=$_.Name; AppID=$_.AppID; Executable=$target }
})
Write-Utf8 (Join-Path $PackDir 'spotlight-apps.json') (ConvertTo-Json -InputObject $apps -Depth 3)
Note "Spotlight catalog: $($apps.Count) apps"

# zpack.json with shell privileges for this install path only (case-insensitive path match).
# Escape only regex metacharacters: .NET's Regex.Escape also escapes spaces, which Zebar's Rust
# regex engine rejects (and Zebar silently ignores a privilege whose pattern fails to compile).
$escape = { param($text) -join ([string]$text).ToCharArray().ForEach({ if ('\^$.*+?()[]{}|'.Contains([string]$_)) { '\' + $_ } else { [string]$_ } }) }
$scriptArgs = '^(?i)' + (& $escape '-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File ')
$pack = Get-Content (Join-Path $repo 'zpack.json') -Raw | ConvertFrom-Json
$widget = $pack.widgets | Where-Object name -eq 'glazewm'
$guiScale=100
try{$savedAppearance=Get-Content (Join-Path $PackDir 'bar-appearance.json') -Raw|ConvertFrom-Json;if($savedAppearance.guiScale -is [ValueType]){$guiScale=[Math]::Round([Math]::Max(75,[Math]::Min(125,[int]$savedAppearance.guiScale))/5,[MidpointRounding]::AwayFromZero)*5}}catch{}
$look=if($savedAppearance){[string]$savedAppearance.barLook}else{''} # styles differ in height; a notch has no top margin
$barHeight=[Math]::Round($(switch($look){'islands'{42}'notch'{44}default{50}})*$guiScale/100,[MidpointRounding]::AwayFromZero)
# A floating bar's top margin is part of its window (AppearanceSettings.BarHeight).
if($look -ne 'notch' -and ($look -eq 'islands' -or ($savedAppearance -and $savedAppearance.barStyle -eq 'floating'))){$barHeight+=if($savedAppearance.barMarginTop -is [ValueType]){[Math]::Max(0,[Math]::Min(32,[int]$savedAppearance.barMarginTop))}else{6}}
foreach($preset in $widget.presets){if($preset.name -eq 'default'){$preset.height="$($barHeight)px"}}

$widget.privileges.shellCommands = @(
  [pscustomobject]@{ program = 'ipconfig.exe'; argsRegex = '^$' },
  [pscustomobject]@{ program = 'powershell.exe'; argsRegex = $scriptArgs + (& $escape (Join-Path $PackDir 'open-player.ps1')) + ' -Player (spotify|helium)$' }
)
Write-Utf8 (Join-Path $PackDir 'zpack.json') (ConvertTo-Json $pack -Depth 20)
if (Test-Path (Join-Path $repo 'resources')) { New-Item -ItemType Directory -Force (Join-Path $PackDir 'resources') | Out-Null; Copy-Item (Join-Path $repo 'resources\*') (Join-Path $PackDir 'resources') -Recurse -Force }
if (Test-Path (Join-Path $repo 'integrations\discord\sync-material.ps1')) {
  $discordDir=Join-Path $PackDir 'integrations\discord'
  New-Item -ItemType Directory -Force $discordDir | Out-Null
  Copy-Item -LiteralPath (Join-Path $repo 'integrations\discord\sync-material.ps1') -Destination $discordDir -Force
}

# ---------------------------------------------------------------------------------------------
if ($SkipGlazeConfig) { Step 'Skipping GlazeWM config (-SkipGlazeConfig)' } else {
  Step 'GlazeWM config'
  $original = [IO.File]::ReadAllText($glazeConfig)
  $config = Convert-RimeLegacyConfig $original
  $q = { param($path) $p = $path.Replace("'", "''"); if ($p -match '\s') { '"' + $p + '"' } else { $p } }
  $runtimeCmd = 'shell-exec ' + (& $q (Join-Path $PackDir 'RimeRuntime.exe'))
  $spotlightCmd = 'shell-exec ' + (& $q (Join-Path $PackDir 'RimeSpotlight.exe'))
  $indicatorCmd = 'shell-exec ' + (& $q (Join-Path $PackDir 'RimeWorkspaceIndicator.exe'))
  # Re-point entries from an older install at this one.
  $config = [regex]::Replace($config, "shell-exec (`"[^`"]*|[^'`"\s,\]]*)RimeSpotlight\.exe`"?", { param($m) $spotlightCmd })
  $config = [regex]::Replace($config, "shell-exec (`"[^`"]*|[^'`"\s,\]]*)RimeWorkspaceIndicator\.exe`"?", { param($m) $indicatorCmd })
  $config = [regex]::Replace($config, "shell-exec (`"[^`"]*|[^'`"\s,\]]*)RimeRuntime\.exe`"?", { param($m) $runtimeCmd })
  $added = @()
  # Start the helpers with GlazeWM, and stop them when it exits.
  $startup = [regex]::Match($config, '(?m)^(\s*startup_commands:\s*\[)(.*)\]\s*$')
  if ($startup.Success) {
    $items = $startup.Groups[2].Value
    $extra = @(); if ($items -notmatch 'RimeRuntime\.exe') { $extra += "'$runtimeCmd'" }; if ($items -notmatch 'RimeSpotlight\.exe') { $extra += "'$spotlightCmd --background'" }; if ($items -notmatch 'RimeWorkspaceIndicator\.exe') { $extra += "'$indicatorCmd'" }
    if ($items -notmatch 'shell-exec zebar') { $extra += "'shell-exec zebar'" }
    if ($extra.Count) { $config = $config.Remove($startup.Groups[2].Index, 0).Insert($startup.Groups[2].Index, (($extra -join ', ') + $(if ($items.Trim()) { ', ' } else { '' }))); $added += 'startup commands' }
  } else { Warn 'startup_commands not found as a [..] list; add the helper start commands from the README by hand.' }
  $shutdown = [regex]::Match($config, '(?m)^(\s*shutdown_commands:\s*\[)(.*)\]\s*$')
  if ($shutdown.Success) {
    $items = $shutdown.Groups[2].Value; $extra = @()
    foreach ($name in 'RimeSpotlight', 'RimeWorkspaceIndicator', 'RimeControlCenter') { if ($items -notmatch "taskkill /IM $name\.exe") { $extra += "'shell-exec taskkill /IM $name.exe /F'" } }
    if ($extra.Count) { $config = $config.Insert($shutdown.Groups[2].Index, (($extra -join ', ') + $(if ($items.Trim()) { ', ' } else { '' }))); $added += 'shutdown commands' }
  } else { Warn 'shutdown_commands not found as a [..] list; add the helper stop commands from the README by hand.' }
  # Replace only Rime's owned game block; leave user-added exceptions intact.
  . (Join-Path $repo 'scripts\game-rules.ps1')
  $gameConfig=Set-RimeGameWindowRules $config (Get-Content (Join-Path $repo 'resources\game-window-rules.yaml') -Raw)
  if($gameConfig -ne $config){$config=$gameConfig;$added+='floating game workspace rules'}
  # Capture overlays position themselves and must never be tiled or styled by GlazeWM.
  if ($config -notmatch "window_process:\s*\{\s*equals:\s*'Lightshot'\s*\}") {
    $rules = [regex]::Match($config, '(?m)^window_rules:\s*\r?\n')
    if ($rules.Success) {
      $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
      $config = $config.Insert($rules.Index + $rules.Length, "  # Lightshot capture overlay (install.ps1)$nl  - commands: ['ignore']$nl    match:$nl      - window_process: { equals: 'Lightshot' }$nl")
      $added += 'Lightshot ignore rule'
    }
  }
  # GlazeWM must not tile the bar's helper windows.
  $ignored = { param($name) $config -match "equals: '$name'" }
  if (-not $config.Contains('# rime helper windows') -and -not ((& $ignored 'RimeControlCenter') -and (& $ignored 'RimeSpotlight') -and (& $ignored 'RimeWorkspaceIndicator'))) {
    $rules = [regex]::Match($config, '(?m)^window_rules:\s*\r?\n')
    if ($rules.Success) {
      $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
      $block = "  # rime helper windows (install.ps1)$nl  - commands: ['ignore']$nl    match:$nl      - window_process: { regex: '^(RimeSpotlight|RimeControlCenter|RimeWorkspaceIndicator)$' }$nl"
      $config = $config.Insert($rules.Index + $rules.Length, $block); $added += 'ignore rule'
    } else { Warn 'window_rules: not found; add the ignore rule from the README by hand.' }
  }
  $spotlightEnabled = $true
  $spotlightSettings = Join-Path $PackDir 'spotlight-settings.json'
  if(Test-Path $spotlightSettings){try{$savedSpotlight=Get-Content $spotlightSettings -Raw|ConvertFrom-Json;if($savedSpotlight.shortcutEnabled -is [bool]){$spotlightEnabled=$savedSpotlight.shortcutEnabled}}catch{}}
  if(-not $spotlightEnabled){$config=[regex]::Replace($config,'(?im)^(?:  # (?:rime floating Spotlight \(install\.ps1\)|(?:Nord|Rime) Spotlight floating search)\r?\n)?  - commands: \[''[^\r\n]*RimeSpotlight\.exe[^\r\n]*''\]\r?\n    bindings: \[''(?:ctrl|control)\+space''\][ \t]*(?:\r?\n|$)','')}
  # Ctrl+Space opens floating Spotlight, unless that shortcut is already taken.
  if ($spotlightEnabled -and $config -notmatch 'RimeSpotlight\.exe"?''\]\s*\r?\n\s*bindings') {
    if ($config -match "(?i)'(ctrl|control)\+space'") { Warn 'Ctrl+Space is already bound; not adding the Spotlight shortcut.' }
    else {
      $keys = [regex]::Match($config, '(?m)^keybindings:\s*\r?\n')
      if ($keys.Success) {
        $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
        $config = $config.Insert($keys.Index + $keys.Length, "  # rime floating Spotlight (install.ps1)$nl  - commands: ['$spotlightCmd']$nl    bindings: ['ctrl+space']$nl"); $added += 'Ctrl+Space shortcut'
      }
    }
  }
  # Alt+[ / Alt+] cycle through every configured workspace, including empty ones.
  # Keep this as an owned, idempotent block so reinstalling never duplicates the binds.
  $keys = [regex]::Match($config, '(?m)^keybindings:[ \t]*\r?\n')
  if ($keys.Success) {
    $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
    $beforeCycling = $config
    $config = [regex]::Replace($config, '(?ms)^  # BEGIN RIME WORKSPACE CYCLING\r?\n.*?^  # END RIME WORKSPACE CYCLING(?:\r?\n)?', '')
    $keys = [regex]::Match($config, '(?m)^keybindings:[ \t]*\r?\n')
    $cycling = (Get-Content (Join-Path $repo 'resources\workspace-cycle-keybindings.yaml') -Raw).TrimEnd().Replace("`r`n", "`n").Replace("`n", $nl) + $nl
    $config = $config.Insert($keys.Index + $keys.Length, $cycling)
    if ($config -ne $beforeCycling) { $added += 'Alt+[ / Alt+] workspace cycling' }
  }
  # Alt+Shift+Enter opens File Explorer, beside GlazeWM's Alt+Enter terminal. Added once; never
  # replaces a binding the user already has on that key.
  $keys = [regex]::Match($config, '(?m)^keybindings:[ \t]*\r?\n')
  if ($keys.Success -and $config -notmatch "(?mi)^[ \t]+bindings:.*['""]alt\+shift\+enter['""]") {
    $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
    $config = $config.Insert($keys.Index + $keys.Length, "  # rime File Explorer (install.ps1)$nl  - commands: ['shell-exec explorer']$nl    bindings: ['alt+shift+enter']$nl"); $added += 'Alt+Shift+Enter File Explorer'
  }
  # GlazeWM's own keybindings stop at workspace 9. Give Rime's workspace 0 the same two: Alt+0 shows
  # it, Alt+Shift+0 moves the focused window there. Never replaces a binding already on either key.
  $hasZero = $false
  try { $hasZero = @((Get-Content $workspacesFile -Raw | ConvertFrom-Json).workspaces | Where-Object { $_.name -eq '0' }).Count -gt 0 } catch {}
  if ($hasZero) {
    foreach ($bind in @(@('alt+shift+0', "'move --workspace 0', 'focus --workspace 0'"), @('alt+0', "'focus --workspace 0'"))) {
      $keys = [regex]::Match($config, '(?m)^keybindings:[ \t]*\r?\n')
      if (-not $keys.Success -or $config -match "(?mi)^[ \t]+bindings:.*['""]$([regex]::Escape($bind[0]))['""]") { continue }
      $nl = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
      $config = $config.Insert($keys.Index + $keys.Length, "  # rime workspace 0 (install.ps1)$nl  - commands: [$($bind[1])]$nl    bindings: ['$($bind[0])']$nl"); $added += "$($bind[0]) for workspace 0"
    }
  }
  # GlazeWM's default 60px top gap leaves room for a bar that does not reserve screen space. Rime's
  # bar reserves its own height, so that default doubles the space below the bar. While it is still
  # there, use Rime's 12px gap at every edge. Side gaps someone changed from GlazeWM's 20px are kept,
  # and the top then matches them. Control Center edits both.
  $outer = [regex]::Match($config, "(?m)^[ \t]+outer_gap:[ \t]*\r?\n((?:[ \t]+(?:#.*|\w+:.*)\r?\n?)+)")
  if ($outer.Success) {
    $block = $outer.Groups[1]
    $top = [regex]::Match($block.Value, "(?m)^([ \t]+top:[ \t]*)'60px'")
    $side = [regex]::Match($block.Value, "(?m)^[ \t]+left:[ \t]*'(\d+)px'")
    if ($top.Success) {
      $gap = if ($side.Success -and [int]$side.Groups[1].Value -ne 20) { [int]$side.Groups[1].Value } else { 12 }
      $edges = [regex]::Replace($block.Value, "(?m)^([ \t]+(?:left|right|bottom):[ \t]*)'20px'", "`$1'12px'")
      $edges = [regex]::Replace($edges, "(?m)^([ \t]+top:[ \t]*)'60px'", "`${1}'$($gap)px'")
      $config = $config.Remove($block.Index, $block.Length).Insert($block.Index, $edges)
      $added += "window gaps at the screen edges ($($gap)px on top; the bar reserves its own space)"
    }
  }
  if ($config -ne $original) {
    $saved = Join-Path $BackupDir "glazewm-configs\config-before-rime-$stamp.yaml"
    New-Item -ItemType Directory -Force (Split-Path $saved) | Out-Null
    Copy-Item $glazeConfig $saved
    Write-Utf8 $glazeConfig $config
    Note "Updated: $(if ($added.Count) { $added -join ', ' } else { 'helper paths' }) (backup: $saved)"
    if (Get-Process glazewm -ErrorAction SilentlyContinue) {
      $result = & $glazeCli command wm-reload-config | ConvertFrom-Json
      if (-not $result.success) { Write-Utf8 $glazeConfig $original; & $glazeCli command wm-reload-config | Out-Null; throw "GlazeWM rejected the config, restored the original: $($result.error)" }
    }
  } else { Note 'Already configured' }
}

# ---------------------------------------------------------------------------------------------
Step 'Session recovery'
Write-Utf8 (Join-Path $PackDir 'runtime-zebar.txt') $zebarExe
# GlazeWM owns startup so every helper runs in the same session and privilege context.
# Remove only our previous early-logon entry; it could start Zebar without the manager.
try {
  Remove-RimeLegacyStartup
  $identity=[Security.Principal.WindowsIdentity]::GetCurrent()
  $taskName='Rime Logon - '+$identity.User.Value
  $task=Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
  if ($task -and @($task.Actions | Where-Object { [IO.Path]::GetFileName($_.Execute) -eq 'RimeRuntime.exe' }).Count) {
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction Stop
  }
  $shortcutPath=Join-Path ([Environment]::GetFolderPath('Startup')) 'Rime Runtime.lnk'
  if (Test-Path -LiteralPath $shortcutPath) {
    $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
    if ([IO.Path]::GetFileName($shortcut.TargetPath) -eq 'RimeRuntime.exe') { Remove-Item -LiteralPath $shortcutPath -ErrorAction Stop }
  }
  Note 'Recovery starts with GlazeWM; removed the obsolete early-logon launcher'
} catch { Warn "Could not remove the obsolete Rime runtime startup entry: $($_.Exception.Message)" }

if ($Windhawk) {
  $windhawkExe = @("$env:ProgramFiles\Windhawk\windhawk.exe", "${env:ProgramFiles(x86)}\Windhawk\windhawk.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
  if ($windhawkExe) { Note "Windhawk: already installed ($windhawkExe)" }
  elseif (-not (Get-Command winget.exe -ErrorAction SilentlyContinue)) { Warn 'Windhawk was not installed: WinGet is missing.' }
  else {
    Step 'Installing Windhawk'
    # Windhawk installs for all users, so Windows asks for administrator approval.
    & winget.exe install --id RamenSoftware.Windhawk --exact --source winget --accept-source-agreements --accept-package-agreements --silent --disable-interactivity | Out-Host
    if ($LASTEXITCODE -eq 0) { Note 'Windhawk installed. Open it from the Start menu to browse and install mods.' }
    else { Warn ("Windhawk was not installed (WinGet 0x{0:X8}). If Windows asked for approval and it was declined, run setup again, or run: winget install --id RamenSoftware.Windhawk --exact" -f $LASTEXITCODE) }
  }
}

# The notification companion is a packaged app, so a new Rime version does not reach it by itself.
# When it is installed and this release changed its sources, rebuild it, but only if Windows already
# trusts its certificate (no administrator prompt). Unchanged sources are left alone.
$companionFile = Join-Path $PackDir 'notification-companion.json'
$companionSources = @('RimeNotificationListener.cs', 'AppxManifest.xml', 'build.ps1', 'install.ps1') | ForEach-Object { Join-Path $repo "notifications\$_" } | Where-Object { Test-Path -LiteralPath $_ }
$companionHash = (-join ($companionSources | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash }))
$companionHash = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::ASCII.GetBytes($companionHash))).Replace('-', '')
if (-not $Notifications) {
  $companion = $null; try { $companion = Get-AppxPackage -Name 'NordRice.Notifications' -ErrorAction Stop | Select-Object -First 1 } catch {}
  if ($companion) {
    $recorded = $null; try { $recorded = (Get-Content -LiteralPath $companionFile -Raw | ConvertFrom-Json).sourceHash } catch {}
    $trusted = @(Get-ChildItem Cert:\LocalMachine\TrustedPeople -ErrorAction SilentlyContinue | Where-Object { $_.Subject -eq 'CN=NordRice Notifications (local)' }).Count -gt 0
    if ($recorded -eq $companionHash) { Note 'Notification companion is up to date' }
    elseif ($trusted) { Note 'This release updates the notification companion; rebuilding it'; $Notifications = $true }
    else { Warn 'This release updates the notification companion. Run setup with Windows notifications turned on to update it.' }
  }
}
if ($Notifications) { try {
  # Packaging needs makeappx/signtool. Use an installed Windows SDK, else Microsoft's pinned
  # SDK BuildTools NuGet package (about 21 MB, no administrator rights), verified like the other build dependencies.
  $sdkBin = $null
  if (-not (Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue | Select-Object -First 1)) {
    $toolsVersion = '10.0.28000.3231'; $toolsHash = '8A4264AE5B6294FBE74718F954FE276A5EE88C0DF2B2483A6E5F53CE2BE963D0'
    $toolsDir = Join-Path $env:LOCALAPPDATA "Rime\tools\sdk-buildtools-$toolsVersion"
    if (-not (Test-Path (Join-Path $toolsDir 'makeappx.exe'))) {
      Step 'Windows app packaging tools'
      $download = Join-Path $env:TEMP "Microsoft.Windows.SDK.BuildTools.$toolsVersion.zip"
      [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
      Note "Downloading Microsoft.Windows.SDK.BuildTools $toolsVersion from nuget.org"
      Invoke-WebRequest -UseBasicParsing "https://www.nuget.org/api/v2/package/Microsoft.Windows.SDK.BuildTools/$toolsVersion" -OutFile $download
      $hash = (Get-FileHash $download -Algorithm SHA256).Hash
      if ($hash -ne $toolsHash) { Remove-Item $download -Force; throw "Checksum mismatch for the Windows SDK BuildTools package ($hash). Refusing to use it." }
      # Keep only the x64 tools.
      Add-Type -AssemblyName System.IO.Compression.FileSystem
      New-Item -ItemType Directory -Force $toolsDir | Out-Null
      $zip = [IO.Compression.ZipFile]::OpenRead($download)
      try { foreach ($entry in $zip.Entries) { if ($entry.FullName -match '^bin/[^/]+/x64/([^/]+)$') { [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $toolsDir $Matches[1]), $true) } } } finally { $zip.Dispose(); Remove-Item $download -Force }
      if (-not (Test-Path (Join-Path $toolsDir 'makeappx.exe'))) { throw 'The Windows SDK BuildTools package did not contain makeappx.exe.' }
    }
    $sdkBin = $toolsDir
  }
  & (Join-Path $repo 'notifications\install.ps1') -PackDir $PackDir -SdkBin $sdkBin
  # Remember which sources were packaged, so later updates rebuild only when they change.
  $record = Get-Content -LiteralPath $companionFile -Raw | ConvertFrom-Json
  $record | Add-Member -NotePropertyName sourceHash -NotePropertyValue $companionHash -Force
  Write-Utf8 $companionFile (ConvertTo-Json $record)
  } catch { Warn "Windows notification companion was not installed: $($_.Exception.Message). The bar and local inbox will still start." } }

Step 'Zebar startup' 
$zebarSettings = Join-Path $env:USERPROFILE '.glzr\zebar\settings.json'
$zs = if (Test-Path $zebarSettings) { Get-Content $zebarSettings -Raw | ConvertFrom-Json } else { [pscustomobject]@{ startupConfigs = @() } }
if (-not $zs.PSObject.Properties['startupConfigs']) { $zs | Add-Member startupConfigs @() }
# Zebar's bundled starter bars sit hidden under Rime's bar but still cost a full WebView2 environment.
$starter = @($zs.startupConfigs | Where-Object { $_.pack -eq 'glzr-io.starter' })
$others = @($zs.startupConfigs | Where-Object { $_.pack -ne $pack.name -and $_.pack -ne 'glzr-io.starter' -and -not ($_.pack -in 'nord-rice','nord','quangbhdang.nord' -and $_.widget -eq 'glazewm') })
$replaced = @($zs.startupConfigs).Count - $others.Count - $starter.Count
if ($starter.Count) { Note "Stopped Zebar's starter bar ($(($starter | ForEach-Object { $_.widget }) -join ', ')); it was hidden under Rime's bar" }
$zs.startupConfigs = @($others) + @([pscustomobject]@{ pack = $pack.name; widget = 'glazewm'; preset = 'default' })
if (Test-Path $zebarSettings) { New-Item -ItemType Directory -Force (Join-Path $BackupDir 'zebar-configs') | Out-Null; Copy-Item $zebarSettings (Join-Path $BackupDir "zebar-configs\settings-before-rime-$stamp.json") }
Write-Utf8 $zebarSettings (ConvertTo-Json $zs -Depth 10)
Note "Zebar starts $($pack.name)/glazewm$(if ($replaced) { " (replaced $replaced older Rime bar entry)" })"
if (@($others).Count) { Note "Other startup widgets kept: $(($others | ForEach-Object { "$($_.pack)/$($_.widget)" }) -join ', ')" }

# ---------------------------------------------------------------------------------------------
$extension = Join-Path $env:APPDATA 'spicetify\Extensions\rime-media-link.js'
$linkScript = (Get-Content (Join-Path $repo 'control-center\rime-media-link.js') -Raw).Replace('__RIME_CENTER_TOKEN__', $tokens.center)
$legacyExtension=Join-Path $env:APPDATA 'spicetify\Extensions\nord-media-link.js'
# Spotify updates itself and can outgrow Spicetify: Spotify 1.3 moved to rspack, which Spicetify before
# 2.43 cannot hook, so its Player API stays empty and no track links reach Rime. Keep the CLI current;
# "spicetify upgrade" does nothing when it already is, and re-applies Spicetify when it updates.
function Update-RimeSpicetify([string]$exe) {
  $before = (& $exe -v 2>$null | Select-Object -First 1)
  & $exe upgrade 2>&1 | Out-Host
  $after = (& $exe -v 2>$null | Select-Object -First 1)
  if ($LASTEXITCODE -ne 0) { Warn 'Could not update Spicetify; if Spotify track links stop working, run: spicetify upgrade' }
  elseif ($before -ne $after) { Note "Updated Spicetify $before -> $after" }
}
$upgradeSpotify=Test-Path -LiteralPath $legacyExtension
if ($Spicetify -or $upgradeSpotify) {
  Step 'Spicetify extension' 
  # A stopped runtime may have had a patch subprocess already in flight. Let it finish.
  $repairDeadline=[DateTime]::UtcNow.AddSeconds(120)
  while(@(Get-Process spicetify -ErrorAction SilentlyContinue | Where-Object {$_.SessionId -eq [Diagnostics.Process]::GetCurrentProcess().SessionId}).Count){
    if([DateTime]::UtcNow -ge $repairDeadline){throw 'Spicetify is already running. Let that command finish, then retry the installer.'}
    Start-Sleep -Milliseconds 500
  }
  $spicetifyCommand = Get-Command spicetify -ErrorAction SilentlyContinue
  $spicetifyExe = if ($spicetifyCommand) { $spicetifyCommand.Source } else { Join-Path $env:LOCALAPPDATA 'spicetify\spicetify.exe' }
  if (-not (Test-Path -LiteralPath $spicetifyExe)) { Warn 'spicetify not found; skipped (https://spicetify.app).' } else {
    Update-RimeSpicetify $spicetifyExe
    New-Item -ItemType Directory -Force (Split-Path $extension) | Out-Null
    Write-Utf8 $extension $linkScript
    if($upgradeSpotify){& $spicetifyExe config extensions nord-media-link.js- | Out-Null;if($LASTEXITCODE -ne 0){throw 'Could not remove the legacy Spotify extension registration.'}}
    & $spicetifyExe config extensions rime-media-link.js | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not register the Spotify metadata extension.' }
    # Spotify updates replace the patched app. Refresh the backup before applying
    # instead of reapplying files from an older Spotify version.
    & $spicetifyExe backup apply | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Spicetify repair failed. Check its output above; the Spotify link connection has not been repaired.' }
    if($upgradeSpotify){Remove-Item -LiteralPath $legacyExtension -Force}
    Note 'Installed rime-media-link.js; refreshed Spotify backup and applied. Reopen Spotify to load the extension.'
  }
} elseif (Test-Path $extension) {
  $spicetifyCommand = Get-Command spicetify -ErrorAction SilentlyContinue
  $spicetifyExe = if ($spicetifyCommand) { $spicetifyCommand.Source } else { Join-Path $env:LOCALAPPDATA 'spicetify\spicetify.exe' }
  if (Test-Path -LiteralPath $spicetifyExe) { Step 'Spicetify update check'; Update-RimeSpicetify $spicetifyExe }
  # Keep an existing install in step with the current token (takes effect on the next spicetify apply).
  if ((Get-Content $extension -Raw).Replace("`r`n", "`n") -ne $linkScript.Replace("`r`n", "`n")) { Write-Utf8 $extension $linkScript; Warn 'Updated the Spicetify extension; run "spicetify apply" to load it.' }
}

# ---------------------------------------------------------------------------------------------
if ($ConfigureTaskbar) {
  Step 'Windows taskbar'
  try {
    . (Join-Path $repo 'scripts\taskbar.ps1')
    $taskbarBackup = Join-Path $BackupDir "windows-taskbar\taskbar-before-rime-$stamp.json"
    $changed = Set-RimeTaskbar $taskbarBackup
    Note "Taskbar: $(if (@($changed).Count) { $changed -join ', ' } else { 'already set up' }) (backup: $taskbarBackup)"
  } catch { Warn "The Windows taskbar was not changed: $($_.Exception.Message)" }
}

if ($Cursor) {
  Step 'Bibata cursors'
  try {
    . (Join-Path $repo 'scripts\cursor.ps1')
    $cursorBackup = Join-Path $BackupDir "windows-cursor\cursor-before-rime-$stamp.json"
    $changed = @(Set-RimeCursor $cursorBackup)
    Note "Cursor: $(if ($changed.Count) { ($changed -join ', ') + " (backup: $cursorBackup)" } else { 'Bibata Modern Classic already applied' })"
  } catch { Warn "The Bibata cursors were not installed: $($_.Exception.Message)" }
}

if ($NoRestart) { Step 'Done (not restarted: -NoRestart)' } else {
  Step 'Starting'
  Get-Process zebar -ErrorAction SilentlyContinue | Stop-Process -Force
  Start-Sleep -Milliseconds 800
  # Launch through GlazeWM when it runs: the helpers then belong to GlazeWM, not to this shell. A shell
  # inside a kill-on-close job (some terminals and tools) would otherwise take the whole rice down with it.
  $glaze = Get-Command glazewm -ErrorAction SilentlyContinue
  function Launch([string]$exe, [string]$arguments) {
    if ($glaze -and (Get-Process glazewm -ErrorAction SilentlyContinue) -and $exe -notmatch '\s') {
      # The CLI takes the command as separate words; its errors must not skip the fallback below.
      $words = @('command', 'shell-exec', $exe) + @($arguments -split ' ' | Where-Object { $_ })
      $previous = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
      try { $out = & $glaze.Source @words 2>&1 } finally { $ErrorActionPreference = $previous }
      if ($LASTEXITCODE -eq 0 -and "$out" -match '"success":true') { return }
    }
    if ($arguments) { Start-Process $exe -ArgumentList $arguments -WindowStyle Hidden -ErrorAction Stop } else { Start-Process $exe -WindowStyle Hidden -ErrorAction Stop }
  }
  # Zebar lives under Program Files (a path with spaces); GlazeWM finds it on PATH by name.
  $zebarLaunch = if ($glaze -and (Get-Command zebar -ErrorAction SilentlyContinue)) { 'zebar' } else { $zebarExe }
  # A blocked helper must not stop the rest of the rice from starting.
  $launches = @(
    { Launch (Join-Path $PackDir 'RimeSpotlight.exe') '--background' },
    { Launch (Join-Path $PackDir 'RimeWorkspaceIndicator.exe') '' },
    { Launch $zebarLaunch '' },
    { Launch (Join-Path $PackDir 'RimeRuntime.exe') '' })
  foreach ($launch in $launches) {
    try { & $launch }
    catch {
      Warn "A helper did not start: $($_.Exception.Message)"
      if ($_.Exception.Message -match 'Application Control') { Warn 'Smart App Control blocked this build. Run install.ps1 -Rebuild to compile a new copy.' }
    }
  }
  Note 'Zebar restarted; the control center starts with the bar.'
}
Write-Host "`nRime is installed in $PackDir" -ForegroundColor Green

} finally { if ($installOwned) { $installMutex.ReleaseMutex() }; $installMutex.Dispose() }
