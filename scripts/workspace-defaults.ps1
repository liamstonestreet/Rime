# Dot-sourced by install.ps1. Builds the default workspaces.json for a new install: six categories,
# each with the apps from its list that are installed on this PC: found by Start menu name, or else in
# Windows' installed-programs list (apps installed without a Start menu shortcut).
#   1 Work          default browser
#   2 Chat & Media  Spotify, Discord, WhatsApp, Signal, Telegram
#   3 AI            Claude, ChatGPT
#   4 Code          Visual Studio Code, IntelliJ IDEA
#   5 Terminal      Windows Terminal
#   6 Games         Steam
# Workspaces 7-9 and 0 start empty; 1-8 are bound to the main monitor, 9 and 0 to the second. Apps that are not installed are left out; the workspace editor
# in Control Center adds them later.

$script:RimeWorkspaceCategories = @(
  @{ name = '1'; label = 'Work'; apps = @() },
  @{ name = '2'; label = 'Chat & Media'; apps = @(
    @{ id = 'spotify'; catalogPattern = '^Spotify$'; processPattern = '^Spotify$'; installedPattern = '^Spotify$'; exe = 'Spotify.exe'; label = 'Spotify' },
    @{ id = 'discord'; catalogPattern = '^Discord$'; processPattern = '^Discord$' },
    @{ id = 'whatsapp'; catalogPattern = '^WhatsApp$'; processPattern = '^WhatsApp(\.Root)?$' },
    @{ id = 'signal'; catalogPattern = '^Signal$'; processPattern = '^Signal$' },
    @{ id = 'telegram'; catalogPattern = '^Telegram( Desktop)?$'; processPattern = '^Telegram$' }) },
  @{ name = '3'; label = 'AI'; apps = @(
    @{ id = 'claude'; catalogPattern = '^Claude$'; processPattern = '^claude$' },
    @{ id = 'chatgpt'; catalogPattern = '^ChatGPT$'; processPattern = '^(ChatGPT|Codex)$' }) },
  @{ name = '4'; label = 'Code'; apps = @(
    @{ id = 'vscode'; catalogPattern = '^Visual Studio Code$'; processPattern = '^Code$'; installedPattern = '^Microsoft Visual Studio Code\b'; exe = 'Code.exe'; label = 'Visual Studio Code' },
    @{ id = 'idea'; catalogPattern = '^IntelliJ IDEA'; processPattern = '^(idea64|idea)$'; installedPattern = '^IntelliJ IDEA'; exe = 'bin\idea64.exe'; label = 'IntelliJ IDEA' }) },
  @{ name = '5'; label = 'Terminal'; apps = @(
    @{ id = 'terminal'; catalogPattern = '^(Windows )?Terminal$'; processPattern = '^WindowsTerminal$' }) },
  @{ name = '6'; label = 'Games'; apps = @(
    # Steam's own window belongs to steamwebhelper.
    @{ id = 'steam'; catalogPattern = '^Steam$'; processPattern = '^(steam|steamwebhelper)$'; installedPattern = '^Steam$'; exe = 'steam.exe'; label = 'Steam' }) }
)

# The exe of an installed program, from Windows' installed-programs list (current user and machine).
function Find-RimeInstalledExe([string]$Pattern, [string]$Exe) {
  if (-not $Pattern) { return $null }
  $keys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
  foreach ($entry in @(Get-ItemProperty $keys -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -and $_.DisplayName -match $Pattern })) {
    $candidates = @()
    if ($Exe -and $entry.InstallLocation) { $candidates += Join-Path ([string]$entry.InstallLocation).Trim('"') $Exe }
    if ($entry.DisplayIcon) { $candidates += ([string]$entry.DisplayIcon -replace ',\s*-?\d+$', '').Trim('"') }
    $leaf = if ($Exe) { Split-Path $Exe -Leaf } else { $null }
    $found = $candidates | Where-Object { $_ -match '\.exe$' -and (Test-Path -LiteralPath $_) -and (-not $leaf -or (Split-Path $_ -Leaf) -eq $leaf) } | Select-Object -First 1
    if ($found) { return [IO.Path]::GetFullPath($found) }
  }
  return $null
}

