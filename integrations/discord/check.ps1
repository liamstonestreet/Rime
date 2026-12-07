$ErrorActionPreference='Stop'
$fixture=Join-Path $PSScriptRoot ('check-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $fixture | Out-Null
$palette=Join-Path $fixture 'palette.json';$theme=Join-Path $fixture 'theme.css';$log=Join-Path $fixture 'sync.log'
$appearance=Join-Path $fixture 'appearance.json'
[IO.File]::WriteAllText($appearance,'{}')
$culture=[Threading.Thread]::CurrentThread.CurrentCulture
try {
 [Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]'fr-FR'
 [IO.File]::WriteAllText($theme,':root { --accent-hue: 7; --accent-saturation: 8%; --accent-lightness: 9%; --keep: red; }')
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#ff0000"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 $result=[IO.File]::ReadAllText($theme)
 if($result -notmatch '--accent-hue: 0;' -or $result -notmatch '--accent-saturation: 100%;' -or $result -notmatch '--accent-lightness: 50%;' -or $result -notmatch '--keep: red;'){throw 'Red conversion/preservation failed'}
 $stamp=[IO.File]::GetLastWriteTimeUtc($theme)
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::GetLastWriteTimeUtc($theme) -ne $stamp){throw 'Unchanged theme was rewritten'}
 [IO.File]::WriteAllText($palette,'{"--nord-10":"#808080"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::ReadAllText($theme) -notmatch '--accent-lightness: 50\.2%;'){throw 'Fallback or invariant number formatting failed'}
 $before=[IO.File]::ReadAllText($theme)
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#ff0000invalid"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::ReadAllText($theme) -ne $before){throw 'Invalid color changed theme'}
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile (Join-Path $fixture 'missing.css') -AppearanceFile $appearance -LogFile $log
 # Radius sync replaces one owned block; user/imported CSS is preserved.
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#ff0000"}')
 [IO.File]::AppendAllText($theme,"`n/* user rule */ .custom { border-radius: 17px; }")
 foreach($radius in @(0,100,135,200,0)) {
  & "$PSScriptRoot/sync-material.ps1" -Once -Roundedness $radius -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
  $result=[IO.File]::ReadAllText($theme)
  if(([regex]::Matches($result,'/\* Rime roundedness: start \*/')).Count -ne 1 -or $result -notmatch '\.custom \{ border-radius: 17px; \}'){throw 'Radius sync duplicated its block or altered custom CSS'}
  if($radius -eq 0) {if(([regex]::Matches($result,'--[a-z-]+radius[a-z-]*: 0px;')).Count -ne 14){throw 'Square corners did not cover all Material surface roles'}}
  elseif($result -notmatch ('--message-radius: calc\(18px \* '+([string]([double]$radius/100)).Replace(',','.').Replace('.','\.')+'\);')){throw 'Radius factor was compounded or formatted incorrectly'}
 }
 $stamp=[IO.File]::GetLastWriteTimeUtc($theme)
 & "$PSScriptRoot/sync-material.ps1" -Once -Roundedness 0 -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::GetLastWriteTimeUtc($theme) -ne $stamp){throw 'Unchanged corners caused a theme rewrite'}
 [IO.File]::WriteAllText($appearance,'{"radius":55}')
 & "$PSScriptRoot/sync-material.ps1" -Once -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::ReadAllText($theme) -notmatch '--card-radius: calc\(8px \* 0\.55\);'){throw 'Standalone script did not read Rime roundedness'}
 Remove-Item -LiteralPath $palette
 & "$PSScriptRoot/sync-material.ps1" -Once -Roundedness 100 -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::ReadAllText($theme) -notmatch '--message-radius: calc\(18px \* 1\);'){throw 'Corners incorrectly require a wallpaper palette'}
 [IO.File]::WriteAllText($palette,'{"--nord-8":"#00ff00"}')
 & "$PSScriptRoot/sync-material.ps1" -Once -SkipAccent -Roundedness 0 -PaletteFile $palette -ThemeFile $theme -AppearanceFile $appearance -LogFile $log
 if([IO.File]::ReadAllText($theme) -notmatch '--accent-hue: 0;'){throw 'Disabled wallpaper colors applied a stale palette during radius-only sync'}
 Write-Output 'PASS: accent HSL/fallback, French locale, radius 0/55/100/135/200%, non-compounding/idempotent overrides, independent corners without a palette, CSS preservation and optional/missing theme. Fixture files only.'

}finally{
 [Threading.Thread]::CurrentThread.CurrentCulture=$culture
 # Delete only the exact files this test created, within its unique fixture directory.
 foreach($file in @($palette,$theme,$log,$appearance)){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}}
 Remove-Item -LiteralPath $fixture
}
