# Rime

> **BETA VERSION — Test in a virtual machine first.**
>
> Rime is under active development and has not been validated across all Windows and hardware configurations. Installation changes GlazeWM/Zebar configuration and startup behavior, and may install dependencies. Back up your existing setup before trying Rime on your main PC.

![Rime desktop with wallpaper-matched Zebar colors](resources/screenshots/desktop.png)

![Rime Configure tab with frosted surfaces and wallpaper-derived colors](resources/screenshots/configure.png)

![Rime Showcase wallpaper picker with category navigation](resources/screenshots/wallpapers.png)

A wallpaper-driven Windows rice built around **GlazeWM**, **Zebar**, and custom native helpers. Frosted surfaces, coordinated colors, workspace tools, and everyday controls in one configurable desktop.

Inspired by the feel of Caelestia, adapted to Windows. Rime is a customization layer, not a replacement for the Windows shell.

<!-- Add the full desktop walkthrough video here when ready. -->

## Install

**Try the installation in a VM before using it on your everyday desktop.**

**Option A: download and double-click.** Get `Rime-Setup.cmd` from the [latest release](https://github.com/liamstonestreet/Rime/releases/latest) and open it. If Windows SmartScreen says it "protected your PC", choose **More info > Run anyway**.

**Option B: one line in PowerShell.**

```powershell
irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1 | iex
```

Either way, the **Rime Setup** window opens. It checks your PC first (Windows, .NET, network, disk space, existing apps) and changes nothing until you choose **Install**. You then pick options such as starting Rime at sign-in, and can follow progress step by step. If something fails, you get the error, the log, and a **Try again** button. You can [read the bootstrap first](bootstrap.ps1).

Setup installs the latest published release, or the newest commit on `main` when there is no release yet. It reuses detected installations and installs missing **Node.js LTS, GlazeWM, and Zebar** through WinGet. It attempts to repair WinGet if necessary, initializes a missing GlazeWM configuration, builds the helpers, and installs Rime to:

```text
%USERPROFILE%\.glzr\zebar\rime
```

Existing Rime settings and bridge tokens are preserved. GlazeWM configuration changes are backed up. Fresh installs start with workspace categories (1 Work, 2 Chat & Media, 3 AI, 4 Code, 5 Terminal, 6 Games) that route your installed apps there: your default browser, Spotify and chat apps, Claude/ChatGPT, VS Code/IntelliJ, Windows Terminal and Steam. Workspaces 1-8 are bound to the main monitor and 9 and 0 to the second, so it opens on 9. The bar starts as floating frosted glass without an outline, with its taskbar icons and quick actions in their own groups. They also use the bundled wallpaper library. Git and Visual Studio are not required.

**Requirements:** 64-bit Windows 10/11 with .NET Framework 4.8 and its compiler, an internet connection, and permission to install missing applications. Windows may request administrator approval for dependencies. Portable/custom app locations and managed Windows policies may require manual setup.

Prefer a local installation? Download and extract this repository, then double-click `Rime-Setup.cmd` in its folder. The same window installs that folder instead of downloading. For scripted installs, run `install.ps1` directly:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -CleanDefaults
```

To update, open **Rime Setup** from the Start menu (setup adds it) or run `Rime-Setup.cmd` again. Setup always downloads the newest release, tells you whether you are up to date, and links to what's new. Updates replace Rime's code but never your settings: your bar layout, appearance, workspaces, Spotlight settings, wallpapers and connections are kept, and a copy of the settings is saved to `backups\rime-settings\snapshots` first (the 10 newest are kept). New features use their defaults until you change them. To adopt a release's new defaults instead, turn on **Start fresh with the default settings** on the Options page; your previous settings stay in the snapshot. See [installation details and options](docs/easy-install.md).

> Installation scripts and components have local checks, but the complete clean-Windows installation matrix has not yet been verified. This is an actively developed rice.

## Make it yours

Fresh installs start with Sora, wallpaper-matched frost, blur 45, brightness 30, transparency 40, grain 10, contrast 70, roundedness 135%, and Fade for CC and Notifications. Existing installs keep their saved appearance settings.

1. **Open Control Center:** hover the bar's clock to preview it, or click to pin it open.
2. **Configure the bar:** in **Configure → Bar widgets & layout**, choose what appears and where, then Apply.
3. **Choose a look:** adjust fonts, wallpaper colors, transparency, blur, contrast, grain, rounded corners, and the screen frame. CC width and maximum height are editable.
   Under **Appearance > Typography & scale**, **Browse Google Fonts** searches Google's public font repository. Select a family for a regular-style preview with editable sample text, then **Download & use**. Fonts and their licenses are saved privately in `%LOCALAPPDATA%\Rime\Fonts`, remain available after rebuilds, and do not require administrator access or a Windows font installation. Internet access is needed for new previews/downloads; an unavailable or unsupported font leaves your current font unchanged.
4. **Browse wallpapers:** hold **Right Ctrl**, browse, then release to apply. Configure → Wallpaper library selects your own folder or returns to the presets.
5. **Set up workspaces:** open **Configure > Workspace & window behavior > Workspace editor** to rename workspaces, choose monitors, add apps, and manage routing and taskbar pins. You can also pin apps from the taskbar context menu.

GlazeWM owns the workspaces and launches the recovery runtime. Start GlazeWM to start the rice; configure GlazeWM to launch at sign-in if you want Rime available after every login.

## What's included

### A bar that follows your desktop

- Per-monitor workspace numbers, a workspace taskbar, and Spotlight search.
- Arrange widgets in Left, Center, and Right zones using a draggable preview, explicit spacers, and configurable groups. Clock and workspace apps move too; fit estimates help with narrower monitors.
- Pin apps to workspaces; drag taskbar icons to reorder them. Orders persist.
- Spotify and browser media widgets, CPU/memory meters, volume, VPN status, tray access, and power controls.
- Optional quick actions for Discord microphone mute, GitHub, and an Obsidian reflection note. The reflection button appears only on PCs that have its notes folder. Discord mute requires a one-time global keybind in Discord, and the Obsidian path currently needs customization in source. [Quick action setup](docs/quick-actions.md).
- Wallpaper-derived colors, a configurable screen frame, and mixed-DPI monitor support.

### Control Center

**Appearance → Theme colors** shows extracted wallpaper swatches and editable theme colors, with HEX/RGB fields, HSL sliders, per-wallpaper adjustments, and a persistent Custom palette. Preview edits before Apply; Cancel restores the saved palette. Optional Discord Material sync is off by default and safely skips missing themes. Under **Appearance > App windows & themes > Discord**, try Frosted glass or Liquid glass with separate tint, blur and grain controls. These use a local blurred wallpaper, keep text opaque, and can be reverted with Material. [Color controls](docs/colors.md).

| Tab | Controls |
| --- | --- |
| **Menu** | Sunday-first month calendar, selectable dates, daily event/task timeline, and a compact calendar/timeline layout. |
| **Audio** | Media playback, expandable Spotify lyrics inside the media controls, clickable artwork for copying Spotify links, master volume, stereo balance, input/output devices with mute toggles, and per-app volumes. |
| **Appearance** | Theme colors, typography, glass/texture, bar style/corners/screen frame, animations, panel/indicator styles, media-player/visualizer styling, app-window themes, and lock-screen styling. |
| **Configure** | Setups (save, switch and share your whole bar), bar widgets/layout, workspace editor and visibility behavior, wallpaper library, exclusions (GlazeWM tiling or complete exclusion, and app tint), Spotlight search settings and launch group, and keyboard shortcuts. |
| **Focus** | Optional goal, custom work/break durations, pause/resume, extra time, session counts, and reversible distraction hiding. |

Appearance and Configure use animated expandable sections that start collapsed, with highlighted open headers and outlined content. **Appearance → Typography & scale** includes **Zebar GUI scale** (75-125%, in 5% steps). It scales bar widgets, spacing, text, click targets and the custom power screen. Bar height follows that same scale (50 px at 100%, 53 px at 105%). Changes apply on release, resizing the existing bar and updating its Windows reserved area together. CC connectors, Notifications and the frame follow its measured edge. There is no separate height setting. Crowded groups remain horizontally scrollable. Visual changes generally save immediately; palette edits use **Apply colors**, layout edits use **Apply**, and Discord has its own **Apply Discord settings** button.

Workspace editor changes autosave after a brief pause. **Save changes** saves immediately and refreshes taskbar pins. **Discard unsaved edits and reload** reloads the saved configuration. Startup routing and taskbar pinning can be enabled independently. New installs start with the workspace categories above, filled with the apps found on the PC. Existing installs retain their assignments; an empty layout from an earlier version is upgraded once, with a backup.

CC and Notifications each have independent **Slide** or **Fade** opening/closing styles. Panel height follows the selected monitor and configured limit; longer pages scroll.


### Spotlight

**Configure > Spotlight** controls the Ctrl+Space shortcut, automatic search sources, file-search folders, web engine, maximum result count, floating width and `/openall` launch group. Use **Apply Spotlight settings** to save; search changes update the running helper. Disabling the shortcut removes Rime's owned GlazeWM binding and survives reinstalling. Bar visibility remains in Widgets & layout.

Search installed apps, running windows, local files/folders, websites, and Windows Settings. Calculate expressions, convert units, and copy results without opening a browser.

```text
sqrt(144) + 8
5 km to mi
/apps spotify
/windows notes
/settings sound
/openall
```

Use `/help` to explore commands. `/openall` launches the list you configure in CC; `/launch` remains an alias. **`/closeall` force-closes workspace applications and can lose unsaved work.**

Type `/` to browse commands. Tools include `/fetchvid` (download a video), `/record`, `/compress`, `/ocr` (copy text from the screen), `/color`, `/qr`, `/mictest`, `/clip` (things you copied), `/timer`, `/remind`, `/note`, `/kill` and `/port`.

File-name search covers Desktop, Documents, and Downloads with a bounded background index; it is not a full-disk or file-content search. [Search details and keyboard controls](docs/spotlight.md).


### Setups

A setup is your whole bar in one file: its look, widgets and layout, plus your wallpaper if you choose to include it. **Configure > Setups** keeps them:

- **Save current** stores the bar as it is now. **Use** switches to a setup, **Update** replaces it with the current bar.
- **Share** saves a `.rimesetup` file to send to someone. They add it with **Import a file**, then press **Use**.

Hold **Right Alt** anywhere to flip through setups with Left/Right or `[` / `]`; release to switch, Escape to cancel. Pressing another key closes it, so Right Alt shortcuts keep working. If the bar has changes no setup holds, they are kept as **Unsaved changes** before switching.

A setup never contains app lists, folder locations, shortcuts, accounts, lock-screen or Discord settings, and applying one leaves yours alone. Imported files are checked, and only known settings are read. A font is included by name only. If a setup's wallpaper is already in your library, your copy is used; otherwise the wallpaper indicator shows it under **From a setup**.

### Workspace and wallpaper indicators

Hold **Left Alt** for the workspace indicator. Choose **Classic**, **Gallery**, **Ribbon**, or **Zebar**. Zebar keeps the indicator around the bar's workspace numbers with a white outline that stretches and slides between selections. Indicator popups are suppressed while a detected game is focused; workspace shortcuts remain available.

Hold **Right Ctrl** for wallpapers. Choose **Classic**, **Showcase**, or **Filmstrip**; browse categories with Up/Down (the previews scroll that way) and images with Left/Right or `[` / `]`. Release to apply, or Escape to cancel.

The bundled **44 wallpapers** are organized into **Elden Ring, Ghibli, Nature, and Space**. **All** combines every category. Add JPG/JPEG, PNG, or BMP images to your library; top-level subfolders become categories. Configure → Wallpaper library provides **Choose folder**, **Open folder**, **Use presets**, and **Copy presets to configured folder**, which copies the bundled categories into your folder without overwriting anything (it asks for a folder first if your library is still the presets). Existing users keep their selected folder on updates.

Wallpaper changes coordinate the desktop fade and theme colors. Optional lock-screen sync creates a blurred copy with configurable blur. [Wallpaper categories](docs/wallpaper-categories.md) · [Lock-screen sync](docs/lock-screen-sync.md).

### Notifications and focus

The configurable bell widget or **Win+Shift+N** opens a full-height left notification drawer. Search and filter by app, mark read, pin, archive, view history, or dismiss individual Windows notifications. Pinned items have a visible pin marker; app icons identify their source.

Windows notification collection is **optional** and needs the companion package plus Windows notification-access permission. Local inbox history is encrypted on the PC and bounded by retention limits. [Notification setup and behavior](docs/notification-center.md).

Focus sessions support custom work/break timers and an optional goal. Distraction hiding is reversible; apps return when the session is paused or ended. [Focus details](docs/focus-and-keybinds.md).

## Default controls

| Action | Default |
| --- | --- |
| Open floating Spotlight | Ctrl+Space, if available during installation |
| Open/pin CC | Hover/click the clock |
| Show workspace indicator | Hold Left Alt |
| Switch workspace | Alt+number, using your GlazeWM bindings |
| Previous/next workspace | Alt+[ / Alt+] |
| Open File Explorer | Alt+Shift+Enter, unless that key was already bound |
| Show wallpaper indicator | Hold Right Ctrl |
| Browse wallpaper categories | Up / Down while the picker is open |
| Browse wallpaper images | Left / Right or [ / ] while the picker is open |
| Apply/cancel wallpaper | Release the hold key / Escape |
| Show setup switcher | Hold Right Alt |
| Toggle Notifications | Win+Shift+N or click the bell |

The bar has three styles, picked in **Appearance > Bar & Corners**: **Frost** (one glass bar, spanning the screen or floating with rounded corners), **Islands** (each group of widgets is its own piece) and **Notch** (the clock and what is playing hang from the top edge, and Control Center pours out of them into a panel of its own; the other widgets sit on the wallpaper). Colors, glass, outline, corners and layout carry over between them, switching slides one style out and the next in, and the margins are set there too. **Outline thickness** (1-6 px) is there too. In **Notch**, **Icon shadow** sets the strength, blur, drop and side offset of the shadow behind the icons beside the notch. The screen frame needs the attached bar; it is unavailable while the bar floats and in Islands and Notch.

Drag a section in **Appearance** or **Configure** by its header to reorder the tab, or press Ctrl+Up / Ctrl+Down on a focused header. The order is kept across restarts and updates until you click **Reset section order** at the bottom of the tab.

Indicator hold keys and the notification shortcut are editable in **Configure > Keyboard shortcuts**. These are separate from GlazeWM's workspace bindings.

## Optional integrations

Rime runs without Spotify, Discord, Obsidian, Google services, or Windhawk.

- **Spotify lyrics:** open **Audio ? Lyrics** for synced highlighting and automatic scrolling, with plain lyrics when timing is unavailable. Scroll to read ahead, use **Follow song** to resume, or click a timed line to seek. Opening the viewer sends the current title, artist, album, and duration to [LRCLIB](https://lrclib.net/); no Spotify account token or Spicetify is required. Lyrics are fetched only while the viewer is open and visible, cached in memory, and may be unavailable for some tracks. **Retry** fetches a fresh result.
- **Spotify links:** install Spotify and Spicetify first, then run `install.ps1 -Spicetify`. Each Rime install or update also runs `spicetify upgrade`, because Spotify updates itself and can outgrow an older Spicetify (Spotify 1.3 switched to an rspack build that Spicetify before 2.43 cannot read, which leaves the links unavailable). Adds track, artist, album, and playlist link copying, metadata, and shuffle control. The runtime checks for a missing/outdated patched extension at startup; Spotify may need reopening after repair.
- **Windows notifications:** run `install.ps1 -Notifications`, then use **Connect Windows** in the notification drawer. Packaging requires Windows SDK tools; setup involves signing trust and notification-access approval. [Guide](docs/notification-center.md).
- **Google calendars:** use multiple private iCal feeds for read-only events without Google Cloud, or configure desktop OAuth for Google Calendar and Tasks. Accounts are never connected automatically. [Guide](docs/google-calendar.md).
- **Wallpaper-tinted app backgrounds:** optional Windhawk Translucent Windows integration with exclusions and rollback. Support varies by app. [Guide](docs/app-window-tint.md).
- **System monitor:** without btop4win, the CPU and memory widgets open Task Manager. Turn on **btop4win system monitor** in setup (or pass `-Btop`) to install it with WinGet. The CPU widget then opens btop with the CPU graph and process list, and the memory widget with memory and the process list. These are btop presets; install.ps1 finds them in `btop.conf` next to btop4win.exe and appends any that are missing, changing nothing else.
- **GlazeWM exclusions:** Configure → Exclusions has a **tiling exclusion** (the app stays on its workspace but is never tiled or resized, and full-screen windows stay full screen; games get this automatically) and a **complete exclusion** (GlazeWM ignores the app entirely). Start typing an app's name to pick it from your running and installed apps (the same type-ahead works in the tint exclusions and Focus mode's hidden apps); the lists are saved in `glaze-exclusions.json`.
- **Video tools:** Spotlight's `/fetchvid`, `/compress` and `/record` use yt-dlp and ffmpeg. Turn on **Video tools** in setup (or pass `-VideoTools`) to install them with WinGet, or accept the offer the first time you use one.
- **Cursors:** turn on **Bibata cursors** in setup (or pass `-Cursor`) to download the [Bibata Modern Classic](https://github.com/ful1e5/Bibata_Cursor) pointers and apply them for your account, with no administrator approval. Your previous pointers are saved under `backups\windows-cursor`, and Settings > Bluetooth & devices > Mouse > Mouse pointer switches back any time.

## Troubleshooting and development

- **An optional feature is empty:** check its connection/setup guide above; enabling a widget does not install or authenticate its app.
- **Wallpapers missing:** check Configure → Wallpaper library, then reopen the picker after changing folders.
- **Startup/recovery issues:** inspect `runtime.log` and `wallpaper.log` in the installed pack. [Runtime recovery](docs/runtime-recovery.md).
- **Changes not visible:** rebuild/reinstall from the source folder. `-Rebuild` recompiles all helpers; `-NoRestart` installs without restarting them.

Rime uses a Solid/TypeScript bar, .NET Framework/WPF helpers, and local authenticated WebSocket bridges. Internal executable/pack names remain `Rime*` and `rime` for existing-install compatibility. [Architecture and source map](docs/architecture-guide.md).

Build the bar with `npm.cmd ci` followed by `npm.cmd run build -- --configLoader runner`. Each native helper has a `build.ps1`. Tests and preview renderers live beside their source and under `checks/` and `scripts/`; generated output is ignored by Git. Helper builds need the dependencies provisioned by the installer. See the [performance notes](docs/performance.md) for measurement guidance; smoothness and resource use depend on hardware and workload.

Browser checks require Playwright and Chromium or Edge. Install Playwright locally, or set `RIME_PLAYWRIGHT_MODULE` to an existing Playwright module directory. Tests do not depend on a developer-specific installation path.

The installer changes the Windows taskbar only when you choose **Hide the Windows taskbar** in setup (or pass `-ConfigureTaskbar`): bottom edge, auto-hide, and "Animations in the taskbar" off, with the previous values saved under `backups\windows-taskbar`. It never modifies taskbar styling or flyout placement. Setup can also install [Windhawk](https://windhawk.net) (optional, with WinGet). Windhawk installs mods only through its own app, so setup's finish page recommends three instead of installing them: **Windows Animations** (`windows-animations`) for open, minimize and close animations; **Taskbar Auto-Hide Instant Show** (`taskbar-autohide-instant-show`, animation type "No animation") so the hidden taskbar appears and drops away right away; and **Windows 11 Taskbar Styler** (`windows-11-taskbar-styler`) with a minimal theme such as CleanSlate. The withdrawn experimental flyout patches are not distributed. For machines that applied those local experiments, `scripts/restore-windows-taskbar.ps1` uses the original backups to restore taskbar styling and the original flyout library, disable the flyout mod, remove all experimental overrides (including icon/clock alignment), and restart Explorer. Run it explicitly in Administrator PowerShell; pass `-BackupRoot` if your backups are elsewhere. It is not needed on fresh installations.

## Upgrading from the old folder name

The source directory is now `rime/`. From the parent WindowsRice directory, run `powershell -ExecutionPolicy Bypass -File .\rime\install.ps1`. The installer migrates missing settings and tokens from the old installed pack and replaces its startup entries. See [rename and compatibility notes](docs/rime-rename.md).

## Credits and license

Created by Liam Stonestreet. Built on [GlazeWM](https://github.com/glzr-io/glazewm), [Zebar](https://github.com/glzr-io/zebar), and [Dang Quang's Nord preset](https://github.com/quangbhdang/zebar-nord), with inspiration from [Caelestia](https://github.com/caelestia-dots/shell).

Code is MIT licensed; see [LICENSE](LICENSE) and [third-party notices](THIRD-PARTY-NOTICES.md). Upstream attribution is preserved in [the original preset README](docs/upstream-README.md). Bundled wallpapers remain subject to their respective creators' rights; the code license does not grant ownership of that artwork.