function New-RimeWorkspaceDefaults($StartApps, $Browser) {
  $workspaces = New-Object System.Collections.ArrayList
  foreach ($name in '1', '2', '3', '4', '5', '6', '7', '8', '9', '0') {
    $category = $script:RimeWorkspaceCategories | Where-Object { $_.name -eq $name }
    $apps = New-Object System.Collections.ArrayList
    if ($name -eq '1' -and $Browser -and $Browser.process) {
      $rule = [ordered]@{ id = 'browser'; catalogPattern = '^' + (ConvertTo-RimeRegexLiteral $Browser.name) + '$'; processPattern = '^' + (ConvertTo-RimeRegexLiteral $Browser.process) + '$' }
      if ($Browser.appId) { $rule.appId = $Browser.appId }
      [void]$apps.Add([pscustomobject]$rule)
    }
    foreach ($app in @($category.apps)) {
      if (-not $app) { continue }
      $installed = $StartApps | Where-Object { $_.Name -match $app.catalogPattern } | Select-Object -First 1
      $rule = [ordered]@{ id = $app.id; catalogPattern = $app.catalogPattern; processPattern = $app.processPattern }
      if ($installed) { $rule.appId = $installed.AppID }
      else {
        # Installed without a Start menu shortcut: the workspace pin starts it from its exe.
        $exe = Find-RimeInstalledExe $app.installedPattern $app.exe
        if (-not $exe) { continue }
        $rule.executable = $exe
        $rule.name = if ($app.label) { $app.label } else { [IO.Path]::GetFileNameWithoutExtension($exe) }
      }
      [void]$apps.Add([pscustomobject]$rule)
    }
    $label = if ($category) { $category.label } elseif ($name -eq '0') { '2nd Monitor' } else { $name }
    $entry = [ordered]@{ name = $name; label = $label }
    # 1-8 belong to the main monitor, 9 and 0 to the second. An unbound workspace opens on whichever
    # monitor has focus, so 5 could land on the second screen. GlazeWM also gives a monitor a workspace
    # bound to it first, so the second screen opens on 9 rather than taking 2 from the main screen.
    # With one monitor the bindings have no effect.
    $entry.monitor = if ($name -in '9', '0') { 2 } else { 1 }
    $entry.apps = @($apps)
    [void]$workspaces.Add([pscustomobject]$entry)
  }
  return [pscustomobject]@{ workspaces = @($workspaces) }
}

# True for the empty layout earlier installers created: workspaces 1-9 and 0, labels equal to their
# names, and no apps. Such a file was never customized, so setup may replace it with the categories.
function Test-RimeNeutralWorkspaces([string]$Path) {
  try { $model = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json } catch { return $false }
  $list = @($model.workspaces)
  if ($list.Count -ne 10) { return $false }
  foreach ($ws in $list) {
    if ([string]$ws.label -ne [string]$ws.name -or @($ws.apps | Where-Object { $_ }).Count -or $ws.PSObject.Properties['monitor']) { return $false }
  }
  return $true
}

# The bar layout and appearance that v0.1 installed, without whitespace. A file that still matches was
# never customized, so setup may replace it with this version's defaults.
$script:RimeEarlierDefaults = @{
  'rice-widgets.json' = '{"notifications":true,"volume":true,"spotify":true,"helium":true,"tray":true,"rules":true,"search":true,"quickActions":false}'
  'bar-appearance.json' = '{"fontFamily":"Sora","frost":true,"blur":45,"brightness":30,"surfaceContrast":70,"transparency":40,"wallpaperColors":true,"grain":10,"radius":135,"edgeStyle":"none","motion":90,"motionStyle":"smooth","indicatorStyle":"gallery","wallpaperIndicatorStyle":"showcase","borderWidth":2,"mediaPlayerHeight":75,"ribbonSensitivity":90,"centerWidth":840,"centerMaxHeight":45,"frame":0,"syncCorners":false,"calendarCompact":true,"centerAnimation":"fade","notificationAnimation":"fade"}'
}
function Test-RimeEarlierDefault([string]$Path, [string]$Name) {
  if (-not (Test-Path -LiteralPath $Path)) { return $false }
  return ([IO.File]::ReadAllText($Path) -replace '\s', '') -ceq $script:RimeEarlierDefaults[$Name]
}
