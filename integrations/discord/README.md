# Discord Material accent sync

For Equicord with `MaterialDiscord.theme.css` already installed and enabled. Rime does not install a Discord client modification or theme.

Enable **Appearance → Colors → Sync Discord Material accent**, then Apply Discord settings. Sync is off by default, and missing themes are skipped without affecting any other client. The installer copies `sync-material.ps1` into the installed pack. After wallpaper-indicator transitions, Control Center queues a hidden, one-shot PowerShell sync off the UI thread. It reads the installed pack's `wallpaper-theme.json`, selects the configured primary (`--nord-8`), secondary (`--nord-7`), or custom HEX accent (fallback `--nord-10`), and updates the theme's `--accent-hue`, `--accent-saturation`, and `--accent-lightness`. Equicord must reload the changed theme for the change to become visible.

Default target: `%APPDATA%\Equicord\themes\MaterialDiscord.theme.css`. Missing themes are skipped. Disable Match wallpaper colors and the absent palette is also skipped; the existing Discord accent is retained. This integrates accent colors only, not the complete wallpaper material or a synchronized Discord animation.

No persistent PowerShell watcher is started by Rime. Requests are coalesced and serialized; shutdown prevents new launches. Manual invocations targeting the same theme also share a named mutex. Standalone watch mode remains available by omitting `-Once`.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\integrations\discord\sync-material.ps1 -Once
```

The script accepts `-PaletteFile`, `-ThemeFile`, and `-LogFile` overrides. Logs: `%LOCALAPPDATA%\rime\discord-sync.log`; launch failures also appear in the pack's `wallpaper.log`.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\integrations\discord\check.ps1` for isolated CSS/palette fixture checks. These tests do not access Discord, change wallpaper, or modify the real theme. Live Equicord reload needs verification after installation.
