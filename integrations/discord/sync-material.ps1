# Syncs Material Discord accents and corner rounding to Rime appearance settings.
# Watches rime's wallpaper-theme.json and rewrites --accent-hue/saturation/lightness
# in MaterialDiscord.theme.css. Equicord hot-reloads the theme when the file changes.
#
# Usage: powershell -ExecutionPolicy Bypass -File sync-material.ps1 [-Once]

param(
 [switch]$Once,
 [switch]$SkipAccent,
 [string]$AccentKey = '--nord-8',
 [string]$AccentHex,
 [ValidateRange(0,200)][Nullable[int]]$Roundedness,
 [string]$GlassFile,
 [string]$AppearanceFile = (Join-Path $env:USERPROFILE '.glzr\zebar\rime\bar-appearance.json'),
 [string]$PaletteFile = (Join-Path $env:USERPROFILE '.glzr\zebar\rime\wallpaper-theme.json'),
 [string]$ThemeFile = (Join-Path $env:APPDATA 'Equicord\themes\MaterialDiscord.theme.css'),
 [string]$LogFile = (Join-Path $env:LOCALAPPDATA 'rime\discord-sync.log')
)
$ErrorActionPreference = 'Stop'

# The official download is Material-Discord.theme.css; accept any name in any client mod's themes folder.
if (-not $PSBoundParameters.ContainsKey('ThemeFile') -and -not (Test-Path -LiteralPath $ThemeFile)) {
    $found = foreach ($client in 'Equicord','Vencord','Vesktop','equibop') {
        $folder = Join-Path $env:APPDATA "$client\themes"
        if (Test-Path -LiteralPath $folder) {
            Get-ChildItem -LiteralPath $folder -Filter *.css -File -ErrorAction SilentlyContinue | Where-Object {
                ($_.Name -replace '[-_ ]','') -like 'materialdiscord*' -or
                ((Get-Content -LiteralPath $_.FullName -TotalCount 15 -ErrorAction SilentlyContinue) -join "`n") -match '@name\s+Material[\s-]*Discord'
            }
        }
    }
    $pick = $found | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if ($pick) { $ThemeFile = $pick.FullName }
}

New-Item -ItemType Directory -Force (Split-Path $LogFile) | Out-Null

function Log($msg) {
    $line = "$(Get-Date -Format s) $msg"
    try { Add-Content -Path $LogFile -Value $line -Encoding utf8 } catch {}
}

function Convert-HexToHsl([string]$hex) {
    $hex = $hex.TrimStart('#')
    $r = [Convert]::ToInt32($hex.Substring(0,2),16) / 255.0
    $g = [Convert]::ToInt32($hex.Substring(2,2),16) / 255.0
    $b = [Convert]::ToInt32($hex.Substring(4,2),16) / 255.0
    $max = [Math]::Max($r,[Math]::Max($g,$b)); $min = [Math]::Min($r,[Math]::Min($g,$b))
    $l = ($max + $min) / 2; $d = $max - $min
    $h = 0; $s = 0
    if ($d -ne 0) {
        $s = if ($l -gt 0.5) { $d / (2 - $max - $min) } else { $d / ($max + $min) }
        if ($max -eq $r)     { $h = (($g - $b) / $d) % 6 }
        elseif ($max -eq $g) { $h = (($b - $r) / $d) + 2 }
        else                 { $h = (($r - $g) / $d) + 4 }
        $h = $h * 60; if ($h -lt 0) { $h += 360 }
    }
    [pscustomobject]@{ H = [Math]::Round($h); S = [Math]::Round($s*100,1); L = [Math]::Round($l*100,1) }
}

