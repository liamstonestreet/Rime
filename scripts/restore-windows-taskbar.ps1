<# Recovery only: run explicitly in Administrator PowerShell; never called by install.ps1. #>
[CmdletBinding(SupportsShouldProcess)]
param([string]$BackupRoot,[switch]$PlanOnly,[switch]$NoRestartExplorer)
$ErrorActionPreference='Stop'
if(-not $BackupRoot){$BackupRoot=Join-Path $PSScriptRoot '..\..\backups'}
$BackupRoot=[IO.Path]::GetFullPath($BackupRoot)
$baselineFile=Get-ChildItem -LiteralPath $BackupRoot -Filter 'windhawk-before-unified-tray-*.json' | Where-Object {$_.Name -notlike '*.flyouts.json'} | Sort-Object Name | Select-Object -First 1
if(-not $baselineFile){throw "Original taskbar backup missing in $BackupRoot. No changes made."}
$baseline=Get-Content -LiteralPath $baselineFile.FullName -Raw | ConvertFrom-Json
$original=Get-ChildItem -LiteralPath (Join-Path $BackupRoot 'windhawk-tray-anchor-build') -Filter original.wh.cpp -Recurse | Sort-Object FullName | Where-Object {-not ([IO.File]::ReadAllText($_.FullName).Contains('// Rime native tray anchor repair'))} | Select-Object -First 1
if(-not $original){throw 'Original flyout source backup missing. No changes made.'}
$restore=Get-Content -LiteralPath (Join-Path $original.DirectoryName 'restore.json') -Raw | ConvertFrom-Json
$originalDll=Join-Path $env:ProgramData ('Windhawk\Engine\Mods\64\'+$restore.LibraryFileName)
if(-not (Test-Path -LiteralPath $originalDll)){throw 'Original flyout DLL missing. No changes made.'}
$alignment=@(
 @{Target='SystemTray.SystemTrayFrame';Styles=@('VerticalAlignment=Center')},
 @{Target='TextBlock#TimeInnerTextBlock';Styles=@('VerticalAlignment=Center','Margin=0','Padding=0','RenderTransform:=<TranslateTransform X="0" Y="1" />')},
 @{Target='TextBlock#DateInnerTextBlock';Styles=@('VerticalAlignment=Center','Margin=0','Padding=0')},
 @{Target='SystemTray.DateTimeIconContent > Grid#ContainerGrid';Styles=@('VerticalAlignment=Center','Padding=0','Margin=0')},
 @{Target='SystemTray.DateTimeIconContent > Grid > StackPanel';Styles=@('VerticalAlignment=Center','Margin=0')}
)
if($PlanOnly){[pscustomobject]@{Baseline=$baselineFile.FullName;OriginalFlyoutLibrary=$restore.LibraryFileName;OriginalSource=$original.FullName;Alignment=$alignment;DisableFlyoutPatch=$true;RestartExplorer=(-not $NoRestartExplorer)};return}
if(-not $PSCmdlet.ShouldProcess('Windows taskbar','Restore original settings/source/library, disable flyout mod, retain alignment and restart Explorer')){return}
$styler=$null;$flyout=$null;$stylerMod=$null
try{
 $styler=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($baseline.RegistryPath,$true)
 $flyout=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($restore.RegistryPath,$true)
 $stylerMod=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey(($baseline.RegistryPath -replace '\\Settings$',''),$true)
 if(-not $styler -or -not $flyout -or -not $stylerMod){throw 'Windhawk registry keys missing.'}
}catch{
 if($styler){$styler.Dispose()};if($flyout){$flyout.Dispose()};if($stylerMod){$stylerMod.Dispose()}
 throw 'Run this recovery script in Administrator PowerShell. No changes made.'
}
try{
 $save=Join-Path $BackupRoot ('taskbar-before-rollback-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
 New-Item -ItemType Directory -Path $save | Out-Null
 $settings=@{};foreach($name in $styler.GetValueNames()){$settings[$name]=$styler.GetValue($name)}
 @{Settings=$settings;LibraryFileName=$flyout.GetValue('LibraryFileName');Disabled=$flyout.GetValue('Disabled')} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $save 'settings.json') -Encoding UTF8
 $sourcePath=Join-Path $env:ProgramData 'Windhawk\ModsSource\shell-flyout-positions.wh.cpp'
 Copy-Item -LiteralPath $sourcePath -Destination (Join-Path $save 'source.wh.cpp')
 # Disable before updating the library so a fresh Explorer cannot load the patch.
 $flyout.SetValue('Disabled',1,[Microsoft.Win32.RegistryValueKind]::DWord)
 Copy-Item -LiteralPath $original.FullName -Destination $sourcePath -Force
 $flyout.SetValue('LibraryFileName',[string]$restore.LibraryFileName,[Microsoft.Win32.RegistryValueKind]::String)
 foreach($name in @($styler.GetValueNames())){if($name.StartsWith('controlStyles[')){$styler.DeleteValue($name,$false)}}
 foreach($property in $baseline.Settings.PSObject.Properties){$styler.SetValue($property.Name,$property.Value)}
 $index=0
 foreach($rule in $alignment){
  while(-not [string]::IsNullOrWhiteSpace([string]$styler.GetValue("controlStyles[$index].target"))){$index++}
  $styler.SetValue("controlStyles[$index].target",$rule.Target)
  for($i=0;$i -lt $rule.Styles.Count;$i++){$styler.SetValue("controlStyles[$index].styles[$i]",$rule.Styles[$i])}
  $index++
 }
 foreach($key in @($flyout,$stylerMod)){
  $now=[int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
  $key.SetValue('SettingsChangeTime',[Math]::Max($now,[int]$key.GetValue('SettingsChangeTime',0)+1),[Microsoft.Win32.RegistryValueKind]::DWord)
 }
 Write-Host "Restored original taskbar styling and flyout source/library; flyout mod disabled. Retained icon/clock alignment. Backup: $save"
}finally{$styler.Dispose();$flyout.Dispose();$stylerMod.Dispose()}
if(-not $NoRestartExplorer){Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue;Start-Process explorer.exe -WindowStyle Hidden;Write-Host 'Restarted Explorer to clear the stuck hook. No Rime rebuild required.'}else{Write-Host 'Restart Explorer or sign out to clear the previously loaded hook.'}
