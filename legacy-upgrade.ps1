# Compatibility is isolated here: current code and installed helpers use Rime names.
function Resolve-RimeLegacyPack([string]$Destination,[string]$Requested) {
 if($Requested){return [IO.Path]::GetFullPath($Requested)}
 $legacy=Join-Path $env:USERPROFILE '.glzr\zebar\nord-rice'
 if([IO.Path]::GetFullPath($Destination) -ne [IO.Path]::GetFullPath($legacy) -and (Test-Path -LiteralPath $legacy)){return $legacy}
 return $null
}
function Copy-RimeMissingFiles([string]$Source,[string]$Destination) {
 if(-not $Source -or -not (Test-Path -LiteralPath $Source)){return}
 $sourceRoot=[IO.Path]::GetFullPath($Source).TrimEnd('\')
 $targetRoot=[IO.Path]::GetFullPath($Destination).TrimEnd('\')
 if($sourceRoot -eq $targetRoot){return}
 if($targetRoot.StartsWith($sourceRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Migration destination cannot be inside its source.'}
 foreach($file in Get-ChildItem -LiteralPath $sourceRoot -File -Recurse){
  $target=Join-Path $targetRoot $file.FullName.Substring($sourceRoot.Length+1)
  if(-not (Test-Path -LiteralPath $target)){New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null;Copy-Item -LiteralPath $file.FullName -Destination $target}
 }
}
function Copy-RimeLegacySettings([string]$Source,[string]$Destination) {
 if(-not $Source -or -not (Test-Path -LiteralPath $Source) -or [IO.Path]::GetFullPath($Source) -eq [IO.Path]::GetFullPath($Destination)){return}
 foreach($file in Get-ChildItem -LiteralPath $Source -File){
  if($file.Name -eq 'zpack.json' -or $file.Extension -notin '.json','.bin','.txt'){continue}
  $target=Join-Path $Destination $file.Name
  if(-not (Test-Path -LiteralPath $target)){
   if($file.Extension -eq '.json'){
    $text=[IO.File]::ReadAllText($file.FullName)
    $legacyRepo=Join-Path (Split-Path $PSScriptRoot) 'nord-custom'
    $text=Convert-RimeLegacyPaths $text $legacyRepo $PSScriptRoot
    [IO.File]::WriteAllText($target,$text,(New-Object Text.UTF8Encoding($false)))
   }else{Copy-Item -LiteralPath $file.FullName -Destination $target}
  }
 }
 Copy-RimeMissingFiles (Join-Path $Source 'presets') (Join-Path $Destination 'presets')
}
function Convert-RimeLegacyConfig([string]$Text) {
 foreach($name in 'Runtime','ControlCenter','Spotlight','WorkspaceIndicator'){$Text=$Text.Replace('Nord'+$name,'Rime'+$name)}
 $Text=$Text.Replace('# BEGIN NORD ','# BEGIN RIME ').Replace('# END NORD ','# END RIME ').Replace('nord-rice helper','rime helper')
 return $Text
}
function Stop-RimeLegacyHelpers {
 Get-Process NordRuntime -ErrorAction SilentlyContinue | ForEach-Object {Stop-Process -Id $_.Id -Force;$_.WaitForExit()}
 Get-Process NordControlCenter,NordSpotlight,NordWorkspaceIndicator -ErrorAction SilentlyContinue | ForEach-Object {Stop-Process -Id $_.Id -Force;$_.WaitForExit()}
}

function Remove-RimeLegacyStartup {
 $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
 foreach($name in @('Nord Rice Logon - '+$sid)){
  $task=Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
  if($task -and @($task.Actions | Where-Object {[IO.Path]::GetFileName($_.Execute) -eq 'NordRuntime.exe'}).Count){Unregister-ScheduledTask -TaskName $name -Confirm:$false -ErrorAction Stop}
 }
 $path=Join-Path ([Environment]::GetFolderPath('Startup')) 'Nord Rice Runtime.lnk'
 if(Test-Path -LiteralPath $path){$link=(New-Object -ComObject WScript.Shell).CreateShortcut($path);if([IO.Path]::GetFileName($link.TargetPath) -eq 'NordRuntime.exe'){Remove-Item -LiteralPath $path}}
}
function Copy-RimeLegacyProfile {
 $source=Join-Path $env:LOCALAPPDATA 'NordRice'
 $target=Join-Path $env:LOCALAPPDATA 'Rime'
 if(-not (Test-Path -LiteralPath $source)){return}
 New-Item -ItemType Directory -Force $target | Out-Null
 foreach($file in Get-ChildItem -LiteralPath $source -File | Where-Object {$_.Extension -in '.bin','.json'}){if(-not (Test-Path -LiteralPath (Join-Path $target $file.Name))){Copy-Item -LiteralPath $file.FullName -Destination $target}}
 Copy-RimeMissingFiles (Join-Path $source 'GoogleCalendar') (Join-Path $target 'GoogleCalendar')
 # Bootstrap source archives and lock-screen caches are deliberately not copied.
}

function Convert-RimeLegacyPaths([string]$Text,[string]$LegacyRepo,[string]$CurrentRepo) {
 $Text=$Text.Replace($LegacyRepo.Replace('\','\\'),$CurrentRepo.Replace('\','\\'))
 return $Text.Replace($LegacyRepo.Replace('\','/'),$CurrentRepo.Replace('\','/'))
}
