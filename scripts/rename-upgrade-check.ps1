$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\legacy-upgrade.ps1')
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('rime-upgrade-check-'+[Guid]::NewGuid().ToString('N'))
try {
 $source=Join-Path $fixture 'legacy';$target=Join-Path $fixture 'current'
 New-Item -ItemType Directory -Force $source,$target,(Join-Path $source 'presets\Nature') | Out-Null
 [IO.File]::WriteAllText((Join-Path $source 'bar-appearance.json'),'{"radius":0,"grain":10}')
 [IO.File]::WriteAllText((Join-Path $source 'bridge-tokens.json'),'{"center":"fixture"}')
 [IO.File]::WriteAllText((Join-Path $source 'zpack.json'),'{"name":"legacy"}')
 [IO.File]::WriteAllText((Join-Path $source 'presets\Nature\example.txt'),'wallpaper fixture')
 [IO.File]::WriteAllText((Join-Path $target 'bar-appearance.json'),'{"radius":45}')
 Copy-RimeLegacySettings $source $target;Copy-RimeLegacySettings $source $target
 if([IO.File]::ReadAllText((Join-Path $target 'bar-appearance.json')) -ne '{"radius":45}'){throw 'Existing settings overwritten'}
 if(-not (Test-Path -LiteralPath (Join-Path $target 'bridge-tokens.json')) -or -not (Test-Path -LiteralPath (Join-Path $target 'presets\Nature\example.txt'))){throw 'Tokens/preset files lost'}
 if(Test-Path -LiteralPath (Join-Path $target 'zpack.json')){throw 'Old pack descriptor copied'}
 $pathJson='{"folder":"C:\\repo\\nord-custom\\presets"}'
 $pathResult=Convert-RimeLegacyPaths $pathJson 'C:\repo\nord-custom' 'C:\repo\rime'
 if(($pathResult | ConvertFrom-Json).folder -ne 'C:\repo\rime\presets'){throw 'Old source wallpaper path not migrated'}
 $text='shell-exec "C:\old\NordRuntime.exe" # BEGIN NORD GAME IGNORE RULES'
 $converted=Convert-RimeLegacyConfig $text
 if($converted -notmatch 'RimeRuntime.exe' -or $converted -notmatch 'BEGIN RIME GAME' -or (Convert-RimeLegacyConfig $converted) -ne $converted){throw 'Legacy startup migration not stable'}
 $rejected=$false;try{Copy-RimeMissingFiles $source (Join-Path $source 'nested')}catch{$rejected=$true};if(-not $rejected){throw 'Recursive migration accepted'}
 Write-Output 'PASS: legacy settings/tokens/presets copied without overwrites; descriptor excluded; startup conversion idempotent; nested destination rejected. Fixture only.'
} finally {
 $resolved=[IO.Path]::GetFullPath($fixture)
 $temp=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
 if($resolved.StartsWith($temp,[StringComparison]::OrdinalIgnoreCase) -and (Split-Path $resolved -Leaf).StartsWith('rime-upgrade-check-')){Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue}
}
