# Spotlight

Use Ctrl+Space for the floating launcher, or type in the bar. The same providers and commands work in both.

Type an app name, a calculation (`sqrt(144) + 8`), a conversion (`5 km to mi`), a local file path, or a website address. Ordinary text finds apps, matching running windows and files, with a web-search action underneath. Empty search retains the existing recent-app ordering.

## Commands

| Command | Action |
|---|---|
| `/help` or `/` | Browse available commands; typing filters them |
| `/apps spotify` | Search installed apps |
| `/calc 20% of 150` | Calculate and copy the result with Enter |
| `/calc 32f to c` | Convert units |
| `/fetchvid`, `/fetchvid mp3`, `/fetchvid <link>` | Download a video or its sound. See [Tools](#tools) |
| `/record` | Record part of the screen, or a whole monitor, as MP4 or GIF; run it again to stop |
| `/compress`, `/compress 10mb` | Make a video fit a size limit |
| `/ocr` | Drag over text anywhere on the screen to copy it |
| `/color` | Pick a color from the screen, copy it, or use it as your accent |
| `/mictest` | Record five seconds of your microphone and hear it back |
| `/qr`, `/qr text` | Make a QR code from text, the clipboard or your browser tab |
| `/clip`, `/clip word` | Find something you copied and paste it |
| `/timer 10m pasta` | Start a countdown; `/timer` alone shows and cancels running ones |
| `/remind 5pm call mom` | One-time reminder; `/remind` alone shows and cancels waiting ones |
| `/note buy milk` | Add a line to `Documents\Rime notes.md`; `/note` alone shows recent notes |
| `/kill`, `/kill discord` | Close an app by force, frozen ones listed first |
| `/port`, `/port 3000` | See which program is listening on a port, and stop it |
| `/files report` | Find files in personal folders |
| `/folders project` | Find folders |
| `/windows discord` | Focus a running window, including other GlazeWM workspaces |
| `/web query` | Search Google in the default browser |
| `/settings sound` | Open a matching Windows Settings page |
| `/copy text` | Copy text |
| `/home`, `/desktop`, `/documents`, `/downloads` | Open a personal folder |
| `/recycle` | Open Recycle Bin |
| `/date`, `/time` | Copy the displayed local date/time |
| `/launch` | Open the apps configured in launch-apps.json |
| `/refresh` | Refresh installed apps, running windows and the file cache |
| `/lock` | Lock the Windows session |

The calculator supports parentheses, `+ - * / ^`, scientific notation, postfix percentages and factorials, `pi`, `e`, implicit multiplication, and `sqrt`, `abs`, `round`, `floor`, `ceil`, `sin`, `cos`, `tan`, `ln`, `log`, `exp`, `min`, `max`, `pow`. Trigonometric functions use radians. `20%` is `0.2`; use `20% of 150` for a percentage of an amount. Conversions cover length, mass, time, temperature, angles, and decimal/binary byte units. Currency conversion is not included.

## Tools

`/fetchvid`, `/compress` and `/record` use [yt-dlp](https://github.com/yt-dlp/yt-dlp) and [ffmpeg](https://ffmpeg.org). Rime does not include them: the first use offers to install them with WinGet for your account, or turn on **Video tools** in setup (`-VideoTools`).

- **`/fetchvid`** uses the link you type, else the video open in your browser, else a link on the clipboard. Only the visible tab of each browser window can be read, and only when you run the command. Naming a format (`mp4`, `mkv`, `webm`, `mp3`, `m4a`, `wav`, `flac`, `opus`) starts at once with your last choices. Closing the window keeps the download running. For YouTube links, the title and preview picture come straight from YouTube. Download only what you have the right to: many sites, YouTube included, restrict downloads in their terms.
- **`/compress`** uses the video selected in File Explorer, a copied video file, or one you drop or choose. It saves a new MP4 next to the original, lowering resolution and frame rate only when the size needs it.
- **`/record`** saves to `Videos\Rime` without sound. The outline and stop bar stay out of the recording.
- **`/ocr`** uses the text recognition built into Windows; the picture never leaves the PC.
- **`/color`** shows a magnifier. Arrow keys move one pixel (Shift for ten). **Use as accent** changes the current wallpaper's palette, with Undo.
- **`/mictest`** pauses music, records five seconds, plays them back and says if your level is too quiet or too loud. The recording stays in memory and is dropped after. It is the same test as **Mic test** on the Spectrum and Halo players, and needs Control Center running.
- **`/qr`** makes the code on your PC, up to about 2,900 characters.
- **`/clip`** remembers up to 100 copied texts, pictures and files (24 MB), in memory only: nothing is written to disk, and it clears when Rime restarts. Items that password managers mark as private are skipped. From floating Spotlight, Enter pastes into the window you were using; from the bar it copies. Turn it off in **Control Center > Configure > Spotlight**.
- **`/timer`** reads `10m`, `1h30m`, `25:00` or a plain number of minutes. While one runs, the bar counts it down beside the clock; click it to see or cancel your timers. **`/remind`** reads `5pm`, `in 20m`, `tomorrow 9am`, `friday at 3` or `dec 28 2pm`, before or after the text. Both are kept in `reminders.json`, so they outlive a reload or restart; one that came due while the PC was off shows when Rime starts. Alerts stay until you answer them.
- **`/note`** writes plain Markdown, grouped by day. Undo only works while nothing was added after the note.
- **`/kill`** and **`/port`** ask for a second Enter, because unsaved work is lost. Windows' own processes, GlazeWM and Rime can't be ended this way, and neither can apps running as administrator.

Tool choices are kept in `tool-settings.json` beside the helpers. Reloading Rime stops a download, compression or recording in progress.

## Keyboard

- Up/Down chooses a result; Enter opens it or copies a calculation.
- Tab completes a selected command into the search field.
- Ctrl+C copies the selected result when no input text is selected; normal text selection still copies normally.
- Ctrl+Enter searches the current query on the web.
- Escape closes the launcher/dropdown.

Command completion stays synchronized between the native dropdown and the originating bar. Responses from older requests or another monitor do not overwrite the current text.

## Search scope and efficiency

File-name search covers Desktop, Documents and Downloads. It builds a background cache on demand, limited to 50,000 entries, a two-second scanning budget and eight directory levels. Hidden/system entries, reparse points and dependency trees such as node_modules/.git are skipped. A directory enumeration already in progress can take longer if Windows storage is slow. This is a bounded personal-folder search, not a complete disk/content index. The cache expires after two minutes; `/refresh` invalidates it. Direct local paths support `~` and environment variables.

Running windows are refreshed when the launcher opens. GlazeWM provides the window IDs and workspace-aware activation; a native window-list fallback is used if GlazeWM is unavailable. File results use cancellation and query versions so old searches cannot replace newer results. Navigation does not reread the app catalog.

Settings commands use Microsoft's documented [ms-settings URI targets](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings). Web searches only leave the machine after selecting the web action. No typed text is interpreted as a shell command.

## Checks

Build with `powershell -ExecutionPolicy Bypass -File spotlight/build.ps1 -Checks`, then run `spotlight/checks/SpotlightChecks.exe --check`. Tests use temporary fixture files and synthetic results; they do not execute launcher actions or change the clipboard. `--render <png> <query>` and `--render-dropdown <png> <query>` create isolated previews. Spotlight and CC share `shared/ScrollChrome.cs` for their slim, fixed-gutter scrollbars.
