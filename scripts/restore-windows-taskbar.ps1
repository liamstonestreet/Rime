<# Recovery only: run explicitly in Administrator PowerShell; never called by install.ps1. #>
[CmdletBinding(SupportsShouldProcess)]
param([string]$BackupRoot,[switch]$PlanOnly,[switch]$NoRestartExplorer)
$ErrorActionPreference='Stop'
if(-not $BackupRoot){$BackupRoot=Join-Path $PSScriptRoot '..\..\backups'}
$BackupRoot=[IO.Path]::GetFullPath($BackupRoot)
$baselineFile=Get-ChildItem -LiteralPath $BackupRoot -Filter 'windhawk-before-unified-tray-*.json' | Where-Object {$_.Name -notlike '*.flyouts.json'} | Sort-Object Name | Select-Object -First 1
if(-not $baselineFile){throw "Original taskbar backup missing in $BackupRoot. No changes made."}
$baseline=Get-Content -LiteralPath $baselineFile.FullName -Raw | ConvertFrom-Json
$flyoutPath='SOFTWARE\Windhawk\Engine\Mods\shell-flyout-positions'
$sourcePath=Join-Path $env:ProgramData 'Windhawk\ModsSource\shell-flyout-positions.wh.cpp'
$read=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($flyoutPath)
$library=if($read){try{[string]$read.GetValue('LibraryFileName')}finally{$read.Dispose()}}else{''}
$patchedSource=(Test-Path -LiteralPath $sourcePath) -and ([IO.File]::ReadAllText($sourcePath).Contains('// Rime native tray anchor repair'))
$original=$null;$restore=$null
if($library -match '_rime_anchor_' -or $patchedSource){
 $original=Get-ChildItem -LiteralPath (Join-Path $BackupRoot 'windhawk-tray-anchor-build') -Filter original.wh.cpp -Recurse | Sort-Object FullName | Where-Object {-not ([IO.File]::ReadAllText($_.FullName).Contains('// Rime native tray anchor repair'))} | Select-Object -First 1
 if(-not $original){throw 'Original flyout source backup missing. No changes made.'}
 $restore=Get-Content -LiteralPath (Join-Path $original.DirectoryName 'restore.json') -Raw | ConvertFrom-Json
 if($library -match '_rime_anchor_' -and -not (Test-Path -LiteralPath (Join-Path $env:ProgramData ('Windhawk\Engine\Mods\64\'+$restore.LibraryFileName)))){throw 'Original flyout DLL missing. Reinstall Shell Flyout Positions in Windhawk, leave it disabled, then rerun this recovery.'}
}
if($PlanOnly){[pscustomobject]@{Baseline=$baselineFile.FullName;Settings=$baseline.Settings;RetainCustomOverrides=$false;RestorePatchedFlyout=([bool]$original);DisableFlyoutMod=$true;RestartExplorer=(-not $NoRestartExplorer)};return}
if(-not $PSCmdlet.ShouldProcess('Windows taskbar','Restore exact original taskbar settings, remove ALL overrides from these experiments, disable flyout mod and restart Explorer')){return}
$styler=$null;$flyout=$null;$stylerMod=$null;$flyoutSettings=$null
try{
 $styler=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($baseline.RegistryPath,$true)
 $stylerMod=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey(($baseline.RegistryPath -replace '\\Settings$',''),$true)
 if($library){$flyout=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($flyoutPath,$true);$flyoutSettings=[Microsoft.Win32.Registry]::LocalMachine.CreateSubKey($flyoutPath+'\Settings')}
 if(-not $styler -or -not $stylerMod -or ($library -and -not $flyout)){throw 'Windhawk registry keys missing.'}
}catch{
 foreach($key in @($styler,$flyout,$stylerMod,$flyoutSettings)){if($key){$key.Dispose()}}
 throw 'Run this recovery script in Administrator PowerShell. No taskbar settings changed.'
}
try{
 $save=Join-Path $BackupRoot ('taskbar-before-full-rollback-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
 New-Item -ItemType Directory -Path $save | Out-Null
 $settings=@{};foreach($name in $styler.GetValueNames()){$settings[$name]=$styler.GetValue($name)}
 @{Settings=$settings;LibraryFileName=$library;Disabled=$(if($flyout){$flyout.GetValue('Disabled')})} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $save 'settings.json') -Encoding UTF8
 if(Test-Path -LiteralPath $sourcePath){Copy-Item -LiteralPath $sourcePath -Destination (Join-Path $save 'source.wh.cpp')}
 if($flyout){
  $flyout.SetValue('Disabled',1,[Microsoft.Win32.RegistryValueKind]::DWord)
  $flyoutSettings.SetValue('actionCenter.horizontalAlignment','windowsDefault',[Microsoft.Win32.RegistryValueKind]::String)
  $flyoutSettings.SetValue('actionCenter.horizontalShift',0,[Microsoft.Win32.RegistryValueKind]::DWord)
  if($patchedSource){Copy-Item -LiteralPath $original.FullName -Destination $sourcePath -Force}
  if($library -match '_rime_anchor_'){$flyout.SetValue('LibraryFileName',[string]$restore.LibraryFileName,[Microsoft.Win32.RegistryValueKind]::String)}
 }
 # Restore the complete original snapshot. Do not re-add alignment, hover, frame or clock overrides.
 foreach($name in @($styler.GetValueNames())){$styler.DeleteValue($name,$false)}
 foreach($property in $baseline.Settings.PSObject.Properties){$styler.SetValue($property.Name,$property.Value)}
 if($styler.GetValueNames().Count -ne @($baseline.Settings.PSObject.Properties).Count){throw 'Taskbar setting count did not match the original backup.'}
 foreach($property in $baseline.Settings.PSObject.Properties){if($styler.GetValue($property.Name) -ne $property.Value){throw "Original setting verification failed: $($property.Name)"}}
 foreach($key in @($flyout,$stylerMod)){
  if(-not $key){continue}
  $now=[int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
  $key.SetValue('SettingsChangeTime',[Math]::Max($now,[int]$key.GetValue('SettingsChangeTime',0)+1),[Microsoft.Win32.RegistryValueKind]::DWord)
 }
 Write-Host "Restored exact original taskbar settings from $($baselineFile.Name). No custom alignment or flyout positioning retained. Backup: $save"
}finally{foreach($key in @($styler,$flyout,$stylerMod,$flyoutSettings)){if($key){$key.Dispose()}}}
if(-not $NoRestartExplorer){Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue;Start-Process explorer.exe -WindowStyle Hidden;Write-Host 'Restarted Explorer to clear previously loaded hooks.'}else{Write-Host 'Restart Explorer or sign out to clear previously loaded hooks.'}
