# Dot-sourced by install.ps1. Builds the default workspaces.json for a new install: six categories,
# each with the apps from its list that are installed on this PC (by Start menu name).
#   1 Work          default browser
#   2 Chat & Media  Spotify, Discord, WhatsApp, Signal, Telegram
#   3 AI            Claude, ChatGPT
#   4 Code          Visual Studio Code, IntelliJ IDEA
#   5 Terminal      Windows Terminal
#   6 Games         Steam
# Workspaces 7-9 and 0 start empty. Apps that are not installed are left out; the workspace editor
# in Control Center adds them later.

$script:RimeWorkspaceCategories = @(
  @{ name = '1'; label = 'Work'; apps = @() },
  @{ name = '2'; label = 'Chat & Media'; apps = @(
    @{ id = 'spotify'; catalogPattern = '^Spotify$'; processPattern = '^Spotify$' },
    @{ id = 'discord'; catalogPattern = '^Discord$'; processPattern = '^Discord$' },
    @{ id = 'whatsapp'; catalogPattern = '^WhatsApp$'; processPattern = '^WhatsApp(\.Root)?$' },
    @{ id = 'signal'; catalogPattern = '^Signal$'; processPattern = '^Signal$' },
    @{ id = 'telegram'; catalogPattern = '^Telegram( Desktop)?$'; processPattern = '^Telegram$' }) },
  @{ name = '3'; label = 'AI'; apps = @(
    @{ id = 'claude'; catalogPattern = '^Claude$'; processPattern = '^claude$' },
    @{ id = 'chatgpt'; catalogPattern = '^ChatGPT$'; processPattern = '^(ChatGPT|Codex)$' }) },
  @{ name = '4'; label = 'Code'; apps = @(
    @{ id = 'vscode'; catalogPattern = '^Visual Studio Code$'; processPattern = '^Code$' },
    @{ id = 'idea'; catalogPattern = '^IntelliJ IDEA'; processPattern = '^(idea64|idea)$' }) },
  @{ name = '5'; label = 'Terminal'; apps = @(
    @{ id = 'terminal'; catalogPattern = '^(Windows )?Terminal$'; processPattern = '^WindowsTerminal$' }) },
  @{ name = '6'; label = 'Games'; apps = @(
    # Steam's own window belongs to steamwebhelper.
    @{ id = 'steam'; catalogPattern = '^Steam$'; processPattern = '^(steam|steamwebhelper)$' }) }
)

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
      if (-not $installed) { continue }
      $rule = [ordered]@{ id = $app.id; catalogPattern = $app.catalogPattern; processPattern = $app.processPattern; appId = $installed.AppID }
      [void]$apps.Add([pscustomobject]$rule)
    }
    $label = if ($category) { $category.label } else { $name }
    [void]$workspaces.Add([pscustomobject][ordered]@{ name = $name; label = $label; apps = @($apps) })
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