# Only this block is replaced/removed. Existing imports, custom CSS and rounding survive.
function Set-GlassMaterial([string]$css, $glass) {
    $pattern = '(?s)/\* Rime glass: start \*/.*?/\* Rime glass: end \*/(?:\r?\n)?'
    if ($glass.style -eq 'material') { return [regex]::Replace($css,$pattern,'') }
    if ($glass.style -notin @('frost','liquid')) { throw 'Unknown Discord glass style' }
    if (-not $glass.image) { Log 'Glass wallpaper unavailable; retaining the previous background'; return $css }
    if ($glass.image.Length -gt 2097152 -or $glass.image -notmatch '^data:image/jpeg;base64,[A-Za-z0-9+/=]+$') { throw 'Invalid Discord glass wallpaper data' }
    if ($glass.noise.Length -gt 65536 -or $glass.noise -notmatch '^data:image/png;base64,[A-Za-z0-9+/=]+$') { throw 'Invalid Discord grain image data' }
    $tone = if($glass.tone -match '^#[0-9a-fA-F]{6}$'){$glass.tone}else{'#20232b'}
    $tint = [Math]::Max(10,[Math]::Min(90,[int]$glass.tint))
    $surface = [Math]::Min(90,$tint+10)
    $card = [Math]::Min(95,$tint+20)
    $liquid = $glass.style -eq 'liquid'
    $shine = if($liquid){'linear-gradient(135deg,rgba(255,255,255,.16),transparent 32%,transparent 65%,rgba(255,255,255,.045))'}else{'linear-gradient(transparent,transparent)'}
    $rim = if($liquid){'inset 0 1px 0 rgba(255,255,255,.16), inset 0 -1px 0 rgba(255,255,255,.035)'}else{'none'}
    $nl = if($css.Contains("`r`n")){"`r`n"}else{"`n"}
    $block = @"
/* Rime glass: start */
:root, .theme-dark, .theme-light {
 --rime-glass-tone: $tone;
 --rime-glass-base: color-mix(in srgb, var(--rime-glass-tone) $tint%, transparent);
 --rime-glass-surface: color-mix(in srgb, var(--rime-glass-tone) $surface%, transparent);
 --rime-glass-card: color-mix(in srgb, var(--rime-glass-tone) $card%, transparent);
 --rime-glass-wallpaper: url("$($glass.image)");
 --rime-glass-noise: url("$($glass.noise)");
 --app-bg: transparent !important;
 --main-color: transparent !important;
 --main-alt: transparent !important;
 --chat-color: transparent !important;
 --server-color: transparent !important;
 --background-primary: transparent !important;
 --background-secondary: transparent !important;
 --background-tertiary: transparent !important;
 --background-base-lowest: transparent !important;
 --background-base-lower: transparent !important;
 --background-base-low: var(--rime-glass-card) !important;
 --message-color: var(--rime-glass-surface) !important;
 --message-color-alt: var(--rime-glass-surface) !important;
 --message-color-hover: var(--rime-glass-card) !important;
 --card-color-filled: var(--rime-glass-card) !important;
 --card-color-alt: var(--rime-glass-surface) !important;
 --sidebar-panel-color: var(--rime-glass-card) !important;
 --main-textarea-color: var(--rime-glass-card) !important;
 --main-textarea-inner-color: var(--rime-glass-card) !important;
 --input-color: var(--rime-glass-card) !important;
 --popout-color: color-mix(in srgb, var(--rime-glass-tone) 94%, #242933) !important;
 --rime-glass-rim: $rim;
}
.theme-light { --rime-glass-tone: color-mix(in srgb, $tone 12%, #f3f5fa); }
#app-mount {
 background-color: var(--rime-glass-tone) !important;
 background-image: var(--rime-glass-noise), $shine, linear-gradient(var(--rime-glass-base),var(--rime-glass-base)), var(--rime-glass-wallpaper) !important;
 background-size: 96px 96px, cover, cover, cover !important;
 background-position: center !important;
 background-repeat: repeat, no-repeat, no-repeat, no-repeat !important;
}
#app-mount :is([class*="chatContent_"], [class*="sidebarList_"], [class*="privateChannels_"], [class*="chat_"]) { background-color: transparent !important; }
#app-mount :is([class*="messageListItem_"], [class*="channelTextArea_"], [class*="panels_"], [class*="sidebarList_"]) { box-shadow: var(--rime-glass-rim); }
/* Rime glass: end */
"@
    $block=$block.Replace("`r`n","`n").Replace("`n",$nl)
    if([regex]::IsMatch($css,$pattern)){return [regex]::Replace($css,$pattern,[Text.RegularExpressions.MatchEvaluator]{param($match) $block+$nl})}
    return $css.TrimEnd()+$nl+$nl+$block+$nl
}

function Sync {
    if (-not (Test-Path -LiteralPath $ThemeFile)) { return }
    $palette = $null
    try { $palette = Get-Content -Raw -LiteralPath $PaletteFile -ErrorAction Stop | ConvertFrom-Json } catch {}
    $hex = if($AccentHex){$AccentHex}elseif($palette){$palette.$AccentKey}
    if (-not $hex -and $palette) { $hex = $palette.'--nord-10' }
    $radius = $Roundedness
    if ($null -eq $radius) {
        try {
            $appearance = Get-Content -Raw -LiteralPath $AppearanceFile -ErrorAction Stop | ConvertFrom-Json
            $value = $appearance.radius
            if ($null -ne $value -and $value -is [ValueType] -and [double]$value -ge 0 -and [double]$value -le 200) { $radius = [int]$value }
        } catch {}
    }
    $css = [IO.File]::ReadAllText($ThemeFile)
    $new = $css
    $details = @()
    if (-not $SkipAccent -and $hex -match '^#[0-9a-fA-F]{6}$') {
        $hsl = Convert-HexToHsl $hex
        foreach($variable in @('hue','saturation','lightness')) {
            if($css -notmatch "--accent-${variable}\s*:"){throw "Material theme is missing --accent-$variable"}
        }
        $h=$hsl.H.ToString([Globalization.CultureInfo]::InvariantCulture)
        $s=$hsl.S.ToString([Globalization.CultureInfo]::InvariantCulture)
        $l=$hsl.L.ToString([Globalization.CultureInfo]::InvariantCulture)
        $new = $new -replace '(--accent-hue:\s*)[^;]+;',        "`${1}$h;" `
                    -replace '(--accent-saturation:\s*)[^;]+;', "`${1}$s%;" `
                    -replace '(--accent-lightness:\s*)[^;]+;',  "`${1}$l%;"
        $details += "accent $hex -> hsl($($hsl.H), $($hsl.S)%, $($hsl.L)%)"
    }
    if ($null -ne $radius) {
        $scale = ([double]$radius / 100).ToString('0.##',[Globalization.CultureInfo]::InvariantCulture)
        $nl = if($css.Contains("`r`n")){"`r`n"}else{"`n"}
        # An owned trailing block avoids compounding previous syncs or altering custom CSS.
        # These are Material's supported surface variables, not a blanket border-radius rule.
        $variables = [ordered]@{
            'message-radius' = '18px'; 'media-radius' = '10px'
            'card-radius' = '8px'; 'card-radius-big' = '18px'
            'popout-radius' = '8px'; 'popout-radius-big' = '18px'; 'tooltip-radius' = '8px'
            'button-radius' = 'var(--button-height, 40px) / 2'
            'input-radius' = 'var(--input-height, 40px) / 2'
            'main-textarea-radius' = 'var(--main-textarea-height, 54px) / 2'
            'sidebar-panel-radius-big' = 'var(--main-textarea-height, 54px) / 2'
            'sidebar-panel-radius-small' = '4px'; 'avatar-radius' = '50%'
        }
        $rules = foreach($entry in $variables.GetEnumerator()) {
            $value = if($radius -eq 0){'0px'}else{"calc($($entry.Value) * $scale)"}
            "    --$($entry.Key): $value;"
        }
        $block = '/* Rime roundedness: start */' + $nl + ':root, .theme-dark, .theme-light {' + $nl + ($rules -join $nl) + $nl + '}' + $nl + '/* Rime roundedness: end */'
        # DM rows have their own locally defined density radius; root-only overrides do not win.
        # Match stable class prefixes / list identity rather than Discord's changing hash suffixes.
        $dmScope = ':is([class*="privateChannels_"], [data-list-id="private-channels"])'
        $dmRows = ':is([class*="channel_"], [class*="interactive_"], [class*="interactiveSelected_"], a[href^="/channels/@me/"])'
        $dmRadius = if($radius -eq 0){'0px'}else{"calc(var(--rime-dm-base-radius, 24px) * $scale)"}
        $dmRules = @(
            "$dmScope { --rime-dm-base-radius: 24px; --rime-dm-radius: $dmRadius; --channel-radius: var(--rime-dm-radius) !important; }"
            ".density-default $dmScope { --rime-dm-base-radius: 21px; }"
            ".density-compact $dmScope { --rime-dm-base-radius: 20px; }"
            "$dmScope $dmRows { border-radius: var(--rime-dm-radius) !important; }"
        ) -join $nl
        $block = $block.Replace('/* Rime roundedness: end */',$dmRules + $nl + '/* Rime roundedness: end */')
        # Material draws corner-filling pseudo-elements between consecutive messages.
        # Those overlap translucent glass and darken the text row. Join real message
        # surfaces directly: only the outside of the author's group stays rounded.
        $messageRow = '#app-mount [class*="messageListItem_"]'
        $message = '> [class*="message_"]'
        $messageRules = @(
            "$messageRow $message { border-radius: var(--message-radius) !important; }"
            "$messageRow $message`:not([class*=`"groupStart_`"]) { border-top-left-radius: 0 !important; border-top-right-radius: 0 !important; }"
            "$messageRow`:has(+ [class*=`"messageListItem_`"] > [class*=`"message_`"]:not([class*=`"groupStart_`"])) $message { border-bottom-left-radius: 0 !important; border-bottom-right-radius: 0 !important; }"
            "$messageRow $message`:not([class*=`"groupStart_`"])::before, $messageRow $message`:not([class*=`"groupStart_`"])::after { content: none !important; }"
            "$messageRow { box-shadow: none !important; }"
            # Negative continuation margins stack translucent surfaces into a thick
            # dark strip. Keep them adjacent and draw a single, subtle 1px rule.
            "$messageRow`:has(> [class*=`"message_`"]:not([class*=`"groupStart_`"])) { margin-top: 0 !important; }"
            "$messageRow $message`:not([class*=`"groupStart_`"] ) { margin-top: 0 !important; padding-top: 4px !important; border-top: 1px solid rgb(0 0 0 / 12%) !important; box-shadow: none !important; }"
            "$messageRow`:has(+ [class*=`"messageListItem_`"] > [class*=`"message_`"]:not([class*=`"groupStart_`"])) { margin-bottom: 0 !important; }"
            "$messageRow`:has(+ [class*=`"messageListItem_`"] > [class*=`"message_`"]:not([class*=`"groupStart_`"])) $message { margin-bottom: 0 !important; padding-bottom: 4px !important; }"
        ) -join $nl
        $block = $block.Replace('/* Rime roundedness: end */',$messageRules + $nl + '/* Rime roundedness: end */')
        # Settings use a hardcoded pill radius, in both legacy and newer sidebar layouts.
        $settingsScope = ':is([class*="standardSidebarView_"], [class*="sidebarRegion_"], [class*="sidebarScrollable_"], [class*="modalContent_"] [class*="sidebar_"], [class*="sidebar_"]:has([class*="navScroller_"]))'
        $settingsRows = ':is([class*="side_"] [class*="item_"], [class*="nav_"] [class*="item_"], [role="tablist"] [role="tab"])'
        $settingsRadius = if($radius -eq 0){'0px'}else{"calc(20px * $scale)"}
        $settingsRule = "$settingsScope $settingsRows, $settingsScope $settingsRows > [class*=`"selectedBackground_`"] { border-radius: $settingsRadius !important; }"
        $block = $block.Replace('/* Rime roundedness: end */',$settingsRule + $nl + '/* Rime roundedness: end */')
        # Shape the picture, not its wrapper: status rings, badges and decorations stay outside the clip.
        # Expand only the white avatar-mask base; retain black status cutouts and the mask reference.
        $thumbnailRules = @(
            'img[class*="avatar_"], [class*="avatarStack_"] > img, [class*="avatar_"] > svg image { border-radius: var(--avatar-radius) !important; clip-path: inset(0 round var(--avatar-radius)); }'
            'mask[id^="svg-mask-avatar"] > rect[fill="white"] { rx: 0; ry: 0; }'
            'mask[id^="svg-mask-avatar"] > circle[fill="white"] { r: 100%; }'
            ':is([data-list-id="guildsnav"], [class*="guilds_"]) :is([class*="listItem_"], [data-list-item-id]) :is([class*="wrapper_"], [class*="childWrapper_"], img[class*="icon_"]) { border-radius: var(--avatar-radius) !important; }'
        ) -join $nl
        $block = $block.Replace('/* Rime roundedness: end */',$thumbnailRules + $nl + '/* Rime roundedness: end */')
        # Material gives an open server folder the avatars' percentage radius, which turns a tall shape into an
        # oval. Use pixels: half a 40px server icon plus the 4px around it, so both curves run parallel.
        $folderRadius = if($radius -eq 0){'0px'}else{"calc(20px * $scale + 4px)"}
        $folderRule = ':is([data-list-id="guildsnav"], [class*="guilds_"]) [class*="folderGroupBackground_"] { border-radius: '+$folderRadius+' !important; }'
        $block = $block.Replace('/* Rime roundedness: end */',$folderRule + $nl + '/* Rime roundedness: end */')
        $pattern = '(?s)/\* Rime roundedness: start \*/.*?/\* Rime roundedness: end \*/'
        if([regex]::IsMatch($new,$pattern)) { $new = [regex]::Replace($new,$pattern,[Text.RegularExpressions.MatchEvaluator]{param($match) $block}) }
        else { $new += $nl + $nl + $block + $nl }
        $details += "roundedness $radius%"
    }
    $materialFile = if($GlassFile){$GlassFile}else{Join-Path ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($AppearanceFile))) 'discord-material.json'}
    if(Test-Path -LiteralPath $materialFile){
        $glass = [IO.File]::ReadAllText($materialFile) | ConvertFrom-Json
        $new = Set-GlassMaterial $new $glass
        $details += "material $($glass.style)"
    }
    if ($new -ne $css) {
        $temp = $ThemeFile + '.rime-' + [Guid]::NewGuid().ToString('N') + '.tmp'
        try {
            [IO.File]::WriteAllText($temp, $new, (New-Object Text.UTF8Encoding($false)))
            [IO.File]::Replace($temp,$ThemeFile,[NullString]::Value)
        } finally { if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp} }
        Log ($details -join '; ')
    }
}

# All invocations targeting this theme serialize, including manual watch/Once runs.
$sha=[Security.Cryptography.SHA256]::Create()
try{$key=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes([IO.Path]::GetFullPath($ThemeFile).ToLowerInvariant()))).Replace('-','')}finally{$sha.Dispose()}
$mutex=New-Object Threading.Mutex($false, "Local\RimeDiscordMaterial-$key")
function Invoke-Sync {
 $owned=$false
 try {
  try{$owned=$mutex.WaitOne(5000)}catch [Threading.AbandonedMutexException]{$owned=$true}
  if($owned){Sync}
 }finally{if($owned){$mutex.ReleaseMutex()}}
}
$watcher=$null
try {
 Invoke-Sync
 if(-not $Once){
  if(-not (Test-Path -LiteralPath (Split-Path $PaletteFile))){throw 'Palette directory does not exist; install Rime before starting watch mode.'}
  $watcher=New-Object IO.FileSystemWatcher (Split-Path $PaletteFile), (Split-Path $PaletteFile -Leaf)
  $watcher.NotifyFilter=[IO.NotifyFilters]'LastWrite, FileName, Size'
  Log "watching $PaletteFile"
  while($true){$null=$watcher.WaitForChanged([IO.WatcherChangeTypes]::All,30000);Start-Sleep -Milliseconds 150;try{Invoke-Sync}catch{Log $_.Exception.Message}}
 }
}catch{Log $_.Exception.Message;throw}
finally{if($watcher){$watcher.Dispose()};$mutex.Dispose()}
