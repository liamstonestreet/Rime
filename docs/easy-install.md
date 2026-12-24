# Installation

## Rime Setup (recommended)

Rime Setup is a window that wraps `install.ps1`. There are two ways to open it:

| Entry point | What it does |
| --- | --- |
| `Rime-Setup.cmd` from GitHub Releases | Downloads the setup window for the latest release and opens it. |
| `Rime-Setup.cmd` inside an extracted or cloned source folder | Opens the setup window for **that folder**. Nothing is downloaded. |
| `irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1 \| iex` | Same as the release download, from any PowerShell (including PowerShell 7 or 32-bit). |

The window walks through:

1. **Welcome:** what setup will do, the beta notice, and the version being installed. An existing install is detected and labelled as an update, with a "What's new" link to the release notes. If the installed version already matches, setup says Rime is up to date and offers a repair. The Options page then has **Start fresh with the default settings** (off by default), and the taskbar option starts off so an update doesn't undo a change you made to the taskbar.
2. **System check:** read-only checks for 64-bit Windows 10 1809+, .NET Framework 4.8 and its compiler, internet access to the hosts this run needs, free disk space, Node.js 18+, GlazeWM, Zebar, WinGet, an elevated session, Smart App Control, and an already-running Rime install. Blocking problems disable **Next**, and fixable ones offer a button (for example **Open Windows Features**). **Check again** re-runs them.
3. **Options:** start Rime at sign-in (adds a GlazeWM shortcut to your Startup folder, unless GlazeWM already starts with Windows), start Rime when setup finishes, and the optional Spotify (Spicetify) and Windows notification integrations. Integrations that are missing a prerequisite are shown disabled, with the reason. A summary lists every change setup will make.
4. **Install:** five phases (download, required apps, build, install and configure, start) with a progress bar and the current activity. **Show details** shows the live log. Cancelling asks for confirmation and stops the installer and its child processes.
5. **Finish:** a short getting-started guide, plus any warnings from the installer. If something fails, you see the error, the stage where it stopped, **Copy details**, **Open log file**, **Report a problem**, and **Try again**.

### Versions

`bootstrap.ps1` installs the latest published GitHub release. If there is no release yet, it installs the newest commit on `main`, pinned by its commit SHA, so the setup window and the installed source always match. To install a specific tag, branch or commit:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1))) -Ref v1.0.0
```

With the `irm | iex` form, set `$env:RIME_REF` first instead.

### Files setup keeps

| Path | Contents |
| --- | --- |
| `%LOCALAPPDATA%\Rime\source\current` | The downloaded source. Updated in place on each run, so `node_modules`, NuGet build tools and unchanged helper builds are reused. This makes updates faster and keeps Smart App Control from judging unchanged helpers again. |
| `%LOCALAPPDATA%\Rime\backups` | GlazeWM and Zebar config backups, and the previous bar build, from downloaded installs. Local-folder installs keep the `install.ps1` default (`backups` beside the source). |
| `%LOCALAPPDATA%\Rime\setup\logs` | One log per setup run, including every check result and the full installer output. |
| `%LOCALAPPDATA%\Rime\setup\app` | The setup window and its two small assets. |
| `<pack>\install-info.json` | The installed version, so the next run can show "update from X to Y" or "up to date". |
| `%LOCALAPPDATA%\Rime\Rime-Setup.cmd` | The launcher behind **Rime Setup** in the Start menu. It downloads the newest release each time. |
| `<backups>\rime-settings\snapshots\<time>` | A copy of your Rime settings, saved before each update or reset. The 10 newest are kept. |

Older versions of the bootstrap left one source folder per run under `%LOCALAPPDATA%\Rime\source\<random id>`. Setup no longer creates these. They may contain config backups, so delete them yourself once you no longer need them.

### Without a window

For remote sessions, automation, or PCs where WPF is unavailable:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/liamstonestreet/Rime/main/bootstrap.ps1))) -NoGui
```

This runs the same checks and installation in the console. `-Spicetify` and `-Notifications` turn on those integrations. With the `irm | iex` form, set `$env:RIME_NO_GUI = '1'` first. From a source folder, run `setup\RimeSetup.ps1 -SourceDir . -Console`.

## install.ps1 directly

From an extracted source folder, in 64-bit Windows PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 -CleanDefaults
```

Setup detects existing applications and installs missing Node.js LTS, GlazeWM and Zebar through WinGet. If WinGet is missing, it attempts Microsoft's `Microsoft.WinGet.Client` repair flow. Windows may display UAC prompts for application installation. Network access and permission to install applications are required, and organizational policies and unsupported Windows editions can block setup. Git, Visual Studio, Spotify, Discord, Obsidian and Windhawk are not required. Windows must supply .NET Framework 4.8 and its 64-bit compiler.

Setup starts GlazeWM once if needed to generate its default configuration, then merges the rice into that config with backups. Existing rice settings are preserved. On a new account, workspaces 1-6 are categories (Work, Chat & Media, AI, Code, Terminal, Games) with the installed apps from their lists, workspaces 1-8 are bound to the main monitor and 9 and 0 to the second, the browser player follows your default browser, the bar floats as frosted glass without an outline, the gaps at the screen edges become 12px when GlazeWM still has its own defaults, `/openall` starts empty, wallpapers use the bundled `presets/wallpapers` library, and the daily-note quick action appears only if its notes folder exists. A v0.1 bar layout or appearance file that was never changed is replaced with the current default (backed up first). Configure → Wallpaper library lets you choose another folder, open the current folder to add images, or return to the presets. Existing wallpaper directories are preserved on updates.

Optional switches: `-Spicetify` requires an existing Spotify/Spicetify installation. `-Notifications` installs the Windows notification companion and may need signing trust and notification-access approval. `-Btop` installs btop4win (portable, no administrator approval) for the CPU and memory widgets, which otherwise open Task Manager. `-Cursor` downloads the Bibata Modern Classic cursors and applies them for your account (no administrator approval; the old pointers are backed up). `-VideoTools` installs yt-dlp, ffmpeg and Deno with WinGet for Spotlight's `/fetchvid`, `/compress` and `/record`. These integrations are not installed silently as core dependencies. The local inbox works without Windows notification access.

## Publishing a release

1. Tag the commit and publish a GitHub release (for example `v1.0.0`). From then on, setup installs that release instead of `main`.
2. Attach `Rime-Setup.cmd` from the repository root to the release, so users can download it directly. It always fetches the bootstrap from `main` and installs the latest release, so the same file works for every release.
3. Do not upload the parent folder's backups, personal configuration archives, credentials or generated signing material.

Private repositories need authenticated distribution, which the bootstrap does not implement.

## Development checks

`setup\RimeSetup.ps1 -SelfTest <folder>` clicks through every page and saves a PNG of each. Add `-InstallScript <script>` to replace `install.ps1` with a simulated installer that prints `==> Step` lines, and `-PackDir <folder>` to keep the test away from your real pack. Without `-InstallScript`, the self-test stops at the Options page and installs nothing.

## Verification status

Scripts parse under Windows PowerShell 5.1. The setup window's pages, check results, phase mapping, success and failure paths, and the remote download and source update were tested with a simulated installer. Executable lookup and clean-default generation have local smoke checks. No complete fresh-Windows VM end-to-end run has been performed yet. A clean Windows VM test is required before labeling a GitHub release as tested.

WinGet recovery follows [Microsoft's documented repair flow](https://learn.microsoft.com/windows/package-manager/winget/troubleshooting). Initial configuration generation follows [GlazeWM's startup behavior](https://github.com/glzr-io/glazewm/blob/main/README.md).
