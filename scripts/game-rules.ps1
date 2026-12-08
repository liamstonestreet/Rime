# Update only Rime's managed game block, preserving custom game/overlay exclusions.
function Set-RimeGameWindowRules([string]$Config,[string]$Rules) {
 $nl=if($Config.Contains("`r`n")){"`r`n"}else{"`n"}
 $block=$Rules.TrimEnd().Replace("`r`n","`n").Replace("`n",$nl)
 $owned=[regex]::Match($Config,'(?ms)^  # BEGIN RIME GAME (?:IGNORE|FLOAT) RULES.*?^  # END RIME GAME (?:IGNORE|FLOAT) RULES[^\r\n]*')
 if($owned.Success){return $Config.Remove($owned.Index,$owned.Length).Insert($owned.Index,$block)}
 $header=[regex]::Match($Config,'(?m)^window_rules:[ \t]*\r?\n')
 if($header.Success){return $Config.Insert($header.Index+$header.Length,$block+$nl)}
 return $Config
}
