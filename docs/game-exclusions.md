# Game windows and workspaces

Rime keeps detected game windows **managed by GlazeWM and floating**, so they do not tile but participate in normal workspace visibility, focus, movement and taskbar behavior.

- New games default to workspace **6** when workspace assignment is enabled. An explicit matching app/workspace rule takes precedence.
- Assignment happens on launch, not continuously. Move a running game to another workspace with the normal GlazeWM bindings; it stays there.
- Floating uses `--centered=false --shown-on-top=false`, preserving the game's position rather than centering or making it always on top. The runtime does not replace an existing fullscreen or minimized state.
- Steam-library/Steam-child games, Prism Minecraft instances and known game executables are detected through the existing read-only game classifier. Known Overwatch/Valorant/Minecraft rules float at initial management as well.
- Managed game windows use their actual workspace and GlazeWM ID in the taskbar. A native workspace-6 fallback remains for explicitly ignored/unmanaged games; those cannot have normal GlazeWM workspace ownership.
- The native game observer no longer switches workspaces automatically. Startup's quiet assignment behavior still applies.
- Game-focused Alt-indicator suppression and fullscreen-only bar/frame suppression remain unchanged.

Installation replaces only the `BEGIN/END RIME GAME IGNORE RULES` block with Rime's floating rules. Custom ignore rules outside that block are preserved and can still override management. Relaunch games that were already open and ignored after installing; changing a rule does not automatically reattach an ignored window.

Use the normal app rules/pinning controls to choose another launch workspace for a game. Exclusive fullscreen applications may still react differently to workspace changes; try a windowed or borderless game first.

Checks: `scripts/game-rules-check.ps1` verifies fresh/upgrade config migration without touching live files; Control Center policy checks cover default/custom placement, manual moves, temporary re-registration and preserved fullscreen/minimized state; taskbar browser checks cover a game moved from the native workspace-6 fallback to a managed workspace.
