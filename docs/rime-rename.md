# Rime naming and upgrade

The source directory is `rime/`, the installed Zebar pack is `~/.glzr/zebar/rime`, and native helpers are `RimeControlCenter.exe`, `RimeSpotlight.exe`, `RimeWorkspaceIndicator.exe`, `RimeRuntime.exe`, and `RimeNotificationListener.exe`. CSS classes, local events/cache keys, scripts, mutexes, window titles, and docs use Rime names.

The installer detects the old `nord-rice` pack, preserves existing settings and bridge tokens, merges missing private profile data into `%LOCALAPPDATA%/Rime`, stops legacy helpers, converts its managed GlazeWM entries, and removes legacy Zebar startup entries. The previous pack and data are retained as a rollback source. Wallpaper references to the renamed source directory are updated in migrated JSON. Existing destination files win; migration is repeatable. Bootstrap source archives and generated lock-screen caches are not copied.

The optional Spotify integration replaces its old extension registration when Spicetify is available. Existing notification-companion registration continues to work; use `-Notifications` to rebuild its newly named executable/display text.

Some legacy identifiers intentionally remain: `--nord-*` names are the upstream palette vocabulary; upstream attribution/license text stays intact; DPAPI entropy labels and Windows notification package/publisher identity stay stable to retain credentials, notification history, permissions, and signing compatibility. Legacy names in `legacy-upgrade.ps1` identify the old installation for migration, not current product names.

Removed obsolete files: the retired Notifications-tab proposal, legacy-named compiled helpers, old signing/package output, and stale build stamps. Generated output is rebuilt from current source. Local archives outside `rime/` are unchanged.
