# Quick actions

Three small actions sit before the right-hand widgets, using available space after the center clock/CC button. **CC → Layout → Quick actions** can hide or move the group. Existing layouts migrate it to the start of the right lane, preserving their other choices. Hover fills follow Surface contrast and the shared palette transition.

- **Reflection:** creates an empty `~/Repos/ObsidianBackup/Reflection/yyyy-MM-dd.md` using the PC's local date, then opens it in Obsidian. Repeated/concurrent clicks reopen the existing file without changing its contents. It uses Obsidian's [documented absolute-path open URI](https://help.obsidian.md/Extending+Obsidian/Obsidian+URI). Obsidian must be installed and its URI handler registered.
- **Discord:** click the icon to toggle Discord microphone mute from the current workspace. In Discord User Settings > Keybinds, add a Toggle Mute keybind for Ctrl+Alt+Shift+F9. Rime sends this shortcut and reads back Discord's accessible voice state before reporting success. Keep Discord running. If its voice controls are inaccessible or the shortcut is missing, the icon reports an error.
- **GitHub:** opens `https://github.com/` with the Windows default-browser handler.

The icon reads Discord state on hover, while the bar is visible, and after a mute request. The helper serializes queries and actions, with a bounded response timeout. Unavailable controls and unconfirmed changes are reported through the tooltip. Native checks inject callbacks without changing real Discord voice settings.
