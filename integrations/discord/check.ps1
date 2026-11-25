$ErrorActionPreference='Stop'
$fixture=Join-Path $PSScriptRoot ('check-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $fixture | Out-Null
$palette=Join-Path $fixture 'palette.json';$theme=Join-Path $fixture 'theme.css';$log=Join-Path $fixture 'sync.log'
$culture=[Threading.Thread]::CurrentThread.CurrentCulture
try {
 [Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]'fr-FR'
 [IO.File]::WriteAllText($theme,':root { --accent-hue: 7; --accent-saturation: 8%; --accent-lightness: 9%; --keep: red; }')
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#ff0000"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -LogFile $log
 $result=[IO.File]::ReadAllText($theme)
 if($result -notmatch '--accent-hue: 0;' -or $result -notmatch '--accent-saturation: 100%;' -or $result -notmatch '--accent-lightness: 50%;' -or $result -notmatch '--keep: red;'){throw 'Red conversion/preservation failed'}
 $stamp=[IO.File]::GetLastWriteTimeUtc($theme)
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -LogFile $log
 if([IO.File]::GetLastWriteTimeUtc($theme) -ne $stamp){throw 'Unchanged theme was rewritten'}
 [IO.File]::WriteAllText($palette,'{"--nord-10":"#808080"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -LogFile $log
 if([IO.File]::ReadAllText($theme) -notmatch '--accent-lightness: 50\.2%;'){throw 'Fallback or invariant number formatting failed'}
 $before=[IO.File]::ReadAllText($theme)
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#ff0000invalid"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -LogFile $log
 if([IO.File]::ReadAllText($theme) -ne $before){throw 'Invalid color changed theme'}
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile (Join-Path $fixture 'missing.css') -LogFile $log
 Write-Output 'PASS: HSL conversion, fallback, French locale, idempotence, unrelated CSS preservation, invalid color and missing theme. Fixture files only.'
}finally{
 [Threading.Thread]::CurrentThread.CurrentCulture=$culture
 # Delete only the exact files this test created, within its unique fixture directory.
 foreach($file in @($palette,$theme,$log)){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}}
 Remove-Item -LiteralPath $fixture
}
