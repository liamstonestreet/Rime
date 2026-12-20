param([switch]$Checks)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$target=@('/target:winexe',('/out:'+(Join-Path $PSScriptRoot 'RimeRuntime.exe')))
$checksSource=@()
if($Checks){New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'checks') | Out-Null;$target=@('/target:exe','/main:SpotifyRepairChecks',('/out:'+(Join-Path $PSScriptRoot 'checks\SpotifyRepairChecks.exe')));$checksSource=@((Join-Path $PSScriptRoot 'SpotifyRepairChecks.cs'))}
& $compiler /nologo @target /platform:x64 /optimize+ /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'RimeRuntime.cs') (Join-Path $PSScriptRoot 'SpotifyRepair.cs') (Join-Path $PSScriptRoot '..\shared\ProcessList.cs') @checksSource
if($LASTEXITCODE -ne 0){throw 'Runtime build failed'}
