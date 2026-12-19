# Discord Material appearance sync

For Equicord, Vencord, Vesktop or Equibop with the Material Discord theme already installed and enabled (any file name, such as the official `Material-Discord.theme.css`). Rime does not install a Discord client modification or theme.

Open **Appearance > App windows & themes > Discord**, enable **Discord Material integration**, then **Apply Discord settings**. It uses the selected primary, secondary, or custom accent and the existing Rime **Corner radius** percentage. Sync is off by default; missing themes are skipped.

Wallpaper changes and saved appearance changes queue a hidden, one-shot PowerShell sync off the UI thread. Radius-only changes count as updates. Apply Discord settings also forces a fresh sync if the theme file has been replaced since the last update. Equicord must reload the modified theme for changes to become visible.

## Wallpaper-backed glass

Choose a **Background material** in the Discord section:

- **Material (original)** removes Rime's glass overrides while retaining accent and roundedness sync.
- **Frosted glass** places a blurred wallpaper behind translucent Material surfaces.
- **Liquid glass** adds static, soft reflections and inset surface rims to that glass.

**Tint opacity** (10-90%) controls readability versus visible wallpaper. **Wallpaper blur** and **Grain** each range from 0-100%. These edits are staged until **Apply Discord settings**. Wallpaper changes automatically update an enabled integration. Default is Material; glass is opt-in and needs no Windhawk mod.

Like Zebar, this is a wallpaper-backed material, not native transparency to apps underneath. The image uses cover positioning within Discord, so it is not a screen-coordinate continuation of the desktop. Liquid glass is a visual treatment, not optical refraction. Rime preblurs a bounded JPEG (maximum 960 pixels on its longest edge), caches one prepared image, and uses a small transparent grain tile. No per-message `backdrop-filter`, whole-window opacity, animated noise or continuous rendering is added. Text, images and video retain their normal opacity; popouts keep a stronger tint for readability. Dark and light modes have separate base tones.

The helper writes a private `discord-material.json` in the installed pack; the sync script embeds its local images into one owned `/* Rime glass: start */` CSS block. Nothing uploads the wallpaper or downloads an image. Repeated updates replace the block without touching imports/custom CSS. Theme replacement is atomic, and missing wallpaper retains the previous glass until a valid image is available. Unknown or invalid image data leaves the existing theme intact.

Selecting Material and applying removes that block. Disabling integration stops future sync and keeps the last applied appearance; select Material first if you want to remove the glass before disabling it. Missing Equicord/Material themes are skipped; Rime never installs a client modification or a theme.

`node integrations/discord/glass-check.mjs` checks generated CSS in headless Chromium across both styles, dark/light and tint extremes, using synthetic markup. Like `dm-check.mjs`, install Playwright or set `RIME_PLAYWRIGHT_MODULE`. It writes an ignored synthetic `glass-preview.png`. Real Discord class changes or another theme/plugin's CSS may require follow-up after a live test.

## Corner rounding

The script adds or replaces one `/* Rime roundedness: start */` block at the end of the existing theme. Material's normal surface proportions are scaled by the same percentage as Rime: **0% square, 100% normal, 200% double**. It covers Material's radius variables for messages, media, cards, popouts/modals, tooltips, buttons, inputs, the composer and sidebar panels. Button/input/composer radii retain their relationship to the configured element heights. DM sidebar rows and Discord settings navigation tabs, including hovered and selected states, also follow the scale. Settings selectors cover legacy and newer modal/sidebar layouts without targeting unrelated app tabs. The DM rule handles Material density settings and targets only the private-channel list; it leaves unrelated interactive rows alone.

The original radius declarations and unrelated custom CSS stay intact, so repeated syncs never compound the scale. Avatar and server thumbnail rounding is also synced experimentally, using a size-relative radius (0% square, 100% circular). Avatar pictures are clipped individually; status dots, badges and decorations are not clipped with them. White avatar-mask bases are expanded while black status cutouts are retained. Material server wrappers use its supported avatar-radius variable. Hardcoded corners outside these selectors and variables may remain unchanged. To restore the original Material radii, disable sync and remove the marked block. Disabling sync alone retains the last applied appearance, just like accent colors.

## Colors and optional use

The installed script reads `wallpaper-theme.json`: primary uses `--nord-8`, secondary `--nord-7`, and a custom HEX is passed explicitly. Accent sync updates `--accent-hue`, `--accent-saturation`, and `--accent-lightness`. With wallpaper colors disabled, automatic accent sync is skipped and corner syncing still works; an explicit custom accent can still be applied. The optional material controls below add a separate wallpaper-backed background.

Default target: the most recently changed Material Discord theme in `%APPDATA%\<Equicord|Vencord|Vesktop|equibop>\themes`, found by file name or its `@name Material Discord` header; pass `-ThemeFile` to choose one. Logs: `%LOCALAPPDATA%\rime\discord-sync.log`; launch failures also appear in the pack's `wallpaper.log`.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\integrations\discord\sync-material.ps1 -Once
```

The script accepts `-PaletteFile`, `-ThemeFile`, `-LogFile`, `-AppearanceFile`, `-Roundedness` (0-200), `-SkipAccent`, and `-GlassFile` (the prepared material descriptor). Without `-Roundedness`, standalone runs read `radius` from the installed `bar-appearance.json`. The application passes the saved radius explicitly.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\integrations\discord\check.ps1` for isolated CSS/palette fixtures, including radius 0/55/100/135/200%, French locale, unchanged-file handling, CSS preservation, and missing palettes/themes. These tests never change the real Discord theme. Live Equicord reload needs verification after installation.

Supported radius variables are based on [Material Discord's source CSS](https://github.com/CapnKitten/BetterDiscord/blob/master/Themes/Material-Discord/css/source.css).

`node integrations/discord/dm-check.mjs` verifies the generated CSS cascade in headless Edge (requires Playwright), including hover/selection, density, light/dark themes, changing class hashes and scaled avatar/server thumbnails with preserved status-mask cutouts and badges.
