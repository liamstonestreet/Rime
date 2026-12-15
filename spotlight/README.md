# Rime Spotlight

Type in the bar's search field, click its magnifier for floating search, or use Ctrl+Space when enabled. Up/Down selects, Enter opens, Escape dismisses; Tab completes a command and Ctrl+C copies a result.

## Configuration

Open **Configure > Spotlight** in Control Center. Changes use **Apply Spotlight settings**:

- Enable/disable the default Ctrl+Space shortcut. Rime edits only its owned GlazeWM binding, preserves other bindings, rejects conflicts, and retains this choice during installation. Explicit launches and the bar search remain available when the shortcut is off.
- Choose automatic apps, running windows, files/folders, web fallback and calculator suggestions. Explicit slash commands remain available even when their automatic source is off.
- Set file-search folders, one per line. Desktop, Documents and Downloads are portable tokens; environment variables and full paths are accepted. Blank searches no folders. Existing dependency/system/reparse-point exclusions and scan limits still apply.
- Choose Google, DuckDuckGo or Bing, maximum results (5-20), and floating width (480-1000 logical pixels, constrained to the monitor). Width applies when opening the floating window.
- Select `/openall` apps using the separate **Save app list** button. `/closeall` immediately terminates workspace apps and can lose unsaved changes.

The local `spotlight-settings.json` is ignored by Git. A debounced watcher updates the running helper, cancels obsolete queries and invalidates the file cache without restarting. Apply runs configuration writes and the GlazeWM reload off the CC UI thread. The bar field's visibility/position remain in **Bar widgets & layout**; shared font, corners and motion are in Appearance.

## Search behavior

Search apps, running windows, local files/folders, URLs, calculations and Windows Settings. Type `/help` for commands, including `/apps`, `/files`, `/folders`, `/windows`, `/calc`, `/web`, `/settings`, `/copy`, `/openall`, `/closeall` and `/refresh`. `/refresh` refreshes app/window discovery and the file cache.

The bar uses an authenticated loopback WebSocket to the resident helper. The native floating/dropdown windows use acrylic where Windows supports it. Search performance still needs separate profiling; these configuration controls do not claim to fix its existing lag.

Build with `powershell -NoProfile -ExecutionPolicy Bypass -File spotlight/build.ps1`. For isolated checks, add `-Checks`, then run `spotlight/checks/SpotlightChecks.exe --check`. They cover shortcut patching/conflicts, settings bounds, source switches, commands, file fixtures and layout without changing live bindings or opening apps.
