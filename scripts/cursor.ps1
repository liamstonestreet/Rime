# Dot-sourced by install.ps1 -Cursor. Installs the Bibata Modern Classic cursors
# (https://github.com/ful1e5/Bibata_Cursor, GPL-3.0) for this user and applies them:
#   - downloads one pinned release and checks its SHA-256 before using it
#   - copies the cursors to %LOCALAPPDATA%\Rime\Cursors (no administrator approval, unlike the
#     release's install.inf, which writes to C:\Windows\Cursors)
#   - adds the scheme to Settings > Mouse pointer and applies it live, like that dialog does
# The previous pointers are saved to a JSON backup, which Restore-RimeCursor puts back.
if (-not ('RimeCursor' -as [type])) {
  Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class RimeCursor {
  [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
  // SPI_SETCURSORS reloads the cursors from the registry; SPIF_UPDATEINIFILE | SPIF_SENDCHANGE.
  public static bool Reload() { return SystemParametersInfo(0x57, 0, IntPtr.Zero, 0x03); }
}
'@
}

$RimeCursorScheme = 'Bibata Modern Classic'
$RimeCursorRelease = @{
  Url = 'https://github.com/ful1e5/Bibata_Cursor/releases/download/v2.0.7/Bibata-Modern-Classic-Windows.zip'
  Sha256 = 'B98ECA4077D6E7796FF7E710E4D220CA13439F1118160D1E7B3DB9E91FDEC2BE'
  Folder = 'Bibata-Modern-Classic-Regular-Windows'
}
# Windows pointer role -> Bibata file, as in the release's install.inf.
$RimeCursorRoles = [ordered]@{
  Arrow = 'Pointer.cur'; Help = 'Help.cur'; AppStarting = 'Work.ani'; Wait = 'Busy.ani'; Crosshair = 'Cross.cur'
  IBeam = 'Text.cur'; NWPen = 'Handwriting.cur'; No = 'Unavailable.cur'; SizeNS = 'Vert.cur'; SizeWE = 'Horz.cur'
  SizeNWSE = 'Dgn1.cur'; SizeNESW = 'Dgn2.cur'; SizeAll = 'Move.cur'; UpArrow = 'Alternate.cur'; Hand = 'Link.cur'
  Pin = 'Pin.cur'; Person = 'Person.cur'
}
$RimeCursorKey = 'HKCU:\Control Panel\Cursors'

function Test-RimeCursor { return [string](Get-ItemProperty -LiteralPath $RimeCursorKey -ErrorAction SilentlyContinue).'(default)' -eq $RimeCursorScheme }

# Returns what changed. Throws if the download fails or does not match, before anything is changed.
function Set-RimeCursor([string]$backupPath) {
  $target = Join-Path $env:LOCALAPPDATA 'Rime\Cursors\Bibata-Modern-Classic'
  $missing = @($RimeCursorRoles.Values | Where-Object { -not (Test-Path -LiteralPath (Join-Path $target $_)) }).Count
  # Already applied: leave the earlier backup as the one that holds the user's own pointers.
  if (-not $missing -and (Test-RimeCursor)) { return @() }
  $changed = @()
  if (@($RimeCursorRoles.Values | Where-Object { -not (Test-Path -LiteralPath (Join-Path $target $_)) }).Count) {
    $work = Join-Path ([IO.Path]::GetTempPath()) ("rime-cursor-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $work | Out-Null
    try {
      $zip = Join-Path $work 'bibata.zip'
      [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
      Invoke-WebRequest -Uri $RimeCursorRelease.Url -OutFile $zip -UseBasicParsing
      $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
      if ($hash -ne $RimeCursorRelease.Sha256) { throw "The Bibata download did not match its expected checksum ($hash)." }
      Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $work 'x') -Force
      $source = Join-Path $work ('x\' + $RimeCursorRelease.Folder)
      New-Item -ItemType Directory -Force $target | Out-Null
      foreach ($file in ($RimeCursorRoles.Values | Select-Object -Unique)) { Copy-Item -LiteralPath (Join-Path $source $file) -Destination $target -Force -ErrorAction Stop }
      $changed += "installed to $target"
    } finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
  }

  # Save the current pointers once per run, before touching them.
  $current = Get-ItemProperty -LiteralPath $RimeCursorKey -ErrorAction SilentlyContinue
  $backup = [ordered]@{ scheme = [string]$current.'(default)' }
  foreach ($role in $RimeCursorRoles.Keys) { $backup[$role] = [string]$current.$role }
  New-Item -ItemType Directory -Force (Split-Path $backupPath) | Out-Null
  [IO.File]::WriteAllText($backupPath, ($backup | ConvertTo-Json), (New-Object Text.UTF8Encoding $false))

  $paths = @{}; foreach ($role in $RimeCursorRoles.Keys) { $paths[$role] = Join-Path $target $RimeCursorRoles[$role] }
  # Settings > Mouse pointer lists schemes as 17 comma-separated paths in this order.
  $schemeValue = ($RimeCursorRoles.Keys | ForEach-Object { $paths[$_] }) -join ','
  New-Item -Path "$RimeCursorKey\Schemes" -Force -ErrorAction SilentlyContinue | Out-Null
  Set-ItemProperty -LiteralPath "$RimeCursorKey\Schemes" -Name $RimeCursorScheme -Value $schemeValue -Type ExpandString
  foreach ($role in $RimeCursorRoles.Keys) { Set-ItemProperty -LiteralPath $RimeCursorKey -Name $role -Value $paths[$role] -Type ExpandString }
  Set-ItemProperty -LiteralPath $RimeCursorKey -Name '(default)' -Value $RimeCursorScheme
  Set-ItemProperty -LiteralPath $RimeCursorKey -Name 'Scheme Source' -Value 1 -Type DWord
  [void][RimeCursor]::Reload()
  return $changed + "applied $RimeCursorScheme"
}

function Restore-RimeCursor([string]$backupPath) {
  $backup = Get-Content -LiteralPath $backupPath -Raw | ConvertFrom-Json
  foreach ($role in $RimeCursorRoles.Keys) { Set-ItemProperty -LiteralPath $RimeCursorKey -Name $role -Value ([string]$backup.$role) -Type ExpandString }
  Set-ItemProperty -LiteralPath $RimeCursorKey -Name '(default)' -Value ([string]$backup.scheme)
  [void][RimeCursor]::Reload()
}
