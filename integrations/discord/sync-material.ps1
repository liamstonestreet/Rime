# Syncs the Material Discord theme accent color to the rime wallpaper palette.
# Watches rime's wallpaper-theme.json and rewrites --accent-hue/saturation/lightness
# in MaterialDiscord.theme.css. Equicord hot-reloads the theme when the file changes.
#
# Usage: powershell -ExecutionPolicy Bypass -File sync-material.ps1 [-Once]

param(
 [switch]$Once,
 [string]$AccentKey = '--nord-8',
 [string]$AccentHex,
 [string]$PaletteFile = (Join-Path $env:USERPROFILE '.glzr\zebar\rime\wallpaper-theme.json'),
 [string]$ThemeFile = (Join-Path $env:APPDATA 'Equicord\themes\MaterialDiscord.theme.css'),
 [string]$LogFile = (Join-Path $env:LOCALAPPDATA 'rime\discord-sync.log')
)
$ErrorActionPreference = 'Stop'

New-Item -ItemType Directory -Force (Split-Path $LogFile) | Out-Null

function Log($msg) {
    $line = "$(Get-Date -Format s) $msg"
    try { Add-Content -Path $LogFile -Value $line -Encoding utf8 } catch {}
}

function Convert-HexToHsl([string]$hex) {
    $hex = $hex.TrimStart('#')
    $r = [Convert]::ToInt32($hex.Substring(0,2),16) / 255.0
    $g = [Convert]::ToInt32($hex.Substring(2,2),16) / 255.0
    $b = [Convert]::ToInt32($hex.Substring(4,2),16) / 255.0
    $max = [Math]::Max($r,[Math]::Max($g,$b)); $min = [Math]::Min($r,[Math]::Min($g,$b))
    $l = ($max + $min) / 2; $d = $max - $min
    $h = 0; $s = 0
    if ($d -ne 0) {
        $s = if ($l -gt 0.5) { $d / (2 - $max - $min) } else { $d / ($max + $min) }
        if ($max -eq $r)     { $h = (($g - $b) / $d) % 6 }
        elseif ($max -eq $g) { $h = (($b - $r) / $d) + 2 }
        else                 { $h = (($r - $g) / $d) + 4 }
        $h = $h * 60; if ($h -lt 0) { $h += 360 }
    }
    [pscustomobject]@{ H = [Math]::Round($h); S = [Math]::Round($s*100,1); L = [Math]::Round($l*100,1) }
}

function Sync {
    try {
        $palette = Get-Content -Raw -Path $PaletteFile -ErrorAction Stop | ConvertFrom-Json
    } catch { return }   # file mid-write or missing; try again on next event
    $hex = if($AccentHex){$AccentHex}else{$palette.$AccentKey}
    if (-not $hex) { $hex = $palette.'--nord-10' }
    if (-not $hex -or $hex -notmatch '^#[0-9a-fA-F]{6}$') { return }
    if (-not (Test-Path -LiteralPath $ThemeFile)) { return }

    $hsl = Convert-HexToHsl $hex
    $css = [IO.File]::ReadAllText($ThemeFile)
    foreach($variable in @('hue','saturation','lightness')) {
        if($css -notmatch "--accent-${variable}\s*:"){throw "Material theme is missing --accent-$variable"}
    }
    $h=$hsl.H.ToString([Globalization.CultureInfo]::InvariantCulture)
    $s=$hsl.S.ToString([Globalization.CultureInfo]::InvariantCulture)
    $l=$hsl.L.ToString([Globalization.CultureInfo]::InvariantCulture)
    $new = $css -replace '(--accent-hue:\s*)[^;]+;',        "`${1}$h;" `
                -replace '(--accent-saturation:\s*)[^;]+;', "`${1}$s%;" `
                -replace '(--accent-lightness:\s*)[^;]+;',  "`${1}$l%;"
    if ($new -ne $css) {
        [IO.File]::WriteAllText($ThemeFile, $new, (New-Object Text.UTF8Encoding($false)))
        Log "accent $hex -> hsl($($hsl.H), $($hsl.S)%, $($hsl.L)%)"
    }
}

# All invocations targeting this theme serialize, including manual watch/Once runs.
$sha=[Security.Cryptography.SHA256]::Create()
try{$key=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($ThemeFile).ToLowerInvariant()))).Replace('-','')}finally{$sha.Dispose()}
$mutex=New-Object Threading.Mutex($false, "Local\RimeDiscordMaterial-$key")
function Invoke-Sync {
 $owned=$false
 try {
  try{$owned=$mutex.WaitOne(5000)}catch [Threading.AbandonedMutexException]{$owned=$true}
  if($owned){Sync}
 }finally{if($owned){$mutex.ReleaseMutex()}}
}
$watcher=$null
try {
 Invoke-Sync
 if(-not $Once){
  if(-not (Test-Path -LiteralPath (Split-Path $PaletteFile))){throw 'Palette directory does not exist; install Rime before starting watch mode.'}
  $watcher=New-Object IO.FileSystemWatcher (Split-Path $PaletteFile), (Split-Path $PaletteFile -Leaf)
  $watcher.NotifyFilter=[IO.NotifyFilters]'LastWrite, FileName, Size'
  Log "watching $PaletteFile"
  while($true){$null=$watcher.WaitForChanged([IO.WatcherChangeTypes]::All,30000);Start-Sleep -Milliseconds 150;try{Invoke-Sync}catch{Log $_.Exception.Message}}
 }
}catch{Log $_.Exception.Message;throw}
finally{if($watcher){$watcher.Dispose()};$mutex.Dispose()}
