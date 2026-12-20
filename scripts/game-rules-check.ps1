$ErrorActionPreference='Stop'
. "$PSScriptRoot\game-rules.ps1"
$rules=Get-Content "$PSScriptRoot\..\resources\game-window-rules.yaml" -Raw
foreach($nl in @("`n","`r`n")) {
 $config=("window_rules:`n  # BEGIN RIME GAME IGNORE RULES`n  - commands: ['ignore']`n    match: []`n  # END RIME GAME IGNORE RULES`n  # My exception`n  - commands: ['ignore']`n    match:`n      - window_process: { equals: 'CustomGame' }`nkeybindings: []`n").Replace("`n",$nl)
 $next=Set-RimeGameWindowRules $config $rules
 if($next.Contains('GAME IGNORE RULES') -or !$next.Contains('GAME FLOAT RULES') -or !$next.Contains('set-floating --centered=false --shown-on-top=false')){throw 'Owned exclusions did not migrate to floating'}
 if(!$next.Contains("# My exception${nl}  - commands: ['ignore']${nl}    match:${nl}      - window_process: { equals: 'CustomGame' }")){throw 'User exception was altered'}
 if((Set-RimeGameWindowRules $next $rules) -ne $next){throw 'Migration is not idempotent'}
 $fresh=Set-RimeGameWindowRules ("window_rules:${nl}keybindings: []${nl}") $rules
 if(!$fresh.Contains('GAME FLOAT RULES')){throw 'Fresh floating rules were not inserted'}
}
$commands=@([regex]::Matches($rules,"commands: \['([^']+)'\]") | ForEach-Object {$_.Groups[1].Value} | Select-Object -Unique)
if($commands.Count -ne 1){throw 'Game rules must share one floating command'}
# Floating a borderless full-screen game makes GlazeWM shrink it to fit the gaps, so the config may not
# float games by name: Rime's router floats them only when GlazeWM has tiled them.
if($rules -match '(?i)valorant|overwatch|window_process: \{ regex: ''\(\?i\)\^\((?!javaw)'){throw 'Games are floated by name in the GlazeWM config; full-screen games would be resized'}
$known=[regex]::Match((Get-Content "$PSScriptRoot\..\shared\GameWindows.cs" -Raw),'Known=new HashSet<string>\{([^}]*)\}').Groups[1].Value
$csNames=@([regex]::Matches($known,'"([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
if($csNames.Count -lt 50){throw 'The popular game list is missing'}
foreach($required in 'valorant','valorant-win64-shipping','overwatch'){if($csNames -notcontains $required){throw "$required is missing from the game list"}}
Write-Output ("PASS: {0} popular games are recognized by Rime, and the GlazeWM config floats none of them by name." -f $csNames.Count)
$runtime=Get-Content "$PSScriptRoot\..\control-center\WorkspaceLaunchPolicy.cs" -Raw
if(!$runtime.Contains('FloatingCommand="'+$commands[0]+'"')){throw 'Runtime/config floating commands diverged'}
$cli=Join-Path $env:ProgramFiles 'glzr.io\GlazeWM\cli\glazewm.exe'
if((Test-Path -LiteralPath $cli) -and (Get-Process glazewm -ErrorAction SilentlyContinue)) {
 # The explicit fresh UUID cannot select a real window: exercise parsing, never float/focus one.
 $missing=[Guid]::NewGuid().ToString()
 $arguments=@('command','--id',$missing)+$commands[0].Split(' ')
 $response=& $cli @arguments
 if($LASTEXITCODE -ne 0){throw 'Installed GlazeWM rejected the generated floating command syntax'}
 $reply=$response | ConvertFrom-Json
 if($reply.success -or $reply.error -notmatch 'No container found'){throw "Unexpected parser-only probe result: $response"}
 Write-Output 'PASS: installed GlazeWM parsed the generated command and rejected only the nonexistent target. No real window changed.'
} else {Write-Output 'SKIP: live GlazeWM parser probe requires a running installed GlazeWM.'}
Write-Output 'PASS: game ignore-to-floating migration, fresh installs, repeated installs, LF/CRLF and preservation of user exceptions. Strings only; no live config touched.'
